// The longest the camera may take over one image, for CameraShutter.cs. The camera still chooses its exposure by itself,
// up to that, and makes up for less light with more gain. The camera has to be locked for configuration.

#import <AVFoundation/AVFoundation.h>
#import <CoreMedia/CoreMedia.h>

// seconds: 0 or less for the camera's own limit. Gives what one image takes now, in seconds, and its gain. False if it can't be set.
extern "C" bool CardboardXR_LimitExposure(void* camera, double seconds, double* now, float* gain)
{
    if (camera == nullptr)
        return false;
    AVCaptureDevice* device = (__bridge AVCaptureDevice*)camera;
    @try
    {
        if (seconds <= 0)
        {
            device.activeMaxExposureDuration = kCMTimeInvalid;
        }
        else
        {
            // Outside of what the format can do, setting it throws.
            CMTime longest = CMTimeMakeWithSeconds(seconds, 1000000);
            longest = CMTimeMaximum(longest, device.activeFormat.minExposureDuration);
            longest = CMTimeMinimum(longest, device.activeFormat.maxExposureDuration);
            if (fabs(CMTimeGetSeconds(device.activeMaxExposureDuration) - CMTimeGetSeconds(longest)) > 1e-5)
                device.activeMaxExposureDuration = longest;
        }
        *now = CMTimeGetSeconds(device.exposureDuration);
        *gain = device.ISO;
        return true;
    }
    @catch (NSException* exception)
    {
        NSLog(@"[Camera] The exposure can't be limited: %@", exception.reason);
        return false;
    }
}
