// The sites that show in a window as they are: Crunchyroll, Netflix, Disney+, Spotify and Safari (SiteDemo.cs), each in a page of its own. While the user browses, the web view sits unseen under
// Unity's view, and Unity shows pictures of it on the window, as it does YouTube's site. An episode is protected, so it's never
// copied: the web view itself then lies over Unity's view, shown once per eye and bent as the lens needs to look flat on the window.
// For signing in it takes the whole screen instead, to use by touch; what's typed there goes to the site and nowhere else.
// Everything runs on the main thread, as Unity's scripts do.

#import <UIKit/UIKit.h>
#import <WebKit/WebKit.h>

extern "C" UIViewController* UnityGetGLViewController();

// The page's view, in points, as in SitePage.cs.
static const CGFloat k_PageWidth = 1136;
static const CGFloat k_PageHeight = 600;
// Its picture while the user browses, in pixels, as in SitePage.cs, and the time between pictures, in seconds: for a
// while after something happens there, and otherwise.
static const int k_PictureWidth = 1424;
static const int k_PictureHeight = 752;
static const NSTimeInterval k_BusyInterval = 0.1;
static const NSTimeInterval k_IdleInterval = 1.5;
static const NSTimeInterval k_BusySeconds = 2;
// The grid that bends it, as in SheetMesh.cs: points across and down for each eye, and numbers for each point.
static const int k_MeshAcross = 15;
static const int k_MeshDown = 9;
static const int k_MeshNumbers = 4;
static const int k_MeshPoints = 2 * k_MeshDown * k_MeshAcross;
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
    // Bent by the grid, rather than by its corners.
    BOOL bent;
    float points[k_MeshPoints * k_MeshNumbers];
    int rows[2 * k_MeshDown];
};

// Core Animation's own way to bend a layer and all that's in it, live. It isn't in Apple's documents, so it's looked for by name and the
// page is pinned by its corners if it isn't there.
struct CardboardXRMeshPoint { CGFloat x, y, z; };
struct CardboardXRMeshVertex { CGPoint from; CardboardXRMeshPoint to; };
struct CardboardXRMeshFace { unsigned int corners[4]; float w[4]; };

@interface NSObject (CardboardXRMesh)
+ (id)meshTransformWithVertexCount:(NSUInteger)vertexCount vertices:(const CardboardXRMeshVertex*)vertices faceCount:(NSUInteger)faceCount
    faces:(const CardboardXRMeshFace*)faces depthNormalization:(NSString*)depthNormalization;
- (void)setSubdivisionSteps:(int)steps;
- (void)setMeshTransform:(id)transform;
@end

static Class MeshClass()
{
    static Class found = nil;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        Class mesh = NSClassFromString(@"CAMutableMeshTransform");
        if ([mesh respondsToSelector:@selector(meshTransformWithVertexCount:vertices:faceCount:faces:depthNormalization:)] &&
            [mesh instancesRespondToSelector:@selector(setSubdivisionSteps:)] && [CALayer instancesRespondToSelector:@selector(setMeshTransform:)])
            found = mesh;
    });
    return found;
}

// 32-bit RGBA, top row first. Any thread.
static NSMutableData* CrunchyrollPixels(CGImageRef image)
{
    if (image == nullptr)
        return nil;
    NSMutableData* pixels = [NSMutableData dataWithLength:(NSUInteger)k_PictureWidth * k_PictureHeight * 4];
    CGColorSpaceRef colors = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGContextRef context = CGBitmapContextCreate(pixels.mutableBytes, k_PictureWidth, k_PictureHeight, 8, k_PictureWidth * 4,
        colors, (CGBitmapInfo)kCGImageAlphaNoneSkipLast | kCGBitmapByteOrder32Big);
    CGColorSpaceRelease(colors);
    if (context == nullptr)
        return nil;
    CGContextDrawImage(context, CGRectMake(0, 0, k_PictureWidth, k_PictureHeight), image);
    CGContextRelease(context);
    return pixels;
}

// As in SitePage.cs.
static const int k_Sites = 5;

// Shows what's in it twice: as it is, and moved by instanceTransform.
@interface CardboardXRTwiceView : UIView
@end

