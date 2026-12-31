// The longest the camera may take over one image, for CameraShutter.cs. The camera still chooses its exposure by itself,
// up to that, and makes up for less light with more gain. Also the phone's own light, for a dark room. The camera has to be locked for configuration.

#import <AVFoundation/AVFoundation.h>
#import <CoreMedia/CoreMedia.h>
#include <math.h>

// seconds: 0 or less for the camera's own limit. Gives what one image takes now, in seconds, its gain, and how many stops darker than it should be it comes out. False if it can't be set.
extern "C" bool CardboardXR_LimitExposure(void* camera, double seconds, double* now, float* gain, float* under)
{
    AVCaptureDevice* device = (__bridge AVCaptureDevice*)camera;
    AVCaptureDeviceFormat* format = device.activeFormat;
    if (format == nil)
        return false;
    if (seconds <= 0)
    {
        device.activeMaxExposureDuration = kCMTimeInvalid;
    }
    else
    {
        // Outside of what the format can do, setting it throws, and Unity's Xcode project is built without exceptions to catch.
        CMTime least = format.minExposureDuration;
        CMTime most = format.maxExposureDuration;
        if (!CMTIME_IS_NUMERIC(least) || !CMTIME_IS_NUMERIC(most))
            return false;
        CMTime longest = CMTimeMinimum(CMTimeMaximum(CMTimeMakeWithSeconds(seconds, 1000000), least), most);
        if (fabs(CMTimeGetSeconds(device.activeMaxExposureDuration) - CMTimeGetSeconds(longest)) > 1e-5)
            device.activeMaxExposureDuration = longest;
    }
    *now = CMTimeGetSeconds(device.exposureDuration);
    *gain = device.ISO;
    *under = -device.exposureTargetOffset;
    return true;
}

// level: from 0, off, to 1. Whether it's on after that. The phone turns it off by itself when it gets too hot.
static __weak AVCaptureDevice* s_Lit;

extern "C" bool CardboardXR_Light(void* camera, float level)
{
    AVCaptureDevice* device = (__bridge AVCaptureDevice*)camera;
    s_Lit = device;
    // Asking for a light it can't give throws too.
    if (!device.hasTorch || !device.torchAvailable)
        return false;
    if (level <= 0)
    {
        if (device.torchMode != AVCaptureTorchModeOff && [device isTorchModeSupported:AVCaptureTorchModeOff])
            device.torchMode = AVCaptureTorchModeOff;
        return false;
    }
    if (device.torchMode == AVCaptureTorchModeOn)
        return true;
    if (![device isTorchModeSupported:AVCaptureTorchModeOn])
        return false;
    return [device setTorchModeOnWithLevel:fminf(level, 1.0f) error:nil];
}

// Turns the light off for when AR has stopped, and there's no camera to be had from it anymore.
extern "C" void CardboardXR_LightOff()
{
    AVCaptureDevice* device = s_Lit;
    if (device == nil || !device.hasTorch || device.torchMode == AVCaptureTorchModeOff || ![device lockForConfiguration:nil])
        return;
    if ([device isTorchModeSupported:AVCaptureTorchModeOff])
        device.torchMode = AVCaptureTorchModeOff;
    [device unlockForConfiguration];
}
