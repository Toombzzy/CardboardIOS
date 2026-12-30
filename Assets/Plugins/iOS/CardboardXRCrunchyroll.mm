// Crunchyroll's own site for the Crunchyroll window (CrunchyrollDemo.cs), in a web view that lies over Unity's view, shaped to the
// window as each eye sees it. Its videos are protected, so they're never copied: the phone shows the web view itself, once per eye.
// For signing in it takes the whole screen instead, to use by touch; what's typed there goes to Crunchyroll and nowhere else.
// Everything runs on the main thread, as Unity's scripts do.

#import <UIKit/UIKit.h>
#import <WebKit/WebKit.h>

extern "C" UIViewController* UnityGetGLViewController();

// The page's view, in points, as in CrunchyrollNative.cs.
static const CGFloat k_PageWidth = 1120;
static const CGFloat k_PageHeight = 630;
static const CGFloat k_DotSize = 14;
// Unity's picture reaches the screen about this many frames after it's asked for, where a view moves at once: the page waits as
// long, to stay on its window as the head turns.
static const int k_FramesLate = 1;

struct CardboardXRSheet
{
    int eyes;
    CATransform3D first;
    CATransform3D toSecond;
    int corners;
    CGPoint shape[8];
    CGPoint dot;
};

static NSString* s_CrunchyrollNote = nil;
static NSString* s_CrunchyrollProblem = nil;
static BOOL s_CrunchyrollTyping = NO;
static float s_CrunchyrollStatus[3] = { 0, 0, 0 };

// Shows what's in it twice: as it is, and moved by instanceTransform.
@interface CardboardXRTwiceView : UIView
@end

@implementation CardboardXRTwiceView
+ (Class)layerClass { return [CAReplicatorLayer class]; }
@end

@interface CardboardXRCrunchyroll : UIViewController <WKScriptMessageHandler, WKUIDelegate, WKNavigationDelegate>
@property(nonatomic, readonly) BOOL byTouch;
@end

@interface CardboardXRCrunchyrollRelay : NSObject <WKScriptMessageHandler>
@property(nonatomic, weak) id<WKScriptMessageHandler> target;
@end

@implementation CardboardXRCrunchyrollRelay
- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    [self.target userContentController:controller didReceiveScriptMessage:message];
}
@end

static CardboardXRCrunchyroll* s_Crunchyroll = nil;

@implementation CardboardXRCrunchyroll
{
    WKWebView* _web;
    CardboardXRTwiceView* _stage;
    // The page and the dot on it, as large as the page, moved as one.
    UIView* _sheet;
    UIView* _dot;
    CAShapeLayer* _mask;
    UIView* _bar;
    CardboardXRSheet _waiting[k_FramesLate + 1];
    int _waitingCount;
}

- (void)prepare:(NSString*)script
{
    WKWebViewConfiguration* configuration = [[WKWebViewConfiguration alloc] init];
    configuration.allowsInlineMediaPlayback = YES;
    // Pressing play by a pinch is a script's press, which would otherwise not count as the user's.
    configuration.mediaTypesRequiringUserActionForPlayback = WKAudiovisualMediaTypeNone;
    // The site made for a computer plays in the page; the one for phones sends people to the app.
    configuration.defaultWebpagePreferences.preferredContentMode = WKContentModeDesktop;
    CardboardXRCrunchyrollRelay* relay = [[CardboardXRCrunchyrollRelay alloc] init];
    relay.target = self;
    [configuration.userContentController addScriptMessageHandler:relay name:@"cr"];
    [configuration.userContentController addUserScript:[[WKUserScript alloc]
        initWithSource:script injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:NO]];

    _web = [[WKWebView alloc] initWithFrame:CGRectMake(0, 0, k_PageWidth, k_PageHeight) configuration:configuration];
    // As Safari on a Mac, whatever the page's size: by its own name it's an iPhone, and gets the page that only opens the app.
    _web.customUserAgent = @"Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15";
    _web.UIDelegate = self;
    _web.navigationDelegate = self;
    _web.scrollView.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;
    _web.backgroundColor = UIColor.blackColor;

    UIView* unity = UnityGetGLViewController().view;
    _stage = [[CardboardXRTwiceView alloc] initWithFrame:unity.bounds];
    _stage.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    // Touches are Unity's.
    _stage.userInteractionEnabled = NO;
    _stage.clipsToBounds = YES;
    // Not hidden, which would stop the video.
    _stage.alpha = 0;
    _sheet = [[UIView alloc] initWithFrame:CGRectMake(0, 0, k_PageWidth, k_PageHeight)];
    _sheet.layer.anchorPoint = CGPointZero;
    _dot = [[UIView alloc] initWithFrame:CGRectMake(0, 0, k_DotSize, k_DotSize)];
    _dot.backgroundColor = UIColor.whiteColor;
    _dot.layer.cornerRadius = k_DotSize / 2;
    _dot.layer.borderWidth = 2;
    _dot.layer.borderColor = [UIColor colorWithWhite:0 alpha:0.5].CGColor;
    _mask = [CAShapeLayer layer];
    [_stage addSubview:_sheet];
    [self putBack];
    [unity addSubview:_stage];
}

