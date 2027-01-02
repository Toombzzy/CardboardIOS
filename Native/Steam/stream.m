// SPDX-License-Identifier: GPL-3.0-or-later
// The picture, the sound and the controls of a game that runs on the PC. moonlight-common-c brings them over the network; here the phone's video chip reads the pictures, Opus the sound, and Unity
// takes both. A picture waits only as long as it takes to show them as evenly as the PC made them, a frame or two, and one that's been overtaken is never shown.

#import <CoreMedia/CoreMedia.h>
#import <CoreVideo/CoreVideo.h>
#import <VideoToolbox/VideoToolbox.h>
#include <math.h>
#include <os/lock.h>
#include <stdatomic.h>
#include <stdlib.h>
#include <string.h>
#include <opus/opus_multistream.h>
#include "Limelight.h"
#include "cardboard_steam.h"
#include "stream.h"

static atomic_bool s_Playing;
static os_unfair_lock s_EndedLock = OS_UNFAIR_LOCK_INIT;
static void (^s_Ended)(int problem, int detail);

static void SetEnded(void (^ended)(int, int))
{
    os_unfair_lock_lock(&s_EndedLock);
    void (^old)(int, int) = s_Ended;
    s_Ended = ended;
    os_unfair_lock_unlock(&s_EndedLock);
    // Let go of only now, outside the lock.
    (void)old;
}
static int s_FailedStage, s_FailedError;

// Counted since the stream began, for the log.
static atomic_int s_Arrived, s_Read, s_Shown, s_Overtaken, s_Broken, s_Gaps;
// Pictures the PC was late to make, that the network was late to bring, and that never came whole; and what the PC took for how many of them, in tenths of a millisecond.
static atomic_int s_LateThere, s_LateHere, s_Lost, s_HostTenths, s_HostCount;
static atomic_llong s_ReadMicroseconds;
static atomic_bool s_IsHevc;

// ---- The picture

// Read, and not shown yet, the oldest first. Times are in seconds: when the PC took it, by its own clock, and when it was ready here.
typedef struct
{
    CVPixelBufferRef picture;
    double taken;
    double ready;
} Waiting;

enum { k_MostWaiting = 4 };
// What the app shows, 60 a second (StereoRig.k_FrameRate).
static const double k_Turn = 1.0 / 60.0;
// No picture is kept longer than this many turns for the sake of evenness.
static const double k_MostTurns = 2;
// How long everything has to have been early before less is kept. That doubles each time it turns out wrong, since each change is a jerk of its own.
static const double k_FirstWatch = 2;
static const double k_LongestWatch = 60;
static const double k_Margin = 0.003;

static os_unfair_lock s_PictureLock = OS_UNFAIR_LOCK_INIT;
static Waiting s_Waiting[k_MostWaiting];
static int s_Count;
// How far showing them is, by the PC's clock, which goes on with every turn. Not a number before the first.
static double s_Head;
static double s_LastTurn;
// The least time a picture was ready before its turn, of late and for longer, and since when.
static double s_LeastShort, s_LeastLong, s_ShortSince, s_LongSince;
static double s_Watch, s_LastCut;
static float s_KeptFor;

static double Seconds(void) { return LiGetMicroseconds() / 1e6; }

static void ForgetPictures(void)
{
    CVPixelBufferRef old[k_MostWaiting];
    os_unfair_lock_lock(&s_PictureLock);
    int count = s_Count;
    for (int i = 0; i < count; i++)
        old[i] = s_Waiting[i].picture;
    s_Count = 0;
    s_Head = NAN;
    s_LastTurn = Seconds();
    s_Watch = k_FirstWatch;
    s_LastCut = -k_LongestWatch;
    s_KeptFor = 0;
    os_unfair_lock_unlock(&s_PictureLock);
    for (int i = 0; i < count; i++)
        CVPixelBufferRelease(old[i]);
}

