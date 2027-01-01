// SPDX-License-Identifier: GPL-3.0-or-later
// The stream itself, for pc.m, which starts it on the PC first. Start and Stop wait until they're done and belong on one queue; the rest is for any thread.
#pragma once

#include <stdbool.h>
#import <Foundation/Foundation.h>

typedef struct
{
    const char* address;
    const char* version;
    const char* gfe;
    const char* url;
    // What the PC can send, as Limelight.h's SCM_ flags.
    int video;
    int width, height, perSecond, kilobits;
    // Through a VPN, whose packets are smaller.
    bool isVpn;
    char key[16];
    char iv[16];
} SteamStream;

// Returns a STEAM_STREAM_ problem. ended: called once if it ends by itself after it began, on a thread of the library's own.
int SteamStreamStart(const SteamStream* what, void (^ended)(int problem, int detail), int* detail);
// Has a Start that's still waiting give up.
void SteamStreamInterrupt(void);
void SteamStreamStop(void);