@implementation CardboardXRTwiceView
+ (Class)layerClass { return [CAReplicatorLayer class]; }
@end

@interface CardboardXRCrunchyroll : UIViewController <WKScriptMessageHandler, WKUIDelegate, WKNavigationDelegate>
@property(nonatomic, readonly) BOOL byTouch;
@property(nonatomic, copy) NSString* note;
@property(nonatomic, copy) NSString* problem;
@property(nonatomic, copy) NSString* track;
@property(nonatomic) BOOL typing;
- (const float*)status;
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

static CardboardXRCrunchyroll* s_Pages[k_Sites] = {};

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
    // Whether it lies over Unity's view, and what it last showed there.
    BOOL _over;
    CardboardXRSheet _shown;
    NSMutableData* _picture;
    BOOL _pictureNew;
    BOOL _takingPicture;
    BOOL _asleep;
    NSTimeInterval _pictureAt;
    NSTimeInterval _busyUntil;
    // Whether its video plays, how far it is and how long, in seconds.
    float _status[3];
}

- (const float*)status { return _status; }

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
    [unity addSubview:_stage];
    [self putBack];
    if (MeshClass() == nil)
        _note = @"This iOS can't bend the page: episodes are pinned by the window's corners";
}

// The web view in its place: over Unity's view for an episode, and unseen under it otherwise, where it costs the phone nothing to show.
- (void)putBack
{
    [_web removeFromSuperview];
    [self straighten];
    _web.transform = CGAffineTransformIdentity;
    _web.frame = CGRectMake(0, 0, k_PageWidth, k_PageHeight);
    if (_over)
    {
        [_sheet addSubview:_web];
        [_sheet addSubview:_dot];
        return;
    }
    UIView* unity = UnityGetGLViewController().view;
    UIView* host = unity.window != nil ? (UIView*)unity.window : unity.superview;
    [host insertSubview:_web atIndex:0];
}

// As it was before it was bent (showBent).
- (void)straighten
{
    if (_shown.bent)
    {
        [CATransaction begin];
        [CATransaction setDisableActions:YES];
        [(NSObject*)_sheet.layer setMeshTransform:nil];
        _sheet.layer.bounds = CGRectMake(0, 0, k_PageWidth, k_PageHeight);
        _web.transform = CGAffineTransformIdentity;
        _web.frame = CGRectMake(0, 0, k_PageWidth, k_PageHeight);
        _dot.transform = CGAffineTransformIdentity;
        [CATransaction commit];
    }
    memset(&_shown, 0, sizeof(_shown));
}

- (void)setOver:(BOOL)over
{
    if (over == _over)
        return;
    _over = over;
    _waitingCount = 0;
    _stage.alpha = 0;
    _pictureNew = NO;
    [self busy];
    if (!_byTouch)
        [self putBack];
}

// ---------- its picture ----------

- (void)busy
{
    _busyUntil = NSProcessInfo.processInfo.systemUptime + k_BusySeconds;
    _pictureAt = 0;
}

// Copies the page's latest picture if it's new, and starts the next when it's time.
- (BOOL)copyPicture:(void*)into capacity:(int)capacity
{
    if (_web == nil || _over || _byTouch || _asleep)
        return NO;
    NSTimeInterval now = NSProcessInfo.processInfo.systemUptime;
    if (!_takingPicture && now - _pictureAt >= (now < _busyUntil || _web.isLoading ? k_BusyInterval : k_IdleInterval))
        [self takePicture];
    if (!_pictureNew || capacity < (int)_picture.length)
        return NO;
    memcpy(into, _picture.bytes, _picture.length);
    _pictureNew = NO;
    return YES;
}