// Only inside the lock.
static CVPixelBufferRef TakeFirst(void)
{
    CVPixelBufferRef first = s_Waiting[0].picture;
    s_Count--;
    memmove(s_Waiting, s_Waiting + 1, sizeof(s_Waiting[0]) * (size_t)s_Count);
    return first;
}

static void WatchAnew(double now)
{
    s_LeastShort = s_LeastLong = 1;
    s_ShortSince = s_LongSince = now;
}

// How many of the screen's turns went by since the last call, mostly 1. The app begins each a little early or late, though the screen is even, so only one that's nearly a whole turn late was missed.
static double TurnsSince(double now)
{
    double late = now - (s_LastTurn + k_Turn);
    double turns = 1 + (late > 0.75 * k_Turn ? floor(late / k_Turn + 0.25) : 0);
    s_LastTurn += turns * k_Turn;
    s_LastTurn += 0.1 * (now - s_LastTurn);
    return turns;
}

// Each turn: the picture that's due, if there's one. Networks bring them in lumps, and always showing the newest skipped 3 to 7 of them every second on good Wi-Fi, and repeated as many
// (2027-01-01). So they're shown as far apart as the PC took them, whatever the game's own rate is, and just so much later that nearly all of them are here by then.
static CVPixelBufferRef TakeDue(void)
{
    CVPixelBufferRef due = NULL, passed[k_MostWaiting];
    int passes = 0;
    os_unfair_lock_lock(&s_PictureLock);
    double now = Seconds();
    double turns = TurnsSince(now);
    if (!isnan(s_Head))
        s_Head += turns * k_Turn;
    if (s_Count > 0)
    {
        if (isnan(s_Head))
        {
            s_Head = s_Waiting[0].taken;
            WatchAnew(now);
        }
        // All at once after the network stood still.
        double newest = s_Waiting[s_Count - 1].taken;
        if (newest - s_Head > (k_MostTurns + 0.5) * k_Turn)
            s_Head = newest - k_MostTurns * k_Turn;
        double taken = 0, ready = 0;
        while (s_Count > 0 && s_Waiting[0].taken <= s_Head + k_Turn / 2)
        {
            if (due != NULL)
                passed[passes++] = due;
            taken = s_Waiting[0].taken;
            ready = s_Waiting[0].ready;
            due = TakeFirst();
        }
        double off = taken - s_Head;
        if (due != NULL && off < -k_Turn / 2)
        {
            // It came too late for its turn, so from now on they're shown that much later.
            s_Head = taken;
            if (now - s_LastCut < s_Watch)
                s_Watch = MIN(k_LongestWatch, 2 * s_Watch);
            s_LastCut = -k_LongestWatch;
            WatchAnew(now);
        }
        else if (due != NULL)
        {
            // The two clocks aren't quite the same.
            s_Head += 0.1 * off;
            double kept = now - ready;
            s_KeptFor += (float)(0.05 * (kept - s_KeptFor));
            s_LeastShort = MIN(s_LeastShort, kept);
            s_LeastLong = MIN(s_LeastLong, kept);
            bool isLess = false;
            if (now - s_ShortSince > k_FirstWatch)
            {
                isLess = s_LeastShort > 2 * k_Turn + k_Margin;
                s_LeastShort = 1;
                s_ShortSince = now;
            }
            if (now - s_LongSince > s_Watch)
            {
                isLess |= s_LeastLong > k_Turn + k_Margin;
                s_LeastLong = 1;
                s_LongSince = now;
            }
            if (isLess)
            {
                s_Head += k_Turn;
                s_LastCut = now;
                WatchAnew(now);
            }
        }
    }
    os_unfair_lock_unlock(&s_PictureLock);
    for (int i = 0; i < passes; i++)
        CVPixelBufferRelease(passed[i]);
    atomic_fetch_add(&s_Overtaken, passes);
    if (due != NULL)
        atomic_fetch_add(&s_Shown, 1);
    return due;
}

