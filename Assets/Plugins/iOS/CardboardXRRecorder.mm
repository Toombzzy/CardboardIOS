// Records what the user sees as an ordinary video and puts it in their photos, for ViewRecorder.cs. Unity hands over one eye's picture, without the lenses'
// bending, and what it plays; the iPhone's own video chip makes the film. All of it but one copy happens away from the main thread, and a picture that
// can't be taken at once is left out rather than waited for. Web pages' sound, such as YouTube's, never passes through the app and isn't in it.

#import <AVFoundation/AVFoundation.h>
#import <AudioToolbox/AudioToolbox.h>
#import <Photos/Photos.h>
#import <QuartzCore/QuartzCore.h>
#import <UIKit/UIKit.h>
#include <atomic>

// As ViewRecorder.State.
enum { kIdle = 0, kRecording = 1, kSaving = 2, kSaved = 3, kFailed = 4, kNotAllowed = 5 };
static std::atomic<int> s_State{kIdle};
// Pictures and sound on their way to the queue: when it falls behind, as on a hot phone, more only makes it worse.
static std::atomic<int> s_Waiting{0};
static std::atomic<int> s_LeftOut{0};
static const int kMostWaiting = 6;

// iOS's own sounds for the start and end of a video.
static const SystemSoundID kBegin = 1117;
static const SystemSoundID kEnd = 1118;

// Only used on the queue, but for the pool and the start, which are set before anything else is sent there.
static AVAssetWriter* s_Writer;
static AVAssetWriterInput* s_Video;
static AVAssetWriterInputPixelBufferAdaptor* s_Pictures;
static AVAssetWriterInput* s_Audio;
static CMAudioFormatDescriptionRef s_Format;
static CVPixelBufferPoolRef s_Pool;
static NSURL* s_File;
static int s_Width, s_Height;
static double s_Began;
static double s_LastPicture;
static double s_Rate;
static int64_t s_Samples;

static dispatch_queue_t Queue()
{
    static dispatch_queue_t queue;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ queue = dispatch_queue_create("cardboardxr.recorder", dispatch_queue_attr_make_with_qos_class(DISPATCH_QUEUE_SERIAL, QOS_CLASS_USER_INITIATED, 0)); });
    return queue;
}

// The app's folder in Files, where a recording stays if it can't be put in the photos.
static NSURL* NewFile()
{
    NSURL* folder = [[NSFileManager.defaultManager URLsForDirectory:NSDocumentDirectory inDomains:NSUserDomainMask].firstObject URLByAppendingPathComponent:@"Recordings" isDirectory:YES];
    [NSFileManager.defaultManager createDirectoryAtURL:folder withIntermediateDirectories:YES attributes:nil error:nil];
    NSDateFormatter* format = [[NSDateFormatter alloc] init];
    format.locale = [NSLocale localeWithLocaleIdentifier:@"en_US_POSIX"];
    format.dateFormat = @"yyyy-MM-dd HH.mm.ss";
    return [folder URLByAppendingPathComponent:[[format stringFromDate:[NSDate date]] stringByAppendingString:@".mov"]];
}

