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

#ifdef __cplusplus
}
#endif