// Takes the picture over.
static void Keep(CVPixelBufferRef picture, double taken)
{
    CVPixelBufferRef old = NULL;
    os_unfair_lock_lock(&s_PictureLock);
    if (s_Count == k_MostWaiting)
        old = TakeFirst();
    s_Waiting[s_Count++] = (Waiting){ picture, taken, Seconds() };
    os_unfair_lock_unlock(&s_PictureLock);
    if (old != NULL)
    {
        CVPixelBufferRelease(old);
        atomic_fetch_add(&s_Overtaken, 1);
    }
}

// These only on the library's video thread, or while there's none.
static int s_Format;
static CMVideoFormatDescriptionRef s_How;
static VTDecompressionSessionRef s_Reader;
static NSData* s_Sets;

// Set by whatever thread the chip answers on: it couldn't read a picture, so it's opened anew with the next one that stands on its own.
static atomic_bool s_Reopen;
static atomic_int s_LastError;

// What the last picture was, to tell who was late with the next. 0 is none.
static int s_LastNumber;
static double s_LastTaken, s_LastCame, s_Apart;

static void Watch(PDECODE_UNIT unit)
{
    double taken = unit->presentationTimeUs / 1e6, came = unit->enqueueTimeUs / 1e6;
    if (unit->frameHostProcessingLatency > 0)
    {
        atomic_fetch_add(&s_HostTenths, unit->frameHostProcessingLatency);
        atomic_fetch_add(&s_HostCount, 1);
    }
    if (s_LastNumber > 0 && unit->frameNumber > s_LastNumber + 1)
        atomic_fetch_add(&s_Lost, unit->frameNumber - s_LastNumber - 1);
    else if (s_LastNumber > 0)
    {
        if (taken - s_LastTaken > 1.5 * s_Apart)
            atomic_fetch_add(&s_LateThere, 1);
        if ((came - s_LastCame) - (taken - s_LastTaken) > 0.75 * s_Apart)
            atomic_fetch_add(&s_LateHere, 1);
    }
    s_LastNumber = unit->frameNumber;
    s_LastTaken = taken;
    s_LastCame = came;
}

static void CloseReader(void)
{
    if (s_Reader != NULL)
    {
        VTDecompressionSessionWaitForAsynchronousFrames(s_Reader);
        VTDecompressionSessionInvalidate(s_Reader);
        CFRelease(s_Reader);
        s_Reader = NULL;
    }
    if (s_How != NULL)
        CFRelease(s_How);
    s_How = NULL;
    s_Sets = nil;
}

// How long the code is that a part begins with: 00 00 01 or 00 00 00 01.
static int CodeLength(const uint8_t* data, size_t length)
{
    if (length >= 4 && data[0] == 0 && data[1] == 0 && data[2] == 0 && data[3] == 1)
        return 4;
    return length >= 3 && data[0] == 0 && data[1] == 0 && data[2] == 1 ? 3 : 0;
}

// Opens the video chip for a stream described like this, unless it's open for just that.
static bool OpenReader(PLENTRY parts)
{
    enum { k_Most = 8 };
    const uint8_t* sets[k_Most];
    size_t lengths[k_Most];
    size_t count = 0;
    NSMutableData* all = [NSMutableData data];
    for (PLENTRY part = parts; part != NULL && count < k_Most; part = part->next)
    {
        if (part->bufferType == BUFFER_TYPE_PICDATA)
            continue;
        int code = CodeLength((const uint8_t*)part->data, (size_t)part->length);
        sets[count] = (const uint8_t*)part->data + code;
        lengths[count++] = (size_t)(part->length - code);
        [all appendBytes:part->data length:(NSUInteger)part->length];
    }
    if (count == 0)
        return s_Reader != NULL;
    if (s_Reader != NULL && [all isEqualToData:s_Sets])
        return true;
    CloseReader();
    OSStatus status = (s_Format & VIDEO_FORMAT_MASK_H265) != 0
        ? CMVideoFormatDescriptionCreateFromHEVCParameterSets(kCFAllocatorDefault, count, sets, lengths, 4, NULL, &s_How)
        : CMVideoFormatDescriptionCreateFromH264ParameterSets(kCFAllocatorDefault, count, sets, lengths, 4, &s_How);
    if (status != noErr)
    {
        atomic_store(&s_LastError, (int)status);
        return false;
    }
    // One texture that Unity can show as it is; the chip does the colors on the way.
    NSDictionary* into = @{
        (__bridge id)kCVPixelBufferPixelFormatTypeKey : @(kCVPixelFormatType_32BGRA),
        (__bridge id)kCVPixelBufferMetalCompatibilityKey : @YES,
        (__bridge id)kCVPixelBufferIOSurfacePropertiesKey : @{},
    };
    status = VTDecompressionSessionCreate(kCFAllocatorDefault, s_How, NULL, (__bridge CFDictionaryRef)into, NULL, &s_Reader);
    if (status != noErr)
    {
        atomic_store(&s_LastError, (int)status);
        s_Reader = NULL;
        return false;
    }
    VTSessionSetProperty(s_Reader, kVTDecompressionPropertyKey_RealTime, kCFBooleanTrue);
    s_Sets = all;
    return true;
}