- (void)takePicture
{
    _takingPicture = YES;
    _pictureAt = NSProcessInfo.processInfo.systemUptime;
    WKSnapshotConfiguration* configuration = [[WKSnapshotConfiguration alloc] init];
    configuration.afterScreenUpdates = NO;
    configuration.snapshotWidth = @(k_PictureWidth / UIScreen.mainScreen.scale);
    __weak CardboardXRCrunchyroll* weakSelf = self;
    [_web takeSnapshotWithConfiguration:configuration completionHandler:^(UIImage* image, NSError* error) {
        // Unpacked away from the main thread, which draws the room.
        dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
            NSMutableData* pixels = CrunchyrollPixels(image.CGImage);
            dispatch_async(dispatch_get_main_queue(), ^{
                CardboardXRCrunchyroll* me = weakSelf;
                if (me == nil)
                    return;
                me->_takingPicture = NO;
                if (pixels == nil || me->_over)
                    return;
                me->_picture = pixels;
                me->_pictureNew = YES;
            });
        });
    }];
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
    _asleep = on;
    if (!on)
        [self busy];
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
    if (_byTouch || !_over)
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
    [self queue:sheet];
}

- (void)bend:(const float*)points rows:(const int*)rows dot:(CGPoint)dot
{
    if (_byTouch || !_over)
        return;
    CardboardXRSheet sheet = {};
    sheet.eyes = 1;
    sheet.bent = YES;
    memcpy(sheet.points, points, sizeof(sheet.points));
    memcpy(sheet.rows, rows, sizeof(sheet.rows));
    sheet.dot = dot;
    [self queue:sheet];
}

- (void)queue:(const CardboardXRSheet&)sheet
{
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

// Whether it would look the same as what's shown: with the head still the phone then has nothing to do. Less than a third of a pixel.
- (BOOL)isShown:(const CardboardXRSheet&)sheet
{
    if (sheet.eyes != _shown.eyes || sheet.bent != _shown.bent || !sheet.bent || memcmp(sheet.rows, _shown.rows, sizeof(sheet.rows)) != 0)
        return NO;
    if (fabs(sheet.dot.x - _shown.dot.x) > 0.001 || fabs(sheet.dot.y - _shown.dot.y) > 0.001)
        return NO;
    for (int i = 0; i < k_MeshPoints * k_MeshNumbers; i++)
        if (sheet.rows[i / (k_MeshAcross * k_MeshNumbers)] != 0 && fabsf(sheet.points[i] - _shown.points[i]) > 0.0001f)
            return NO;
    return YES;
}

// The grid as Core Animation takes it, or nil if nothing of it shows. The sheet's own size is the screen's width and the page's shape. Every
// piece has a real size: one without any can hang the phone.
static id MeshFrom(const CardboardXRSheet& sheet, CGSize screen, CGSize size)
{
    static CardboardXRMeshVertex vertices[k_MeshPoints];
    static CardboardXRMeshFace faces[k_MeshPoints];
    for (int i = 0; i < k_MeshPoints; i++)
    {
        const float* p = sheet.points + i * k_MeshNumbers;
        vertices[i].from = CGPointMake(p[0], p[1]);
        vertices[i].to = { p[2] * screen.width / size.width, p[3] * screen.height / size.height, 0 };
    }
    int count = 0;
    for (int row = 0; row < 2 * k_MeshDown; row++)
    {
        if (row % k_MeshDown == k_MeshDown - 1 || sheet.rows[row] == 0 || sheet.rows[row + 1] == 0)
            continue;
        for (int column = 0; column < k_MeshAcross - 1; column++)
        {
            const unsigned int a = row * k_MeshAcross + column, b = a + 1, d = a + k_MeshAcross, c = d + 1;
            // Twice the area of each half, in points.
            #define HALF(i, j, k) (((vertices[j].to.x - vertices[i].to.x) * (vertices[k].to.y - vertices[i].to.y) - \
                (vertices[k].to.x - vertices[i].to.x) * (vertices[j].to.y - vertices[i].to.y)) * size.width * size.height)
            // Written so that something that isn't a number fails too.
            const BOOL real = HALF(a, b, c) > 1 && HALF(a, c, d) > 1 && HALF(a, b, d) > 1 && HALF(b, c, d) > 1;
            #undef HALF
            if (!real)
                continue;
            CardboardXRMeshFace face = {};
            face.corners[0] = a;
            face.corners[1] = b;
            face.corners[2] = c;
            face.corners[3] = d;
            faces[count++] = face;
        }
    }
    if (count == 0)
        return nil;
    id mesh = [MeshClass() meshTransformWithVertexCount:k_MeshPoints vertices:vertices faceCount:count faces:faces depthNormalization:@"none"];
    // As it is, with no rounding between the points.
    [mesh setSubdivisionSteps:0];
    return mesh;
}