- (void)putBack
{
    [_web removeFromSuperview];
    _web.transform = CGAffineTransformIdentity;
    _web.frame = CGRectMake(0, 0, k_PageWidth, k_PageHeight);
    [_sheet addSubview:_web];
    [_sheet addSubview:_dot];
}

- (void)shutdown
{
    [self endTouch];
    [_web.configuration.userContentController removeScriptMessageHandlerForName:@"cr"];
    _web.navigationDelegate = nil;
    _web.UIDelegate = nil;
    [_web stopLoading];
    // Its sound goes on for a while otherwise.
    [_web loadHTMLString:@"" baseURL:nil];
    [_web removeFromSuperview];
    [_stage removeFromSuperview];
    _web = nil;
    _stage = nil;
}

// While the app rests.
- (void)sleep:(BOOL)on
{
    [_web setAllMediaPlaybackSuspended:on completionHandler:nil];
}

// ---------- on the window ----------

// From shares of the page to shares of the screen, as one of the page's points to one from the screen's middle.
static CATransform3D TransformFrom(const float* m, CGSize screen)
{
    CATransform3D t = CATransform3DIdentity;
    // Moved so the screen's middle is at 0: that takes half the last row off the first two.
    const CGFloat across[3] = { (m[0] - 0.5 * m[6]) * screen.width, (m[1] - 0.5 * m[7]) * screen.width, (m[2] - 0.5 * m[8]) * screen.width };
    const CGFloat down[3] = { (m[3] - 0.5 * m[6]) * screen.height, (m[4] - 0.5 * m[7]) * screen.height, (m[5] - 0.5 * m[8]) * screen.height };
    t.m11 = across[0] / k_PageWidth;
    t.m21 = across[1] / k_PageHeight;
    t.m41 = across[2];
    t.m12 = down[0] / k_PageWidth;
    t.m22 = down[1] / k_PageHeight;
    t.m42 = down[2];
    t.m14 = m[6] / k_PageWidth;
    t.m24 = m[7] / k_PageHeight;
    t.m44 = m[8];
    return t;
}

- (void)place:(const float*)maps eyes:(int)eyes shape:(const float*)shape corners:(int)corners dot:(CGPoint)dot
{
    if (_byTouch)
        return;
    CardboardXRSheet sheet = {};
    // Nothing of it is in view.
    sheet.eyes = eyes == 2 && corners < 3 ? 0 : eyes;
    if (sheet.eyes > 0)
        sheet.first = TransformFrom(maps, _stage.bounds.size);
    if (sheet.eyes == 2)
        sheet.toSecond = CATransform3DConcat(CATransform3DInvert(sheet.first), TransformFrom(maps + 9, _stage.bounds.size));
    sheet.corners = MIN(corners, 8);
    for (int i = 0; i < sheet.corners; i++)
        sheet.shape[i] = CGPointMake(shape[i * 2] * k_PageWidth, shape[i * 2 + 1] * k_PageHeight);
    sheet.dot = dot;
    if (sheet.eyes == 0)
    {
        _waitingCount = 0;
        [self show:sheet];
        return;
    }
    _waiting[_waitingCount++] = sheet;
    if (_waitingCount <= k_FramesLate)
        return;
    [self show:_waiting[0]];
    for (int i = 1; i < _waitingCount; i++)
        _waiting[i - 1] = _waiting[i];
    _waitingCount--;
}