// The network's form has a code before each part, and the chip wants its length there. Gives how long it is now. into needs a third more room.
static size_t WithLengths(const uint8_t* from, size_t length, uint8_t* into)
{
    size_t at = 0, out = 0;
    int code = CodeLength(from, length);
    at = (size_t)code;
    while (at < length)
    {
        size_t end = at;
        int next = 0;
        while (end < length && (next = CodeLength(from + end, length - end)) == 0)
        {
            // Quickly past what can't begin a code.
            const uint8_t* zero = memchr(from + end + 1, 0, length - end - 1);
            end = zero != NULL ? (size_t)(zero - from) : length;
        }
        size_t part = end - at;
        if (part > 0)
        {
            into[out] = (uint8_t)(part >> 24);
            into[out + 1] = (uint8_t)(part >> 16);
            into[out + 2] = (uint8_t)(part >> 8);
            into[out + 3] = (uint8_t)part;
            memcpy(into + out + 4, from + at, part);
            out += 4 + part;
        }
        at = end + (size_t)next;
        if (next == 0)
            break;
    }
    return out;
}

static int OnVideoSetup(int format, int width, int height, int rate, void* context, int flags)
{
    s_Format = format;
    atomic_store(&s_IsHevc, (format & VIDEO_FORMAT_MASK_H265) != 0);
    s_LastNumber = 0;
    s_Apart = 1.0 / MAX(1, rate);
    ForgetPictures();
    return 0;
}

static void OnVideoCleanup(void)
{
    CloseReader();
    ForgetPictures();
}

