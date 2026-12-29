// The longest the camera may take over one image, for CameraShutter.cs. The camera still chooses its exposure by itself,
// up to that, and makes up for less light with more gain. The camera has to be locked for configuration.

#import <AVFoundation/AVFoundation.h>
#import <CoreMedia/CoreMedia.h>
#include <math.h>

// seconds: 0 or less for the camera's own limit. Gives what one image takes now, in seconds, and its gain. False if it can't be set.
extern "C" bool CardboardXR_LimitExposure(void* camera, double seconds, double* now, float* gain)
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
    return true;
}