- (void)show:(const CardboardXRSheet&)sheet
{
    [CATransaction begin];
    [CATransaction setDisableActions:YES];
    _stage.alpha = sheet.eyes > 0 ? 1 : 0;
    if (sheet.eyes > 0)
    {
        CAReplicatorLayer* twice = (CAReplicatorLayer*)_stage.layer;
        // Both maps are from the middle of the screen, which is what instanceTransform turns about.
        _sheet.layer.position = CGPointMake(CGRectGetMidX(_stage.bounds), CGRectGetMidY(_stage.bounds));
        _sheet.layer.transform = sheet.first;
        twice.instanceCount = sheet.eyes;
        twice.instanceTransform = sheet.eyes == 2 ? sheet.toSecond : CATransform3DIdentity;
        // A mask costs an extra pass: only when part of the page doesn't show.
        BOOL whole = sheet.eyes == 1;
        if (!whole && sheet.corners == 4)
        {
            CGFloat area = 0;
            for (int i = 0; i < 4; i++)
            {
                CGPoint a = sheet.shape[i], b = sheet.shape[(i + 1) % 4];
                area += (a.x * b.y - b.x * a.y) / 2;
            }
            whole = area > 0.999 * k_PageWidth * k_PageHeight;
        }
        if (whole)
        {
            _sheet.layer.mask = nil;
        }
        else
        {
            UIBezierPath* path = [UIBezierPath bezierPath];
            [path moveToPoint:sheet.shape[0]];
            for (int i = 1; i < sheet.corners; i++)
                [path addLineToPoint:sheet.shape[i]];
            [path closePath];
            _mask.frame = _sheet.bounds;
            _mask.path = path.CGPath;
            _sheet.layer.mask = _mask;
        }
        _dot.hidden = sheet.dot.x < 0;
        _dot.center = CGPointMake(sheet.dot.x * k_PageWidth, sheet.dot.y * k_PageHeight);
    }
    [CATransaction commit];
}

// ---------- the site ----------

- (void)open:(NSString*)address
{
    NSURL* url = [NSURL URLWithString:address];
    if (url != nil)
        [_web loadRequest:[NSURLRequest requestWithURL:url]];
}

- (void)back
{
    if (_web.canGoBack)
        [_web goBack];
}

- (void)act:(NSString*)what a:(float)a b:(float)b
{
    [_web evaluateJavaScript:[NSString stringWithFormat:@"window.crDo && crDo('%@', %.4f, %.4f); 0", what, a, b] completionHandler:nil];
}

- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    if (![message.body isKindOfClass:[NSDictionary class]])
        return;
    NSArray* status = message.body[@"status"];
    if ([status isKindOfClass:[NSArray class]] && status.count == 3)
        for (int i = 0; i < 3; i++)
            s_CrunchyrollStatus[i] = [status[i] isKindOfClass:[NSNumber class]] ? [status[i] floatValue] : 0;
    NSString* note = message.body[@"note"];
    if ([note isKindOfClass:[NSString class]])
        s_CrunchyrollNote = note;
    if (message.body[@"typing"] != nil)
        s_CrunchyrollTyping = YES;
}

- (WKWebView*)webView:(WKWebView*)webView createWebViewWithConfiguration:(WKWebViewConfiguration*)configuration
    forNavigationAction:(WKNavigationAction*)navigationAction windowFeatures:(WKWindowFeatures*)windowFeatures
{
    [_web loadRequest:navigationAction.request];
    return nil;
}