static int OnPicture(PDECODE_UNIT unit)
{
    atomic_fetch_add(&s_Arrived, 1);
    Watch(unit);
    if (unit->frameType == FRAME_TYPE_IDR)
    {
        if (atomic_exchange(&s_Reopen, false))
            CloseReader();
        if (!OpenReader(unit->bufferList))
            return DR_NEED_IDR;
    }
    if (s_Reader == NULL || atomic_load(&s_Reopen))
        return DR_NEED_IDR;
    size_t length = 0;
    for (PLENTRY part = unit->bufferList; part != NULL; part = part->next)
        if (part->bufferType == BUFFER_TYPE_PICDATA)
            length += (size_t)part->length;
    if (length == 0)
        return DR_NEED_IDR;
    uint8_t* whole = malloc(length);
    size_t room = length + length / 3 + 16;
    uint8_t* ready = malloc(room);
    if (whole == NULL || ready == NULL)
    {
        free(whole);
        free(ready);
        return DR_NEED_IDR;
    }
    size_t at = 0;
    for (PLENTRY part = unit->bufferList; part != NULL; part = part->next)
        if (part->bufferType == BUFFER_TYPE_PICDATA)
        {
            memcpy(whole + at, part->data, (size_t)part->length);
            at += (size_t)part->length;
        }
    size_t size = WithLengths(whole, length, ready);
    free(whole);

    CMBlockBufferRef block = NULL;
    CMSampleBufferRef sample = NULL;
    // It frees ready from here on.
    if (CMBlockBufferCreateWithMemoryBlock(kCFAllocatorDefault, ready, room, kCFAllocatorMalloc, NULL, 0, size, 0, &block) != noErr)
    {
        free(ready);
        return DR_NEED_IDR;
    }
    int said = DR_NEED_IDR;
    if (CMSampleBufferCreateReady(kCFAllocatorDefault, block, s_How, 1, 0, NULL, 1, &size, &sample) == noErr)
    {
        uint64_t from = LiGetMicroseconds();
        double taken = unit->presentationTimeUs / 1e6;
        OSStatus status = VTDecompressionSessionDecodeFrameWithOutputHandler(s_Reader, sample, kVTDecodeFrame_EnableAsynchronousDecompression, NULL,
            ^(OSStatus result, VTDecodeInfoFlags flags, CVImageBufferRef image, CMTime time, CMTime duration) {
                if (image != NULL)
                {
                    atomic_fetch_add(&s_Read, 1);
                    atomic_fetch_add(&s_ReadMicroseconds, (long long)(LiGetMicroseconds() - from));
                    Keep(CVPixelBufferRetain(image), taken);
                }
                else if (result != noErr)
                {
                    atomic_fetch_add(&s_Broken, 1);
                    atomic_store(&s_LastError, (int)result);
                    atomic_store(&s_Reopen, true);
                }
            });
        if (status == noErr)
            said = DR_OK;
        else
        {
            // iOS takes the chip away while the app is in the background, among others.
            atomic_store(&s_LastError, (int)status);
            CloseReader();
        }
    }
    if (sample != NULL)
        CFRelease(sample);
    CFRelease(block);
    return said;
}

// ---- The sound

// Two seconds' room, though only a small part of it is ever in use.
enum { k_Rate = 48000, k_Room = 2 * k_Rate, k_MostFrames = 5760 };
// What's kept ready, in seconds: with less the sound has gaps, and with more it's late. Each gap asks for a little more, as on a mobile network, and it slowly goes back to this.
static const double k_Ready = 0.045;
static const double k_MostReady = 0.12;
static const double k_MoreReady = 0.015;
static const double k_LessASecond = 0.00005;
static const double k_TooMuch = 0.14;
// Nothing for longer than this is the PC being silent, not the network being slow.
static const double k_Silent = 0.5;
static os_unfair_lock s_SoundLock = OS_UNFAIR_LOCK_INIT;
static float s_Sound[2 * k_Room];
// Frames ever put in and taken out.
static long long s_In;
static double s_Out;
static bool s_Flows;
static double s_Ready;
static double s_StoppedFor;
// How much there was of late, smoothed: it comes in lumps.
static double s_Mean;

static void StartSound(void)
{
    os_unfair_lock_lock(&s_SoundLock);
    s_In = 0;
    s_Out = 0;
    s_Flows = false;
    s_Ready = k_Ready;
    s_StoppedFor = k_Silent;
    os_unfair_lock_unlock(&s_SoundLock);
}
static OpusMSDecoder* s_Opus;
static int s_FramesEach;

static void OnSoundCleanup(void);

static int OnSoundInit(int audio, const POPUS_MULTISTREAM_CONFIGURATION how, void* context, int flags)
{
    int error = 0;
    s_Opus = opus_multistream_decoder_create(how->sampleRate, how->channelCount, how->streams, how->coupledStreams, how->mapping, &error);
    s_FramesEach = how->samplesPerFrame;
    StartSound();
    if (s_Opus != NULL && how->channelCount == 2 && how->sampleRate == k_Rate)
        return 0;
    // It isn't asked to clean up after this.
    OnSoundCleanup();
    return -1;
}

static void OnSoundCleanup(void)
{
    if (s_Opus != NULL)
        opus_multistream_decoder_destroy(s_Opus);
    s_Opus = NULL;
    StartSound();
}

