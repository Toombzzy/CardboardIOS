// YouTube over the Unity view, for the YouTube demo (YouTubeDemo.cs): YouTube's own mobile site to
// find a video in, and then a page (player.html) that shows YouTube's player once per eye as a screen
// that stays in place as the head turns. Both are web views, because YouTube only plays in its own
// player, and a web view's video can't be drawn into a Unity texture. Unity keeps running underneath,
// without drawing: its hand tracking sends the hand's joints and pinches to the page, which draws them.

#import <CoreMotion/CoreMotion.h>
#import <UIKit/UIKit.h>
#import <WebKit/WebKit.h>

extern "C" UIViewController* UnityGetGLViewController();

@interface CardboardXRYouTubeController : UIViewController <WKScriptMessageHandler, WKUIDelegate>
@property(nonatomic, copy) NSString* page;
@property(nonatomic, copy) NSString* lenses;
- (void)browse;
- (void)close;
- (void)watchVideo:(NSString*)video;
- (void)sendHand:(const float*)joints pinching:(BOOL)pinching;
- (void)sendPinch;
- (BOOL)isWatching;
@end

static CardboardXRYouTubeController* s_Controller = nil;
// What Unity hasn't been told yet: why a video wouldn't play, or what's playing (its id, then its title).
static NSString* s_Problem = nil;
static NSString* s_Playing = nil;

// A script message handler is kept by the web view that is kept by the controller; this breaks the ring.
@interface CardboardXRMessageRelay : NSObject <WKScriptMessageHandler>
@property(nonatomic, weak) id<WKScriptMessageHandler> target;
@end

@implementation CardboardXRMessageRelay
- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    [self.target userContentController:controller didReceiveScriptMessage:message];
}
@end

@implementation CardboardXRYouTubeController
{
    WKWebView* _browser;
    WKWebView* _player;
    UIButton* _watch;
    UIButton* _back;
    CMMotionManager* _motion;
    BOOL _sendingHead;
    BOOL _sendingHand;
}

- (void)viewDidLoad
{
    [super viewDidLoad];
    self.view.backgroundColor = UIColor.blackColor;
}

- (void)browse
{
    UIButton* leave = [self buttonWithTitle:@"Close" action:@selector(close)];
    _back = [self buttonWithTitle:@"Back" action:@selector(goBack)];
    _watch = [self buttonWithTitle:@"Watch in VR" action:@selector(watch)];
    UIView* space = [[UIView alloc] init];
    [space setContentHuggingPriority:1 forAxis:UILayoutConstraintAxisHorizontal];
    UIStackView* bar = [[UIStackView alloc] initWithArrangedSubviews:@[ leave, _back, space, _watch ]];
    bar.axis = UILayoutConstraintAxisHorizontal;
    bar.spacing = 20;
    bar.translatesAutoresizingMaskIntoConstraints = NO;

    WKWebViewConfiguration* configuration = [[WKWebViewConfiguration alloc] init];
    configuration.allowsInlineMediaPlayback = YES;
    _browser = [[WKWebView alloc] initWithFrame:CGRectZero configuration:configuration];
    _browser.UIDelegate = self;
    _browser.allowsBackForwardNavigationGestures = YES;
    _browser.translatesAutoresizingMaskIntoConstraints = NO;

    [self.view addSubview:_browser];
    [self.view addSubview:bar];
    UILayoutGuide* safe = self.view.safeAreaLayoutGuide;
    [NSLayoutConstraint activateConstraints:@[
        [bar.topAnchor constraintEqualToAnchor:safe.topAnchor],
        [bar.leadingAnchor constraintEqualToAnchor:safe.leadingAnchor constant:12],
        [bar.trailingAnchor constraintEqualToAnchor:safe.trailingAnchor constant:-12],
        [bar.heightAnchor constraintEqualToConstant:48],
        [_browser.topAnchor constraintEqualToAnchor:bar.bottomAnchor],
        [_browser.leadingAnchor constraintEqualToAnchor:safe.leadingAnchor],
        [_browser.trailingAnchor constraintEqualToAnchor:safe.trailingAnchor],
        [_browser.bottomAnchor constraintEqualToAnchor:self.view.bottomAnchor],
    ]];

    // YouTube's site changes page without loading one, which only the address shows.
    [_browser addObserver:self forKeyPath:@"URL" options:NSKeyValueObservingOptionInitial context:nil];
    [_browser loadRequest:[NSURLRequest requestWithURL:[NSURL URLWithString:@"https://m.youtube.com/"]]];
}

- (UIButton*)buttonWithTitle:(NSString*)title action:(SEL)action
{
    UIButton* button = [UIButton buttonWithType:UIButtonTypeSystem];
    [button setTitle:title forState:UIControlStateNormal];
    button.titleLabel.font = [UIFont systemFontOfSize:18 weight:UIFontWeightSemibold];
    [button addTarget:self action:action forControlEvents:UIControlEventTouchUpInside];
    return button;
}