static bool Open(int width, int height, int perSecond)
{
    NSError* error = nil;
    s_Writer = [[AVAssetWriter alloc] initWithURL:s_File fileType:AVFileTypeQuickTimeMovie error:&error];
    if (s_Writer == nil)
    {
        NSLog(@"[Recorder] No file to write to: %@", error);
        return false;
    }
    // If the app ends midway, what was written until then can still be played.
    s_Writer.movieFragmentInterval = CMTimeMakeWithSeconds(5, 600);
    NSDictionary* video = @{
        AVVideoCodecKey : AVVideoCodecTypeH264,
        AVVideoWidthKey : @(width),
        AVVideoHeightKey : @(height),
        AVVideoColorPropertiesKey : @{
            AVVideoColorPrimariesKey : AVVideoColorPrimaries_ITU_R_709_2,
            AVVideoTransferFunctionKey : AVVideoTransferFunction_ITU_R_709_2,
            AVVideoYCbCrMatrixKey : AVVideoYCbCrMatrix_ITU_R_709_2,
        },
        AVVideoCompressionPropertiesKey : @{
            AVVideoAverageBitRateKey : @(12000000),
            AVVideoExpectedSourceFrameRateKey : @(perSecond),
            AVVideoMaxKeyFrameIntervalDurationKey : @(2),
            AVVideoAllowFrameReorderingKey : @(NO),
            AVVideoProfileLevelKey : AVVideoProfileLevelH264HighAutoLevel,
        },
    };
    s_Video = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:video];
    s_Video.expectsMediaDataInRealTime = YES;
    s_Pictures = [AVAssetWriterInputPixelBufferAdaptor assetWriterInputPixelBufferAdaptorWithAssetWriterInput:s_Video sourcePixelBufferAttributes:nil];
    NSDictionary* audio = @{ AVFormatIDKey : @(kAudioFormatMPEG4AAC), AVSampleRateKey : @(s_Rate), AVNumberOfChannelsKey : @2, AVEncoderBitRateKey : @128000 };
    s_Audio = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeAudio outputSettings:audio];
    s_Audio.expectsMediaDataInRealTime = YES;
    if (![s_Writer canAddInput:s_Video] || ![s_Writer canAddInput:s_Audio])
    {
        NSLog(@"[Recorder] The phone can't make such a video");
        return false;
    }
    [s_Writer addInput:s_Video];
    [s_Writer addInput:s_Audio];
    AudioStreamBasicDescription sound = {};
    sound.mSampleRate = s_Rate;
    sound.mFormatID = kAudioFormatLinearPCM;
    sound.mFormatFlags = kAudioFormatFlagIsFloat | kAudioFormatFlagIsPacked;
    sound.mBytesPerPacket = sound.mBytesPerFrame = 2 * sizeof(float);
    sound.mFramesPerPacket = 1;
    sound.mChannelsPerFrame = 2;
    sound.mBitsPerChannel = 32;
    if (CMAudioFormatDescriptionCreate(kCFAllocatorDefault, &sound, 0, NULL, 0, NULL, NULL, &s_Format) != noErr)
        return false;
    if (![s_Writer startWriting])
    {
        NSLog(@"[Recorder] Didn't start: %@", s_Writer.error);
        return false;
    }
    [s_Writer startSessionAtSourceTime:kCMTimeZero];
    return true;
}

static void Drop()
{
    s_Writer = nil;
    s_Video = nil;
    s_Pictures = nil;
    s_Audio = nil;
    if (s_Format != NULL)
        CFRelease(s_Format);
    s_Format = NULL;
}

// On the queue. samples: left and right in turn, or NULL for silence.
static void AddSound(const float* samples, int frames)
{
    if (s_Audio == nil || frames <= 0 || !s_Audio.readyForMoreMediaData)
        return;
    size_t size = (size_t)frames * 2 * sizeof(float);
    CMBlockBufferRef block = NULL;
    if (CMBlockBufferCreateWithMemoryBlock(kCFAllocatorDefault, NULL, size, kCFAllocatorDefault, NULL, 0, size, kCMBlockBufferAssureMemoryNowFlag, &block) != noErr)
        return;
    if (samples != NULL)
        CMBlockBufferReplaceDataBytes(samples, block, 0, size);
    else
        CMBlockBufferFillDataBytes(0, block, 0, size);
    CMSampleBufferRef buffer = NULL;
    if (CMAudioSampleBufferCreateReadyWithPacketDescriptions(kCFAllocatorDefault, block, s_Format, frames, CMTimeMake(s_Samples, (int32_t)s_Rate), NULL, &buffer) == noErr)
    {
        if ([s_Audio appendSampleBuffer:buffer])
            s_Samples += frames;
        CFRelease(buffer);
    }
    CFRelease(block);
}

// On the queue: silence until there, so that sound and picture stay together whatever was missed. The writer waits with one while the other has nothing.
static void SilenceUntil(double seconds)
{
    int64_t missing = (int64_t)(seconds * s_Rate) - s_Samples;
    // A second at a time, as a long pause may have been.
    while (missing > 0 && s_Audio != nil && s_Audio.readyForMoreMediaData)
    {
        int frames = (int)MIN(missing, (int64_t)s_Rate);
        int64_t before = s_Samples;
        AddSound(NULL, frames);
        if (s_Samples == before)
            return;
        missing -= frames;
    }
}

static void Finish(bool saved, int state)
{
    if (!saved)
        NSLog(@"[Recorder] It's in the app's folder in Files: %@", s_File.lastPathComponent);
    s_State = state;
}