// Only on the library's sound thread. Without data one was lost, and Opus makes up what's missing.
static void OnSound(char* data, int length)
{
    static float made[2 * k_MostFrames];
    int frames = opus_multistream_decode_float(s_Opus, (const unsigned char*)data, length, made, data != NULL ? k_MostFrames : s_FramesEach, 0);
    if (frames <= 0)
        return;
    os_unfair_lock_lock(&s_SoundLock);
    for (int i = 0; i < frames; i++)
    {
        long long to = (s_In + i) % k_Room;
        s_Sound[2 * to] = made[2 * i];
        s_Sound[2 * to + 1] = made[2 * i + 1];
    }
    s_In += frames;
    os_unfair_lock_unlock(&s_SoundLock);
}

__attribute__((visibility("default"))) void CardboardSteam_Sound(float* samples, int frames, int channels, int rate)
{
    memset(samples, 0, sizeof(float) * (size_t)frames * (size_t)channels);
    if (rate <= 0 || !atomic_load(&s_Playing))
        return;
    os_unfair_lock_lock(&s_SoundLock);
    double there = (double)s_In - s_Out, each = (double)k_Rate / rate;
    // Never less than Unity asks for at once, and some.
    double wanted = MAX(s_Ready * k_Rate, 1.5 * frames * each);
    if (there > wanted + k_TooMuch * k_Rate)
    {
        s_Out = (double)s_In - wanted;
        s_Mean = there = wanted;
    }
    if (!s_Flows && there >= wanted)
    {
        s_Flows = true;
        s_Mean = there;
        if (s_StoppedFor < k_Silent)
        {
            atomic_fetch_add(&s_Gaps, 1);
            s_Ready = MIN(k_MostReady, s_Ready + k_MoreReady);
        }
    }
    else if (!s_Flows)
        s_StoppedFor += (double)frames / rate;
    if (s_Flows)
    {
        // The PC's clock and the phone's aren't quite the same: a little faster or slower keeps it ready, too little to hear.
        s_Mean += (there - s_Mean) * 0.05;
        each *= 1 + 0.004 * MAX(-1.0, MIN(1.0, (s_Mean - wanted) / (0.02 * k_Rate)));
        s_Ready = MAX(k_Ready, s_Ready - k_LessASecond * frames / rate);
        for (int i = 0; i < frames; i++)
        {
            long long at = (long long)s_Out;
            if (at + 1 >= s_In)
            {
                s_Flows = false;
                s_StoppedFor = 0;
                break;
            }
            float part = (float)(s_Out - (double)at);
            const float* a = s_Sound + 2 * (at % k_Room);
            const float* b = s_Sound + 2 * ((at + 1) % k_Room);
            float left = a[0] + (b[0] - a[0]) * part, right = a[1] + (b[1] - a[1]) * part;
            if (channels == 1)
                samples[i] = 0.5f * (left + right);
            else
            {
                samples[i * channels] = left;
                samples[i * channels + 1] = right;
            }
            s_Out += each;
        }
    }
    os_unfair_lock_unlock(&s_SoundLock);
}

// ---- The connection

static void OnStage(int stage) { }

static void OnStageFailed(int stage, int error)
{
    s_FailedStage = stage;
    s_FailedError = error;
}

static void OnEnded(int error)
{
    atomic_store(&s_Playing, false);
    os_unfair_lock_lock(&s_EndedLock);
    void (^ended)(int, int) = s_Ended;
    s_Ended = nil;
    os_unfair_lock_unlock(&s_EndedLock);
    if (ended != nil)
        ended(error == ML_ERROR_GRACEFUL_TERMINATION ? STEAM_STREAM_ENDED_THERE : error == ML_ERROR_NO_VIDEO_TRAFFIC ? STEAM_STREAM_NO_VIDEO
            : error == ML_ERROR_NO_VIDEO_FRAME || error == ML_ERROR_FRAME_CONVERSION ? STEAM_STREAM_NO_SCREEN : error == ML_ERROR_PROTECTED_CONTENT ? STEAM_STREAM_PROTECTED : STEAM_STREAM_LOST, error);
}