- (void)showBent:(const CardboardXRSheet&)sheet
{
    if ([self isShown:sheet])
        return;
    const CGSize screen = _stage.bounds.size;
    const CGSize size = CGSizeMake(screen.width, screen.width * k_PageHeight / k_PageWidth);
    id mesh = MeshFrom(sheet, screen, size);
    [CATransaction begin];
    [CATransaction setDisableActions:YES];
    _stage.alpha = mesh == nil ? 0 : 1;
    if (mesh != nil)
    {
        // Both eyes are in the grid.
        CAReplicatorLayer* twice = (CAReplicatorLayer*)_stage.layer;
        twice.instanceCount = 1;
        twice.instanceTransform = CATransform3DIdentity;
        _sheet.layer.mask = nil;
        _sheet.layer.transform = CATransform3DIdentity;
        _sheet.layer.bounds = CGRectMake(0, 0, size.width, size.height);
        _sheet.layer.position = CGPointZero;
        // Drawn no larger than the screen, which is all that can be seen.
        const CGFloat scale = size.width / k_PageWidth;
        _web.transform = CGAffineTransformMakeScale(scale, scale);
        _web.center = CGPointMake(size.width / 2, size.height / 2);
        _dot.transform = CGAffineTransformMakeScale(scale, scale);
        _dot.hidden = sheet.dot.x < 0;
        _dot.center = CGPointMake(sheet.dot.x * size.width, sheet.dot.y * size.height);
        [(NSObject*)_sheet.layer setMeshTransform:mesh];
    }
    [CATransaction commit];
    _shown = sheet;
}

- (void)show:(const CardboardXRSheet&)sheet
{
    if (sheet.bent)
    {
        [self showBent:sheet];
        return;
    }
    [self straighten];
    _shown = sheet;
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
    [self busy];
    if (url != nil)
        [_web loadRequest:[NSURLRequest requestWithURL:url]];
}

- (void)back
{
    [self busy];
    if (_web.canGoBack)
        [_web goBack];
}

- (void)act:(NSString*)what a:(float)a b:(float)b
{
    [self busy];
    [_web evaluateJavaScript:[NSString stringWithFormat:@"window.crDo && crDo('%@', %.4f, %.4f); 0", what, a, b] completionHandler:nil];
}

- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    if (![message.body isKindOfClass:[NSDictionary class]])
        return;
    NSArray* status = message.body[@"status"];
    if ([status isKindOfClass:[NSArray class]] && status.count == 3)
        for (int i = 0; i < 3; i++)
            _status[i] = [status[i] isKindOfClass:[NSNumber class]] ? [status[i] floatValue] : 0;
    NSString* note = message.body[@"note"];
    if ([note isKindOfClass:[NSString class]])
        _note = note;
    // Something new came into view, such as a picture that has loaded.
    if (message.body[@"changed"] != nil)
        _busyUntil = MAX(_busyUntil, NSProcessInfo.processInfo.systemUptime + 0.5);
    NSString* track = message.body[@"track"];
    if ([track isKindOfClass:[NSString class]])
        _track = [track copy];
    if (message.body[@"typing"] != nil)
        _typing = YES;
}

- (WKWebView*)webView:(WKWebView*)webView createWebViewWithConfiguration:(WKWebViewConfiguration*)configuration
    forNavigationAction:(WKNavigationAction*)navigationAction windowFeatures:(WKWindowFeatures*)windowFeatures
{
    [_web loadRequest:navigationAction.request];
    return nil;
}

// Allowed, but in this page: WebKit's own value for not handing a link to an installed app that claims it, as these sites' do.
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
    memset(_status, 0, sizeof(_status));
    [self busy];
}

- (void)webView:(WKWebView*)webView didFinishNavigation:(WKNavigation*)navigation { [self busy]; }