// Allowed, but in this page: WebKit's own value for not handing a link to an installed app that claims it, as Crunchyroll's does.
static const WKNavigationActionPolicy k_AllowInPage = (WKNavigationActionPolicy)(WKNavigationActionPolicyAllow + 2);

// Pages only: not the App Store or another app.
- (void)webView:(WKWebView*)webView decidePolicyForNavigationAction:(WKNavigationAction*)action
    decisionHandler:(void (^)(WKNavigationActionPolicy))decisionHandler
{
    NSString* scheme = action.request.URL.scheme.lowercaseString;
    BOOL page = scheme == nil || [@[ @"https", @"http", @"about", @"blob", @"data" ] containsObject:scheme];
    decisionHandler(page ? k_AllowInPage : WKNavigationActionPolicyCancel);
}

- (void)webView:(WKWebView*)webView didCommitNavigation:(WKNavigation*)navigation
{
    memset(s_CrunchyrollStatus, 0, sizeof(s_CrunchyrollStatus));
}

- (void)webView:(WKWebView*)webView didFailProvisionalNavigation:(WKNavigation*)navigation withError:(NSError*)error
{
    if (error.code != NSURLErrorCancelled && [error.domain isEqualToString:NSURLErrorDomain])
        s_CrunchyrollProblem = @"Crunchyroll didn't open. Check your connection, then press Back or Search.";
}

- (void)webViewWebContentProcessDidTerminate:(WKWebView*)webView
{
    s_CrunchyrollProblem = @"The phone ran short of memory and closed the page. It's opening again.";
    [_web reload];
}

// ---------- by touch ----------

- (void)startTouch
{
    if (_byTouch)
        return;
    _byTouch = YES;
    _waitingCount = 0;
    _stage.alpha = 0;
    UIViewController* unity = UnityGetGLViewController();
    [unity addChildViewController:self];
    self.view.frame = unity.view.bounds;
    self.view.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    self.view.backgroundColor = UIColor.blackColor;
    [unity.view addSubview:self.view];
    [self didMoveToParentViewController:unity];

    UIButton* done = [self buttonWithTitle:@"Done" action:@selector(endTouch)];
    UIButton* back = [self buttonWithTitle:@"Back" action:@selector(back)];
    UIView* space = [[UIView alloc] init];
    [space setContentHuggingPriority:1 forAxis:UILayoutConstraintAxisHorizontal];
    UIStackView* bar = [[UIStackView alloc] initWithArrangedSubviews:@[ done, back, space ]];
    bar.spacing = 20;
    bar.translatesAutoresizingMaskIntoConstraints = NO;
    _bar = bar;
    [_web removeFromSuperview];
    [self.view addSubview:_web];
    [self.view addSubview:bar];
    UILayoutGuide* safe = self.view.safeAreaLayoutGuide;
    [NSLayoutConstraint activateConstraints:@[
        [bar.topAnchor constraintEqualToAnchor:safe.topAnchor],
        [bar.leadingAnchor constraintEqualToAnchor:safe.leadingAnchor constant:12],
        [bar.trailingAnchor constraintEqualToAnchor:safe.trailingAnchor constant:-12],
        [bar.heightAnchor constraintEqualToConstant:44],
    ]];
    [self.view setNeedsLayout];
}

// By touch it's as wide as on the window at least, made smaller to fit the screen: narrower, the site lays itself out for a phone.
- (void)viewDidLayoutSubviews
{
    [super viewDidLayoutSubviews];
    if (!_byTouch)
        return;
    CGRect room = UIEdgeInsetsInsetRect(self.view.bounds, self.view.safeAreaInsets);
    room.origin.y += 44;
    room.size.height = CGRectGetMaxY(self.view.bounds) - room.origin.y;
    if (room.size.width < 1 || room.size.height < 1)
        return;
    const CGFloat scale = MIN(1, room.size.width / k_PageWidth);
    _web.transform = CGAffineTransformIdentity;
    _web.bounds = CGRectMake(0, 0, room.size.width / scale, room.size.height / scale);
    _web.center = CGPointMake(CGRectGetMidX(room), CGRectGetMidY(room));
    _web.transform = CGAffineTransformMakeScale(scale, scale);
}