// iOS asks the user the first time. Adding is all it's allowed to do.
static void SaveToPhotos()
{
    NSURL* file = s_File;
    [PHPhotoLibrary requestAuthorizationForAccessLevel:PHAccessLevelAddOnly handler:^(PHAuthorizationStatus status) {
        if (status != PHAuthorizationStatusAuthorized && status != PHAuthorizationStatusLimited)
        {
            Finish(false, kNotAllowed);
            return;
        }
        [[PHPhotoLibrary sharedPhotoLibrary] performChanges:^{
            PHAssetResourceCreationOptions* options = [[PHAssetResourceCreationOptions alloc] init];
            options.shouldMoveFile = YES;
            [[PHAssetCreationRequest creationRequestForAsset] addResourceWithType:PHAssetResourceTypeVideo fileURL:file options:options];
        } completionHandler:^(BOOL success, NSError* error) {
            if (!success)
                NSLog(@"[Recorder] Not put in the photos: %@", error);
            Finish(success, success ? kSaved : kFailed);
        }];
    }];
}

// rate: of the sound, a second. Returns whether it's recording now; if the file can't be made, State says so soon after.
extern "C" int CardboardXR_RecordStart(int width, int height, int perSecond, int rate)
{
    int state = s_State;
    // Pictures of one that failed may still be on the queue, which use the pool.
    if (state == kRecording || state == kSaving || s_Waiting > 0 || width <= 0 || height <= 0 || rate <= 0)
        return 0;
    if (s_Pool != NULL)
        CVPixelBufferPoolRelease(s_Pool);
    s_Pool = NULL;
    NSDictionary* picture = @{
        (id)kCVPixelBufferPixelFormatTypeKey : @(kCVPixelFormatType_32BGRA),
        (id)kCVPixelBufferWidthKey : @(width),
        (id)kCVPixelBufferHeightKey : @(height),
        (id)kCVPixelBufferIOSurfacePropertiesKey : @{},
    };
    if (CVPixelBufferPoolCreate(kCFAllocatorDefault, NULL, (__bridge CFDictionaryRef)picture, &s_Pool) != kCVReturnSuccess)
        return 0;
    s_Width = width;
    s_Height = height;
    s_LeftOut = 0;
    s_Began = CACurrentMediaTime();
    s_State = kRecording;
    AudioServicesPlaySystemSound(kBegin);
    dispatch_async(Queue(), ^{
        s_File = NewFile();
        s_Rate = rate;
        s_Samples = 0;
        s_LastPicture = -1;
        if (Open(width, height, perSecond))
            return;
        Drop();
        [NSFileManager.defaultManager removeItemAtURL:s_File error:nil];
        s_State = kFailed;
    });
    return 1;
}

// Whether there's room for another picture now: asked before the graphics chip is given any work for one.
extern "C" int CardboardXR_RecordReady()
{
    if (s_State != kRecording)
        return 0;
    if (s_Waiting < kMostWaiting)
        return 1;
    s_LeftOut++;
    return 0;
}

// The pool's own memory is what the video chip reads. On the queue.
static CVPixelBufferRef Copied(const void* pixels)
{
    CVPixelBufferRef buffer = NULL;
    if (s_Pool == NULL || CVPixelBufferPoolCreatePixelBuffer(kCFAllocatorDefault, s_Pool, &buffer) != kCVReturnSuccess)
        return NULL;
    CVPixelBufferLockBaseAddress(buffer, 0);
    char* into = (char*)CVPixelBufferGetBaseAddress(buffer);
    size_t row = CVPixelBufferGetBytesPerRow(buffer), wanted = (size_t)s_Width * 4;
    if (row == wanted)
        memcpy(into, pixels, wanted * s_Height);
    else
        for (int y = 0; y < s_Height; y++)
            memcpy(into + y * row, (const char*)pixels + y * wanted, wanted);
    CVPixelBufferUnlockBaseAddress(buffer, 0);
    return buffer;
}