static void OnNothing(void) { }

int SteamStreamStart(const SteamStream* what, void (^ended)(int problem, int detail), int* detail)
{
    SERVER_INFORMATION pc;
    LiInitializeServerInformation(&pc);
    pc.address = what->address;
    pc.serverInfoAppVersion = what->version;
    pc.serverInfoGfeVersion = what->gfe;
    pc.rtspSessionUrl = what->url;
    pc.serverCodecModeSupport = what->video != 0 ? what->video : SCM_H264;

    STREAM_CONFIGURATION how;
    LiInitializeStreamConfiguration(&how);
    how.width = what->width;
    how.height = what->height;
    how.fps = what->perSecond;
    how.clientRefreshRateX100 = 100 * what->perSecond;
    how.bitrate = what->kilobits;
    // Tailscale's packets are smaller than the network's own, and larger ones would be cut in two.
    how.packetSize = what->isVpn ? 1024 : 1392;
    how.streamingRemotely = what->isVpn ? STREAM_CFG_REMOTE : STREAM_CFG_AUTO;
    how.audioConfiguration = AUDIO_CONFIGURATION_STEREO;
    how.supportedVideoFormats = VIDEO_FORMAT_H264 | (VTIsHardwareDecodeSupported(kCMVideoCodecType_HEVC) ? VIDEO_FORMAT_H265 : 0);
    how.colorSpace = COLORSPACE_REC_709;
    how.colorRange = COLOR_RANGE_LIMITED;
    // Tailscale has encrypted everything already.
    how.encryptionFlags = what->isVpn ? ENCFLG_NONE : ENCFLG_ALL;
    memcpy(how.remoteInputAesKey, what->key, sizeof(how.remoteInputAesKey));
    memcpy(how.remoteInputAesIv, what->iv, sizeof(how.remoteInputAesIv));

    DECODER_RENDERER_CALLBACKS video;
    LiInitializeVideoCallbacks(&video);
    video.setup = OnVideoSetup;
    video.start = video.stop = OnNothing;
    video.cleanup = OnVideoCleanup;
    video.submitDecodeUnit = OnPicture;
    video.capabilities = CAPABILITY_REFERENCE_FRAME_INVALIDATION_HEVC;

    AUDIO_RENDERER_CALLBACKS sound;
    LiInitializeAudioCallbacks(&sound);
    sound.init = OnSoundInit;
    sound.start = sound.stop = OnNothing;
    sound.cleanup = OnSoundCleanup;
    sound.decodeAndPlaySample = OnSound;

    CONNECTION_LISTENER_CALLBACKS listener;
    LiInitializeConnectionCallbacks(&listener);
    listener.stageStarting = listener.stageComplete = OnStage;
    listener.stageFailed = OnStageFailed;
    listener.connectionTerminated = OnEnded;

    SetEnded(ended);
    s_FailedStage = s_FailedError = 0;
    atomic_store(&s_Arrived, 0);
    atomic_store(&s_Read, 0);
    atomic_store(&s_Overtaken, 0);
    atomic_store(&s_Shown, 0);
    atomic_store(&s_LateThere, 0);
    atomic_store(&s_LateHere, 0);
    atomic_store(&s_Lost, 0);
    atomic_store(&s_HostTenths, 0);
    atomic_store(&s_HostCount, 0);
    atomic_store(&s_Broken, 0);
    atomic_store(&s_Gaps, 0);
    atomic_store(&s_ReadMicroseconds, 0);
    atomic_store(&s_LastError, 0);
    atomic_store(&s_Reopen, false);
    atomic_store(&s_Playing, true);
    int error = LiStartConnection(&pc, &how, &listener, &video, &sound, NULL, 0, NULL, 0);
    if (error == 0)
        return STEAM_STREAM_FINE;
    atomic_store(&s_Playing, false);
    SetEnded(nil);
    *detail = s_FailedStage * 100000 + abs(s_FailedError != 0 ? s_FailedError : error) % 100000;
    return STEAM_STREAM_BLOCKED;
}

