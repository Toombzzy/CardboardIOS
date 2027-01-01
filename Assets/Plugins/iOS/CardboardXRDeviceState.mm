// What iOS says about the device's state, for the logs: its thermal state, which Unity's player
// acts on without telling scripts, and the screen's maximum frame rate. DeviceState.cs is the C#
// side. Also how many frames ahead Unity's display link works, and keeping it going when a Bluetooth device comes or goes.

#import <AVFoundation/AVFoundation.h>
#import <Foundation/Foundation.h>
#import <GameController/GameController.h>
#import <QuartzCore/QuartzCore.h>
#import <UIKit/UIKit.h>
#import <atomic>
#import "UnityAppController.h"

// NSProcessInfoThermalState: 0 nominal, 1 fair, 2 serious, 3 critical.
extern "C" int CardboardXR_ThermalState()
{
    return (int)[NSProcessInfo processInfo].thermalState;
}

extern "C" int CardboardXR_ScreenMaximumFramesPerSecond()
{
    return (int)[UIScreen mainScreen].maximumFramesPerSecond;
}

// Whether Unity can be asked for one frame at a time. Only its Metal display link takes that. Before it has one, as while the first scene loads, and on a hot phone, where
// it uses the older kind, it hands the number to CAMetalLayer.maximumDrawableCount, which takes 2 or 3 and ends the app over anything else.
extern "C" int CardboardXR_TakesOneFrame()
{
#if UNITY_USES_METAL_DISPLAY_LINK
    if (@available(iOS 17.0, *))
    {
        UnityAppController* app = GetAppController();
        return app.unityUsesMetalDisplayLink && app.unityMetalDisplayLink != nil ? 1 : 0;
    }
#endif
    return 0;
}

// How many frames there are from when a frame is begun to when it's shown. Unity goes back to its own choice whenever it makes a new display link, which it
// does as the phone heats up and cools down, so this is asked for again and again. Gives what it is, or 0 with the older kind of link, which has none.
extern "C" int CardboardXR_FrameLatency(int frames)
{
#if UNITY_USES_METAL_DISPLAY_LINK
    if (@available(iOS 17.0, *))
    {
        UnityAppController* app = GetAppController();
        if (app.unityUsesMetalDisplayLink && app.unityMetalDisplayLink != nil)
        {
            CAMetalDisplayLink* link = app.unityMetalDisplayLink;
            if (link.preferredFrameLatency != (float)frames)
                link.preferredFrameLatency = (float)frames;
            return frames;
        }
    }
#endif
    return 0;
}

// A Joy-Con that connected stopped the picture for a second, twice (the log of 2026-12-31), while the app itself had only 10 ms of work: iOS draws its own message over the app then, and with one
// frame at a time there was none to spare. So as a device comes or goes the display link gets a second frame, and if it still asks for nothing while the main thread is free, it's given that and
// started again. FramePace takes the second frame back after a few seconds.
static const CFTimeInterval k_Tick = 0.05;
static const CFTimeInterval k_Silent = 0.15;

static std::atomic<int> s_News(0);
static dispatch_source_t s_Watch = nil;
// On the main thread only. Since when nothing was asked for with the main thread free, and when this last looked.
static CFTimeInterval s_Since = 0;
static CFTimeInterval s_LookedAt = 0;
static CFTimeInterval s_FreeFor = 0;
static bool s_Restarted = false;

static void GiveASecondFrame(bool restart)
{
#if UNITY_USES_METAL_DISPLAY_LINK
    if (@available(iOS 17.0, *))
    {
        UnityAppController* app = GetAppController();
        CAMetalDisplayLink* link = app.unityUsesMetalDisplayLink ? app.unityMetalDisplayLink : nil;
        // Unity pauses it in the background, which has to stay so.
        if (link == nil || link.paused)
            return;
        link.preferredFrameLatency = 2;
        if (restart)
        {
            link.paused = YES;
            link.paused = NO;
        }
    }
#endif
}

static void Look()
{
    CFTimeInterval now = CACurrentMediaTime();
    bool wasFree = now - s_LookedAt < 3 * k_Tick;
    s_LookedAt = now;
    // Something kept the main thread itself busy, such as a loading scene, or the app was away: that's no fault of the display link's.
    if (!wasFree || UIApplication.sharedApplication.applicationState != UIApplicationStateActive)
    {
        s_Since = now;
        return;
    }
    s_FreeFor = now - s_Since;
    if (s_FreeFor < k_Silent || s_Restarted)
        return;
    s_Restarted = true;
    GiveASecondFrame(true);
}

static void Tell(int news)
{
    s_News |= news;
    dispatch_async(dispatch_get_main_queue(), ^{ GiveASecondFrame(false); });
}

static void Begin()
{
    NSNotificationCenter* center = NSNotificationCenter.defaultCenter;
    for (NSNotificationName name in @[GCControllerDidConnectNotification, GCControllerDidDisconnectNotification])
        [center addObserverForName:name object:nil queue:nil usingBlock:^(NSNotification* note) { Tell(1); }];
    // Headphones. iOS also tells of what the app itself changed, which is none of this. It calls from a thread of its own.
    [center addObserverForName:AVAudioSessionRouteChangeNotification object:nil queue:nil usingBlock:^(NSNotification* note) {
        NSUInteger reason = [note.userInfo[AVAudioSessionRouteChangeReasonKey] unsignedIntegerValue];
        if (reason == AVAudioSessionRouteChangeReasonNewDeviceAvailable || reason == AVAudioSessionRouteChangeReasonOldDeviceUnavailable)
            Tell(2);
    }];
    s_Watch = dispatch_source_create(DISPATCH_SOURCE_TYPE_TIMER, 0, 0, dispatch_get_main_queue());
    dispatch_source_set_timer(s_Watch, DISPATCH_TIME_NOW, (uint64_t)(k_Tick * NSEC_PER_SEC), (uint64_t)(0.01 * NSEC_PER_SEC));
    dispatch_source_set_event_handler(s_Watch, ^{ Look(); });
    dispatch_resume(s_Watch);
}

// Every frame, on the main thread. Gives what has happened since the last one, as bits: 1 a controller came or went, 2 headphones did, 4 the display link was started again. freeFor is how long
// the main thread had nothing to do before this frame, in seconds, as far as the looks at it can tell.
extern "C" int CardboardXR_FrameBegan(float* freeFor)
{
    if (s_Watch == nil)
        Begin();
    int news = s_News.exchange(0) | (s_Restarted ? 4 : 0);
    *freeFor = (float)s_FreeFor;
    s_Since = CACurrentMediaTime();
    s_FreeFor = 0;
    s_Restarted = false;
    return news;
}
