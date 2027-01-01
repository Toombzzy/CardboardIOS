// What iOS says about the device's state, for the logs: its thermal state, which Unity's player
// acts on without telling scripts, and the screen's maximum frame rate. DeviceState.cs is the C#
// side. Also how many frames ahead Unity's display link works.

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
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