- (UIButton*)buttonWithTitle:(NSString*)title action:(SEL)action
{
    UIButton* button = [UIButton buttonWithType:UIButtonTypeSystem];
    [button setTitle:title forState:UIControlStateNormal];
    button.titleLabel.font = [UIFont systemFontOfSize:18 weight:UIFontWeightSemibold];
    [button addTarget:self action:action forControlEvents:UIControlEventTouchUpInside];
    return button;
}

- (void)endTouch
{
    if (!_byTouch)
        return;
    _byTouch = NO;
    [self.view endEditing:YES];
    [_bar removeFromSuperview];
    _bar = nil;
    [self putBack];
    [self willMoveToParentViewController:nil];
    [self.view removeFromSuperview];
    [self removeFromParentViewController];
}

// Touches the page leaves alone would otherwise go on to Unity.
- (void)touchesBegan:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesMoved:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesEnded:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesCancelled:(NSSet*)touches withEvent:(UIEvent*)event {}

@end

// ---------- for CrunchyrollNative.cs ----------

static NSString* CrunchyrollText(const char* text)
{
    NSString* string = text == nullptr ? nil : [NSString stringWithUTF8String:text];
    return string == nil ? @"" : string;
}

// Unity frees what it's given with free().
static char* CrunchyrollTake(NSString* __strong* text)
{
    char* taken = strdup(*text == nil ? "" : (*text).UTF8String);
    *text = nil;
    return taken;
}

extern "C" void CardboardXR_CrunchyrollPrepare(const char* script)
{
    if (s_Crunchyroll != nil)
        return;
    s_CrunchyrollNote = s_CrunchyrollProblem = nil;
    s_CrunchyrollTyping = NO;
    memset(s_CrunchyrollStatus, 0, sizeof(s_CrunchyrollStatus));
    s_Crunchyroll = [[CardboardXRCrunchyroll alloc] init];
    [s_Crunchyroll prepare:CrunchyrollText(script)];
}

extern "C" void CardboardXR_CrunchyrollShutdown()
{
    [s_Crunchyroll shutdown];
    s_Crunchyroll = nil;
}

extern "C" void CardboardXR_CrunchyrollSleep(int on) { [s_Crunchyroll sleep:on != 0]; }

extern "C" void CardboardXR_CrunchyrollPlace(const float* maps, int eyes, const float* shape, int corners, float dotX, float dotY)
{
    [s_Crunchyroll place:maps eyes:eyes shape:shape corners:corners dot:CGPointMake(dotX, dotY)];
}

extern "C" void CardboardXR_CrunchyrollDo(const char* what, float a, float b) { [s_Crunchyroll act:CrunchyrollText(what) a:a b:b]; }
extern "C" void CardboardXR_CrunchyrollOpen(const char* address) { [s_Crunchyroll open:CrunchyrollText(address)]; }
extern "C" void CardboardXR_CrunchyrollBack() { [s_Crunchyroll back]; }
extern "C" void CardboardXR_CrunchyrollTouch() { [s_Crunchyroll startTouch]; }
extern "C" int CardboardXR_CrunchyrollByTouch() { return s_Crunchyroll.byTouch ? 1 : 0; }
extern "C" void CardboardXR_CrunchyrollStatus(float* into) { memcpy(into, s_CrunchyrollStatus, sizeof(s_CrunchyrollStatus)); }

extern "C" int CardboardXR_CrunchyrollTakeTyping()
{
    BOOL typing = s_CrunchyrollTyping;
    s_CrunchyrollTyping = NO;
    return typing ? 1 : 0;
}

extern "C" char* CardboardXR_CrunchyrollTakeNote() { return CrunchyrollTake(&s_CrunchyrollNote); }
extern "C" char* CardboardXR_CrunchyrollTakeProblem() { return CrunchyrollTake(&s_CrunchyrollProblem); }