// pixels: BGRA, the top row first, which stay as they are until inUse is set to 0 here. seconds: when it was seen, since the start.
extern "C" void CardboardXR_RecordPicture(const void* pixels, int length, double seconds, int* inUse)
{
    if (s_State != kRecording || pixels == NULL || length != s_Width * s_Height * 4)
    {
        __atomic_store_n(inUse, 0, __ATOMIC_RELEASE);
        return;
    }
    s_Waiting++;
    dispatch_async(Queue(), ^{
        CVPixelBufferRef buffer = Copied(pixels);
        __atomic_store_n(inUse, 0, __ATOMIC_RELEASE);
        if (buffer == NULL)
        {
            s_LeftOut++;
            s_Waiting--;
            return;
        }
        if (s_Video != nil && s_Writer.status == AVAssetWriterStatusWriting && seconds > s_LastPicture)
        {
            // Sound is a little behind by nature; more than this and there is none.
            SilenceUntil(seconds - 0.5);
            if (!s_Video.readyForMoreMediaData)
                s_LeftOut++;
            else if ([s_Pictures appendPixelBuffer:buffer withPresentationTime:CMTimeMakeWithSeconds(seconds, 90000)])
                s_LastPicture = seconds;
        }
        else if (s_Writer != nil && s_Writer.status == AVAssetWriterStatusFailed && s_State == kRecording)
        {
            NSLog(@"[Recorder] Stopped by iOS: %@", s_Writer.error);
            Drop();
            s_State = kFailed;
        }
        CVPixelBufferRelease(buffer);
        s_Waiting--;
    });
}

// What Unity plays, on its sound thread.
extern "C" void CardboardXR_RecordSound(const float* samples, int frames, int channels)
{
    if (s_State != kRecording || samples == NULL || frames <= 0 || channels <= 0)
        return;
    double now = CACurrentMediaTime() - s_Began;
    NSMutableData* both = [NSMutableData dataWithLength:(NSUInteger)frames * 2 * sizeof(float)];
    float* into = (float*)both.mutableBytes;
    for (int i = 0; i < frames; i++)
    {
        into[2 * i] = samples[i * channels];
        into[2 * i + 1] = samples[i * channels + (channels > 1 ? 1 : 0)];
    }
    dispatch_async(Queue(), ^{
        double ahead = s_Samples / s_Rate - now;
        // Off by more than is heard as late: skip or wait, and go on from there.
        if (ahead > 0.15)
            return;
        if (ahead < -0.15)
            SilenceUntil(now);
        AddSound((const float*)both.bytes, frames);
    });
}

extern "C" void CardboardXR_RecordStop()
{
    int recording = kRecording;
    if (!s_State.compare_exchange_strong(recording, kSaving))
        return;
    AudioServicesPlaySystemSound(kEnd);
    // Also when it's stopped because the app is left.
    UIApplication* app = UIApplication.sharedApplication;
    __block UIBackgroundTaskIdentifier task = [app beginBackgroundTaskWithExpirationHandler:^{
        [app endBackgroundTask:task];
        task = UIBackgroundTaskInvalid;
    }];
    dispatch_async(Queue(), ^{
        void (^end)(void) = ^{
            dispatch_async(dispatch_get_main_queue(), ^{
                if (task != UIBackgroundTaskInvalid)
                    [app endBackgroundTask:task];
                task = UIBackgroundTaskInvalid;
            });
        };
        if (s_Writer == nil || s_Writer.status != AVAssetWriterStatusWriting || s_LastPicture < 0)
        {
            NSLog(@"[Recorder] Nothing to save: %@", s_Writer.error);
            if (s_Writer.status == AVAssetWriterStatusWriting)
                [s_Writer cancelWriting];
            Drop();
            s_State = kFailed;
            end();
            return;
        }
        AVAssetWriter* writer = s_Writer;
        [s_Video markAsFinished];
        [s_Audio markAsFinished];
        // Sound that was already on its way comes after this, and iOS ends the app over any that's added to a finished one.
        s_Video = nil;
        s_Audio = nil;
        [writer finishWritingWithCompletionHandler:^{
            dispatch_async(Queue(), ^{
                bool done = writer.status == AVAssetWriterStatusCompleted;
                if (!done)
                    NSLog(@"[Recorder] Not finished: %@", writer.error);
                Drop();
                if (done)
                    SaveToPhotos();
                else
                    s_State = kFailed;
                end();
            });
        }];
    });
}

extern "C" int CardboardXR_RecordState() { return s_State; }

// How many pictures were left out for being late.
extern "C" int CardboardXR_RecordLeftOut() { return s_LeftOut; }
