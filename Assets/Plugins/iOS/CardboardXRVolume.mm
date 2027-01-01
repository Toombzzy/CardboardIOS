// The phone's volume, for PhoneVolume.cs. iOS lets an app read it, but has no call to set it: only the slider in its own
// MPVolumeView does. So there's one of those in the app's view, too faint to see, and its slider is moved. While it's in the
// view iOS doesn't show its own volume display either. Unity calls these on the main thread.

#import <AVFoundation/AVFoundation.h>
#import <MediaPlayer/MediaPlayer.h>
#import <UIKit/UIKit.h>

extern "C" UIViewController* UnityGetGLViewController();

static MPVolumeView* s_View = nil;
static float s_Wanted = -1;

static UISlider* FindSlider(UIView* view)
{
    for (UIView* child in view.subviews)
    {
        if ([child isKindOfClass:[UISlider class]])
            return (UISlider*)child;
        UISlider* inside = FindSlider(child);
        if (inside != nil)
            return inside;
    }
    return nil;
}

static void Move()
{
    UISlider* slider = FindSlider(s_View);
    if (slider == nil || s_Wanted < 0)
        return;
    [slider setValue:s_Wanted animated:NO];
    [slider sendActionsForControlEvents:UIControlEventValueChanged];
    [slider sendActionsForControlEvents:UIControlEventTouchUpInside];
}

// Unity's own kind of sound goes silent with the phone's silent switch. This kind doesn't, and mixes with the web players' instead of stopping them.
// Not on the main thread: iOS only returns once the sound is switched over, which takes longer with Bluetooth headphones.
extern "C" void CardboardXR_PlayAloud()
{
    static dispatch_queue_t queue = dispatch_queue_create("CardboardXR sound", DISPATCH_QUEUE_SERIAL);
    dispatch_async(queue, ^{
        AVAudioSession* session = AVAudioSession.sharedInstance;
        // A voice search has the microphone, and puts things back itself.
        if ([session.category isEqualToString:AVAudioSessionCategoryPlayAndRecord])
            return;
        NSError* error = nil;
        if (![session setCategory:AVAudioSessionCategoryPlayback mode:AVAudioSessionModeDefault options:AVAudioSessionCategoryOptionMixWithOthers error:&error] ||
            ![session setActive:YES error:&error])
            NSLog(@"[Sound] The phone won't play aloud: %@", error);
    });
}

extern "C" float CardboardXR_Volume()
{
    return AVAudioSession.sharedInstance.outputVolume;
}

extern "C" void CardboardXR_SetVolume(float level)
{
    s_Wanted = fminf(fmaxf(level, 0), 1);
    UIView* unity = UnityGetGLViewController().view;
    if (unity == nil)
        return;
    if (s_View == nil)
    {
        s_View = [[MPVolumeView alloc] initWithFrame:CGRectMake(0, 0, 120, 30)];
        s_View.alpha = 0.001;
        s_View.userInteractionEnabled = NO;
        s_View.accessibilityElementsHidden = YES;
    }
    if (s_View.superview != unity)
    {
        [unity insertSubview:s_View atIndex:0];
        [s_View layoutIfNeeded];
        // A slider that has only just been made follows the phone's volume first, over what it's given.
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(0.1 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{ Move(); });
    }
    Move();
}