- (void)webView:(WKWebView*)webView didFailProvisionalNavigation:(WKNavigation*)navigation withError:(NSError*)error
{
    if (error.code != NSURLErrorCancelled && [error.domain isEqualToString:NSURLErrorDomain])
        _problem = @"The site didn't open. Check your connection, then press Back or Search.";
}

- (void)webViewWebContentProcessDidTerminate:(WKWebView*)webView
{
    _problem = @"The phone ran short of memory and closed the page. It's opening again.";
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
    [self busy];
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

// ---------- for SitePage.cs ----------

static CardboardXRCrunchyroll* Page(int site) { return site >= 0 && site < k_Sites ? s_Pages[site] : nil; }

static NSString* SiteText(const char* text)
{
    NSString* string = text == nullptr ? nil : [NSString stringWithUTF8String:text];
    return string == nil ? @"" : string;
}

// Unity frees what it's given with free().
static char* SiteTake(NSString* text) { return strdup(text == nil ? "" : text.UTF8String); }

extern "C" void CardboardXR_WebSitePrepare(int site, const char* script)
{
    if (site < 0 || site >= k_Sites || s_Pages[site] != nil)
        return;
    s_Pages[site] = [[CardboardXRCrunchyroll alloc] init];
    [s_Pages[site] prepare:SiteText(script)];
}

extern "C" void CardboardXR_WebSiteShutdown(int site)
{
    if (Page(site) == nil)
        return;
    [Page(site) shutdown];
    s_Pages[site] = nil;
}

extern "C" void CardboardXR_WebSiteSleep(int site, int on) { [Page(site) sleep:on != 0]; }

extern "C" void CardboardXR_WebSitePlace(int site, const float* maps, int eyes, const float* shape, int corners, float dotX, float dotY)
{
    [Page(site) place:maps eyes:eyes shape:shape corners:corners dot:CGPointMake(dotX, dotY)];
}

extern "C" int CardboardXR_WebSiteCanBend() { return MeshClass() != nil ? 1 : 0; }
extern "C" void CardboardXR_WebSiteBend(int site, const float* points, const int* rows, float dotX, float dotY)
{
    [Page(site) bend:points rows:rows dot:CGPointMake(dotX, dotY)];
}
extern "C" void CardboardXR_WebSiteOver(int site, int on) { [Page(site) setOver:on != 0]; }
extern "C" int CardboardXR_WebSitePicture(int site, void* into, int capacity) { return [Page(site) copyPicture:into capacity:capacity] ? 1 : 0; }

extern "C" void CardboardXR_WebSiteDo(int site, const char* what, float a, float b) { [Page(site) act:SiteText(what) a:a b:b]; }
extern "C" void CardboardXR_WebSiteOpen(int site, const char* address) { [Page(site) open:SiteText(address)]; }
extern "C" void CardboardXR_WebSiteBack(int site) { [Page(site) back]; }
extern "C" void CardboardXR_WebSiteTouch(int site) { [Page(site) startTouch]; }
extern "C" int CardboardXR_WebSiteByTouch(int site) { return Page(site).byTouch ? 1 : 0; }
extern "C" void CardboardXR_WebSiteStatus(int site, float* into)
{
    CardboardXRCrunchyroll* page = Page(site);
    if (page == nil)
        memset(into, 0, 3 * sizeof(float));
    else
        memcpy(into, [page status], 3 * sizeof(float));
}

extern "C" int CardboardXR_WebSiteTakeTyping(int site)
{
    BOOL typing = Page(site).typing;
    Page(site).typing = NO;
    return typing ? 1 : 0;
}

extern "C" char* CardboardXR_WebSiteTakeNote(int site)
{
    char* taken = SiteTake(Page(site).note);
    Page(site).note = nil;
    return taken;
}

extern "C" char* CardboardXR_WebSiteTakeProblem(int site)
{
    char* taken = SiteTake(Page(site).problem);
    Page(site).problem = nil;
    return taken;
}

extern "C" char* CardboardXR_WebSiteTakeTrack(int site)
{
    char* taken = SiteTake(Page(site).track);
    Page(site).track = nil;
    return taken;
}