- (void)observeValueForKeyPath:(NSString*)keyPath ofObject:(id)object change:(NSDictionary*)change context:(void*)context
{
    _watch.enabled = [self videoId] != nil;
    _back.enabled = _browser.canGoBack;
}

// Touches the web views leave alone would otherwise go on to Unity, which would take them as clicks.
- (void)touchesBegan:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesMoved:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesEnded:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesCancelled:(NSSet*)touches withEvent:(UIEvent*)event {}

- (void)goBack
{
    [_browser goBack];
}

// The id of the video whose page the browser is on, or nil.
- (NSString*)videoId
{
    NSString* address = _browser.URL.absoluteString;
    if (address == nil)
        return nil;
    NSRegularExpression* pattern = [NSRegularExpression
        regularExpressionWithPattern:@"youtube\\.com/(?:watch\\?(?:[^#]*&)?v=|shorts/|live/)([A-Za-z0-9_-]{11})(?![A-Za-z0-9_-])"
                             options:0 error:nil];
    NSTextCheckingResult* match = [pattern firstMatchInString:address options:0 range:NSMakeRange(0, address.length)];
    return match == nil ? nil : [address substringWithRange:[match rangeAtIndex:1]];
}

// Links that ask for a new window open in this one.
- (WKWebView*)webView:(WKWebView*)webView createWebViewWithConfiguration:(WKWebViewConfiguration*)configuration
    forNavigationAction:(WKNavigationAction*)navigationAction windowFeatures:(WKWindowFeatures*)windowFeatures
{
    if (webView == _browser)
        [_browser loadRequest:navigationAction.request];
    return nil;
}

- (void)watch
{
    [self watchVideo:[self videoId]];
}

- (BOOL)isWatching
{
    return _player != nil;
}

- (void)watchVideo:(NSString*)video
{
    if (video == nil || _player != nil)
        return;
    [_browser evaluateJavaScript:@"document.querySelectorAll('video').forEach(v => v.pause())" completionHandler:nil];

    WKWebViewConfiguration* configuration = [[WKWebViewConfiguration alloc] init];
    configuration.allowsInlineMediaPlayback = YES;
    // Both copies start by themselves, the left one with sound.
    configuration.mediaTypesRequiringUserActionForPlayback = WKAudiovisualMediaTypeNone;
    CardboardXRMessageRelay* relay = [[CardboardXRMessageRelay alloc] init];
    relay.target = self;
    [configuration.userContentController addScriptMessageHandler:relay name:@"vr"];
    // The id holds only letters, digits, - and _, and the lenses only numbers.
    NSString* setup = [NSString stringWithFormat:@"window.ytvrNative = { video: '%@', %@ };", video, self.lenses];
    [configuration.userContentController addUserScript:[[WKUserScript alloc]
        initWithSource:setup injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:YES]];

    _player = [[WKWebView alloc] initWithFrame:self.view.bounds configuration:configuration];
    _player.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    _player.opaque = NO;
    _player.backgroundColor = UIColor.blackColor;
    _player.scrollView.scrollEnabled = NO;
    _player.scrollView.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;
    [self.view addSubview:_player];
    // YouTube's player wants to know which app it's in, as https://<app id> (error 153 otherwise).
    NSString* app = [NSBundle.mainBundle.bundleIdentifier lowercaseString];
    [_player loadHTMLString:self.page baseURL:[NSURL URLWithString:[@"https://" stringByAppendingString:app]]];
    [self startHead];
}

- (void)startHead
{
    _motion = [[CMMotionManager alloc] init];
    _motion.deviceMotionUpdateInterval = 1.0 / 60.0;
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_motion startDeviceMotionUpdatesUsingReferenceFrame:CMAttitudeReferenceFrameXArbitraryZVertical
                                                 toQueue:NSOperationQueue.mainQueue
                                             withHandler:^(CMDeviceMotion* motion, NSError* error) {
        if (motion != nil)
            [weakSelf sendHead:motion];
    }];
}

- (void)sendHead:(CMDeviceMotion*)motion
{
    // One at a time: a late rotation is worse than a skipped one.
    if (_player == nil || _sendingHead)
        return;
    _sendingHead = YES;
    // Core Motion's matrix turns the room into the phone's axes; the page wants the other way.
    CMRotationMatrix r = motion.attitude.rotationMatrix;
    int angle = self.view.window.windowScene.interfaceOrientation == UIInterfaceOrientationLandscapeLeft ? -90 : 90;
    NSString* script = [NSString stringWithFormat:
        @"window.nativeHead && nativeHead([%.5f,%.5f,%.5f,%.5f,%.5f,%.5f,%.5f,%.5f,%.5f],%d); 0",
        r.m11, r.m21, r.m31, r.m12, r.m22, r.m32, r.m13, r.m23, r.m33, angle];
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_player evaluateJavaScript:script completionHandler:^(id result, NSError* error) {
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil)
            me->_sendingHead = NO;
    }];
}

