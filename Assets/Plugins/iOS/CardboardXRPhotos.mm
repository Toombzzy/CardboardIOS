// Takes a photo with ARKit's camera, or a picture of the phone's screen, and saves it to the user's photos, for PhotoGestures.cs. The camera is
// ARKit's while 6DoF is on, so the photo comes from it too: a large one where the phone can (iOS 16), or else the image it's on.

#import <ARKit/ARKit.h>
#import <AudioToolbox/AudioToolbox.h>
#import <CoreImage/CoreImage.h>
#import <Photos/Photos.h>
#import <UIKit/UIKit.h>
#include <atomic>

extern "C" UIViewController* UnityGetGLViewController();

// ARFoundation's XRSessionSubsystem.nativePtr on iOS.
typedef struct
{
    int version;
    void* session;
} CardboardXRPhotoSession;

// As PhotoGestures.Saving.
enum { kIdle = 0, kWorking = 1, kSaved = 2, kFailed = 3, kNotAllowed = 4 };
static std::atomic<int> s_State{kIdle};

// The camera's shutter.
static const SystemSoundID kShutter = 1108;

// iOS asks the user the first time. Adding is all it's allowed to do.
static void Save(NSData* jpeg)
{
    if (jpeg == nil)
    {
        s_State = kFailed;
        return;
    }
    [PHPhotoLibrary requestAuthorizationForAccessLevel:PHAccessLevelAddOnly handler:^(PHAuthorizationStatus status) {
        if (status != PHAuthorizationStatusAuthorized && status != PHAuthorizationStatusLimited)
        {
            s_State = kNotAllowed;
            return;
        }
        [[PHPhotoLibrary sharedPhotoLibrary] performChanges:^{
            PHAssetCreationRequest* request = [PHAssetCreationRequest creationRequestForAsset];
            [request addResourceWithType:PHAssetResourceTypePhoto data:jpeg options:nil];
        } completionHandler:^(BOOL success, NSError* error) {
            if (!success)
                NSLog(@"[Photos] Not saved: %@", error);
            s_State = success ? kSaved : kFailed;
        }];
    }];
}

// Takes the image over, turns it upright and saves it, off the main thread.
static void SaveImage(CVPixelBufferRef image, int orientation)
{
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
        @autoreleasepool
        {
            static CIContext* context;
            static dispatch_once_t once;
            dispatch_once(&once, ^{ context = [CIContext context]; });
            CIImage* upright = [[CIImage imageWithCVPixelBuffer:image] imageByApplyingCGOrientation:(CGImagePropertyOrientation)orientation];
            CGColorSpaceRef colors = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
            NSData* jpeg = [context JPEGRepresentationOfImage:upright colorSpace:colors options:@{}];
            CGColorSpaceRelease(colors);
            CVPixelBufferRelease(image);
            Save(jpeg);
        }
    });
}

static bool SaveFrame(ARFrame* frame, int orientation)
{
    if (frame == nil)
        return false;
    // Only the image is kept: ARKit stops sending frames if they're held on to.
    SaveImage(CVPixelBufferRetain(frame.capturedImage), orientation);
    return true;
}

// orientation is an EXIF one (HandSighting.Orientation).
extern "C" void CardboardXR_TakePhoto(void* nativeSession, int orientation)
{
    ARSession* session = nativeSession == NULL ? nil : (__bridge ARSession*)((CardboardXRPhotoSession*)nativeSession)->session;
    if (session == nil)
    {
        s_State = kFailed;
        return;
    }
    s_State = kWorking;
    AudioServicesPlaySystemSound(kShutter);
    if (@available(iOS 16.0, *))
    {
        // ARKit may take long over a large one, or never answer: then it's the image it's on. Whichever is first; both on the main thread.
        __block BOOL done = NO;
        void (^smaller)(NSString*) = ^(NSString* why) {
            done = YES;
            NSLog(@"[Photos] No large photo, so a smaller one: %@", why);
            if (!SaveFrame(session.currentFrame, orientation))
                s_State = kFailed;
        };
        [session captureHighResolutionFrameWithCompletion:^(ARFrame* frame, NSError* error) {
            // Kept beyond this block, in case it isn't on the main thread.
            dispatch_async(dispatch_get_main_queue(), ^{
                if (done)
                    return;
                if (frame == nil)
                    smaller(error.localizedDescription);
                else
                    done = SaveFrame(frame, orientation);
            });
        }];
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(1.5 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
            if (!done)
                smaller(@"it took too long");
        });
        return;
    }
    if (!SaveFrame(session.currentFrame, orientation))
        s_State = kFailed;
}

// pixels is what Unity drew, RGBA with its bottom row first. Web pages lie over Unity's view, inside it, and are drawn on top. What a page may not
// have copied, such as Crunchyroll's videos, iOS leaves black.
extern "C" void CardboardXR_TakeScreenshot(const unsigned char* pixels, int width, int height)
{
    UIView* unity = UnityGetGLViewController().view;
    if (unity == nil || pixels == NULL || width <= 0 || height <= 0)
    {
        s_State = kFailed;
        return;
    }
    s_State = kWorking;
    AudioServicesPlaySystemSound(kShutter);
    CFDataRef data = CFDataCreate(NULL, pixels, (CFIndex)width * height * 4);
    CGDataProviderRef provider = CGDataProviderCreateWithCFData(data);
    CGColorSpaceRef colors = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGImageRef drawn = CGImageCreate(width, height, 8, 32, (size_t)width * 4, colors, (CGBitmapInfo)kCGImageAlphaNoneSkipLast, provider, NULL, false,
        kCGRenderingIntentDefault);
    CGRect bounds = unity.bounds;
    UIGraphicsImageRendererFormat* format = [UIGraphicsImageRendererFormat preferredFormat];
    format.opaque = YES;
    format.scale = unity.window.screen.nativeScale > 0 ? unity.window.screen.nativeScale : 3.0;
    UIGraphicsImageRenderer* renderer = [[UIGraphicsImageRenderer alloc] initWithBounds:bounds format:format];
    UIImage* picture = [renderer imageWithActions:^(UIGraphicsImageRendererContext* context) {
        // UIKit's axes are upside down to Core Graphics, which so draws an image's first row at the bottom: where Unity's belongs.
        CGContextDrawImage(context.CGContext, bounds, drawn);
        for (UIView* over in unity.subviews)
        {
            if (!over.hidden && over.alpha > 0.01)
                [over drawViewHierarchyInRect:over.frame afterScreenUpdates:NO];
        }
    }];
    CGImageRelease(drawn);
    CGColorSpaceRelease(colors);
    CGDataProviderRelease(provider);
    CFRelease(data);
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{ Save(UIImagePNGRepresentation(picture)); });
}

extern "C" int CardboardXR_PhotoState()
{
    return s_State;
}