void SteamStreamInterrupt(void) { LiInterruptConnection(); }

void SteamStreamStop(void)
{
    atomic_store(&s_Playing, false);
    SetEnded(nil);
    LiStopConnection();
}

// ---- What the app gives and takes

__attribute__((visibility("default"))) void* CardboardSteam_Picture(void)
{
    return TakeDue();
}

__attribute__((visibility("default"))) void CardboardSteam_Plug(int kind)
{
    if (!atomic_load(&s_Playing))
        return;
    if (kind == STEAM_PAD_NONE)
        LiSendMultiControllerEvent(0, 0, 0, 0, 0, 0, 0, 0, 0);
    else
        LiSendControllerArrivalEvent(0, 1, kind == STEAM_PAD_PLAYSTATION ? LI_CTYPE_PS : LI_CTYPE_XBOX, A_FLAG | B_FLAG | X_FLAG | Y_FLAG | UP_FLAG | DOWN_FLAG | LEFT_FLAG | RIGHT_FLAG |
            LB_FLAG | RB_FLAG | PLAY_FLAG | BACK_FLAG | LS_CLK_FLAG | RS_CLK_FLAG | SPECIAL_FLAG, LI_CCAP_ANALOG_TRIGGERS);
}

static short Stick(float value) { return (short)(MAX(-1.0f, MIN(1.0f, value)) * 32767.0f); }

__attribute__((visibility("default"))) void CardboardSteam_Pad(int buttons, int leftTrigger, int rightTrigger, float leftX, float leftY, float rightX, float rightY)
{
    if (atomic_load(&s_Playing))
        LiSendMultiControllerEvent(0, 1, buttons, (unsigned char)leftTrigger, (unsigned char)rightTrigger, Stick(leftX), Stick(leftY), Stick(rightX), Stick(rightY));
}

__attribute__((visibility("default"))) void CardboardSteam_Point(float x, float y)
{
    enum { k_Wide = 16384, k_High = 9216 };
    if (atomic_load(&s_Playing))
        LiSendMousePositionEvent((short)(MAX(0.0f, MIN(1.0f, x)) * (k_Wide - 1)), (short)(MAX(0.0f, MIN(1.0f, y)) * (k_High - 1)), k_Wide, k_High);
}

__attribute__((visibility("default"))) void CardboardSteam_Press(int down)
{
    if (atomic_load(&s_Playing))
        LiSendMouseButtonEvent(down ? BUTTON_ACTION_PRESS : BUTTON_ACTION_RELEASE, BUTTON_LEFT);
}

__attribute__((visibility("default"))) void CardboardSteam_Stats(float* into, int count)
{
    RTP_VIDEO_STATS network = { 0 };
    uint32_t delay = 0, swing = 0;
    if (atomic_load(&s_Playing))
    {
        LiGetEstimatedRttInfo(&delay, &swing);
        LiGetRTPVideoStats(&network);
    }
    int read = atomic_load(&s_Read);
    float all[] = { (float)atomic_load(&s_Arrived), (float)read, (float)atomic_load(&s_Overtaken), (float)atomic_load(&s_Broken),
        read > 0 ? (float)atomic_load(&s_ReadMicroseconds) / read / 1000.0f : 0.0f, (float)delay, (float)swing, network.byteCountReceived / 1e6f,
        (float)atomic_load(&s_Shown), (float)atomic_load(&s_Lost), (float)atomic_load(&s_Gaps),
        atomic_load(&s_IsHevc) ? 1.0f : 0.0f, (float)atomic_load(&s_LastError), (float)atomic_load(&s_LateThere), (float)atomic_load(&s_LateHere),
        (float)atomic_load(&s_HostTenths), (float)atomic_load(&s_HostCount), 1000.0f * s_KeptFor };
    for (int i = 0; i < count; i++)
        into[i] = i < (int)(sizeof(all) / sizeof(all[0])) ? all[i] : 0.0f;
}