// The hand's 21 joints from the head, in meters (right, up, ahead), or null for no hand.
- (void)sendHand:(const float*)joints pinching:(BOOL)pinching
{
    if (_player == nil || (_sendingHand && joints != nullptr))
        return;
    NSMutableString* script = [NSMutableString stringWithString:@"window.nativeHand && nativeHand("];
    if (joints == nullptr)
    {
        [script appendString:@"null"];
    }
    else
    {
        for (int i = 0; i < 63; i++)
            [script appendFormat:@"%s%.4f", i == 0 ? "[" : ",", joints[i]];
        [script appendString:@"]"];
    }
    [script appendFormat:@",%d); 0", pinching ? 1 : 0];
    _sendingHand = YES;
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_player evaluateJavaScript:script completionHandler:^(id result, NSError* error) {
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil)
            me->_sendingHand = NO;
    }];
}

- (void)sendPinch
{
    [_player evaluateJavaScript:@"window.nativePinch && nativePinch(); 0" completionHandler:nil];
}

// The page says what's playing, or that it's done: the user's Exit, or a video that won't play. Both of
// those close everything, back to the demo's own panel, since the phone is in the viewer.
- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    if (_player == nil || ![message.body isKindOfClass:[NSDictionary class]])
        return;
    NSString* playing = message.body[@"playing"];
    NSString* title = message.body[@"title"];
    if ([playing isKindOfClass:[NSString class]])
    {
        s_Playing = [NSString stringWithFormat:@"%@%@", playing, [title isKindOfClass:[NSString class]] ? title : @""];
        return;
    }
    NSString* problem = message.body[@"error"];
    if ([problem isKindOfClass:[NSString class]])
        s_Problem = problem;
    // Not from inside the web view's own message.
    dispatch_async(dispatch_get_main_queue(), ^{
        [self close];
    });
}

- (void)stopPlayer
{
    [_motion stopDeviceMotionUpdates];
    _motion = nil;
    [_player.configuration.userContentController removeScriptMessageHandlerForName:@"vr"];
    [_player stopLoading];
    [_player loadHTMLString:@"" baseURL:nil];
    [_player removeFromSuperview];
    _player = nil;
    _sendingHead = NO;
    _sendingHand = NO;
}

- (void)close
{
    if (s_Controller != self)
        return;
    [self stopPlayer];
    if (_browser != nil)
        [_browser removeObserver:self forKeyPath:@"URL"];
    [_browser stopLoading];
    [_browser loadHTMLString:@"" baseURL:nil];
    _browser = nil;
    [self willMoveToParentViewController:nil];
    [self.view removeFromSuperview];
    [self removeFromParentViewController];
    s_Controller = nil;
}

@end

static NSString* TextFrom(const char* text)
{
    return text == nullptr ? @"" : [NSString stringWithUTF8String:text];
}

// Unity frees what it's given with free().
static char* TextFor(NSString* text)
{
    return strdup(text == nil ? "" : text.UTF8String);
}

// Opens over Unity: the video with this id in VR, or YouTube's site for an empty id. page is player.html;
// the lenses' spacing and distance from the screen, and the screen's long side, are in millimeters.
extern "C" void CardboardXR_YouTubeOpen(const char* video, const char* page, float lensSpacing, float lensDistance, float screenLong)
{
    if (s_Controller != nil)
        return;
    s_Problem = nil;
    s_Playing = nil;
    UIViewController* unity = UnityGetGLViewController();
    CardboardXRYouTubeController* controller = [[CardboardXRYouTubeController alloc] init];
    controller.page = TextFrom(page);
    controller.lenses = [NSString stringWithFormat:@"ild: %.2f, lens: %.2f, long: %.2f", lensSpacing, lensDistance, screenLong];
    s_Controller = controller;
    [unity addChildViewController:controller];
    controller.view.frame = unity.view.bounds;
    controller.view.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    [unity.view addSubview:controller.view];
    [controller didMoveToParentViewController:unity];
    NSString* wanted = TextFrom(video);
    if (wanted.length > 0)
        [controller watchVideo:wanted];
    else
        [controller browse];
}

// 0 closed, 1 on YouTube's site, 2 watching in VR.
extern "C" int CardboardXR_YouTubeState()
{
    return s_Controller == nil ? 0 : [s_Controller isWatching] ? 2 : 1;
}

extern "C" void CardboardXR_YouTubeHand(const float* joints, int pinching)
{
    [s_Controller sendHand:joints pinching:pinching != 0];
}

extern "C" void CardboardXR_YouTubePinch()
{
    [s_Controller sendPinch];
}

// Why the last video wouldn't play, once, or empty.
extern "C" char* CardboardXR_YouTubeTakeProblem()
{
    char* text = TextFor(s_Problem);
    s_Problem = nil;
    return text;
}

// The video that started since the last call, its 11-character id and then its title, or empty.
extern "C" char* CardboardXR_YouTubeTakePlaying()
{
    char* text = TextFor(s_Playing);
    s_Playing = nil;
    return text;
}

extern "C" void CardboardXR_YouTubeClose()
{
    [s_Controller close];
}
