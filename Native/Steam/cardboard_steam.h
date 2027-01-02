// SPDX-License-Identifier: GPL-3.0-or-later
// What the app calls in Steam.framework (Assets/Plugins/iOS/CardboardXRSteam.mm, SteamNative.cs). Everything returns at once: the PC is talked to on a thread of the framework's own, and
// how far it is is read with State.
#pragma once

#ifdef __cplusplus
extern "C" {
#endif

// As SteamState in SteamNative.cs.
enum
{
    STEAM_OFF,
    // Asking the PC who it is and what it can start.
    STEAM_LOOKING,
    // It's there, and doesn't know this phone. Problem says why if it once did.
    STEAM_NOT_PAIRED,
    // The PIN is shown until it's typed in on the PC.
    STEAM_PAIRING,
    // Paired, and its apps are known.
    STEAM_READY,
    STEAM_FAILED,
};

// As SteamProblem in SteamNative.cs.
enum
{
    STEAM_FINE,
    // This phone has no internet at all.
    STEAM_NO_NETWORK,
    // iOS keeps the app from the network at home.
    STEAM_NOT_ALLOWED,
    STEAM_TAILSCALE_OFF,
    // No PC by that name.
    STEAM_NOT_FOUND,
    // Nothing came back in time.
    STEAM_NO_ANSWER,
    // Something is there, and Sunshine isn't.
    STEAM_REFUSED,
    STEAM_WRONG_PIN,
    // Nobody typed it in in time, or the connection was cut meanwhile.
    STEAM_PIN_LATE,
    STEAM_DECLINED,
    STEAM_BUSY,
    // Not the one that was paired.
    STEAM_OTHER_PC,
    // It no longer knows this phone.
    STEAM_FORGOTTEN,
    STEAM_KEYS,
    STEAM_ODD_ANSWER,
};

enum
{
    STEAM_TEXT_PIN,
    STEAM_TEXT_NAME,
    // One a line: its number, a tab and its name.
    STEAM_TEXT_APPS,
};

enum
{
    // How long the PC takes to answer, in milliseconds, as it usually is and at its worst. 0 until it's measured.
    STEAM_NUMBER_DELAY,
    STEAM_NUMBER_WORST,
    // The kinds of video the PC can send, as Limelight.h's SCM_ flags.
    STEAM_NUMBER_VIDEO,
    // 1 on Wi-Fi, 0 on mobile data.
    STEAM_NUMBER_WIFI,
};

// How far the stream is, as SteamStream in SteamNative.cs.
enum
{
    STEAM_STREAM_OFF,
    // Starting it on the PC, and then the connection.
    STEAM_STREAM_STARTING,
    STEAM_STREAM_ON,
    // It ended by itself, or didn't begin: StreamProblem says why.
    STEAM_STREAM_ENDED,
};

// As SteamStreamProblem there.
enum
{
    STEAM_STREAM_FINE,
    // The PC didn't answer.
    STEAM_STREAM_NO_ANSWER,
    // It no longer knows this phone.
    STEAM_STREAM_FORGOTTEN,
    // It has no screen it could show, or can't make a video of it.
    STEAM_STREAM_NO_SCREEN,
    // It wouldn't start it.
    STEAM_STREAM_DECLINED,
    // It said yes, but what's sent doesn't come through.
    STEAM_STREAM_BLOCKED,
    STEAM_STREAM_NO_VIDEO,
    STEAM_STREAM_LOST,
    // Somebody ended it on the PC.
    STEAM_STREAM_ENDED_THERE,
    STEAM_STREAM_PROTECTED,
};

// The controller the PC believes it has.
enum
{
    STEAM_PAD_NONE,
    STEAM_PAD_XBOX,
    STEAM_PAD_PLAYSTATION,
};

// host: a name or an address, IPv6 without brackets. port: Sunshine's for plain requests, 47989 unless it was changed.
void CardboardSteam_Look(const char* host, int port);
// Needs a Look first.
void CardboardSteam_Pair(void);
// Stops what's going on.
void CardboardSteam_Cancel(void);
// Forgets the PC and this phone's own keys.
void CardboardSteam_Forget(void);
int CardboardSteam_State(void);
int CardboardSteam_Problem(void);
// iOS's or the library's own number for the problem, for the log.
int CardboardSteam_Detail(void);
int CardboardSteam_TailscaleIsOn(void);
int CardboardSteam_Number(int what);
// To be freed with free().
char* CardboardSteam_Text(int what);

// Starts one of the apps on the PC and shows it, or goes on with it if it's running there. Needs a Look that got as far as STEAM_READY.
void CardboardSteam_Play(int app, int width, int height, int perSecond, int kilobits);
// Ends the stream. What runs on the PC goes on there.
void CardboardSteam_Leave(void);
int CardboardSteam_Stream(void);
int CardboardSteam_StreamProblem(void);
int CardboardSteam_StreamDetail(void);
// Once for every frame that's shown: the picture that's due, a CVPixelBufferRef to be released, or NULL to go on with the last one.
void* CardboardSteam_Picture(void);
// Fills in the sound, on any thread.
void CardboardSteam_Sound(float* samples, int frames, int channels, int rate);
// Takes the PC's controller away, or gives it one, as if it's plugged in. Nothing may be sent for it in between. It has none until this is called.
void CardboardSteam_Plug(int kind);
// buttons: Limelight.h's flags. The triggers from 0 to 255, the sticks from -1 to 1, up and right above 0.
void CardboardSteam_Pad(int buttons, int leftTrigger, int rightTrigger, float leftX, float leftY, float rightX, float rightY);
// The mouse, from 0 to 1 across and down the picture, and its left button.
void CardboardSteam_Point(float x, float y);
void CardboardSteam_Press(int down);
// Pictures that arrived, were read, were overtaken and couldn't be read; milliseconds to read one; milliseconds there and back, and how much that swings; megabytes, from 0 again after 4295; pictures shown;
// pictures that never came whole; gaps in the sound; 1 for HEVC; what the video chip last complained of; pictures the PC was late to make, and the network was late to bring; tenths of a millisecond
// the PC took, for how many pictures; milliseconds each waits here to be shown evenly. The counts are since it began.
void CardboardSteam_Stats(float* into, int count);

#ifdef __cplusplus
}
#endif
