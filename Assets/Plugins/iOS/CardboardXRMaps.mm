// Google's map and Street View for the Maps app (MapsDemo.cs), in a web view that lies over Unity's view. The map is shaped to the app's window as each
// eye sees it, as Crunchyroll's site is; Street View fills the view, its flat picture put where the head was looking when it was drawn (StreetPlace.cs).
// The page is ours (maps-page.html) and shows Google's own Maps JavaScript API. Everything runs on the main thread, as Unity's scripts do.

#import <UIKit/UIKit.h>
#import <WebKit/WebKit.h>

extern "C" UIViewController* UnityGetGLViewController();

static const CGFloat k_MapsDotSize = 14;
// As in CardboardXRCrunchyroll.mm: Unity's picture reaches the screen about this many frames later than a view does.
static const int k_MapsFramesLate = 1;
// As in MapsNative.cs: ready, how many times Street View has opened, the way it faced, the last look it drew and its zoom, and how
// far it has got: 1 the page, 2 Google's program, 3 the map's pictures.
static const int k_MapsStatus = 6;
// How long it stays after it was closed, or got ready and not opened, in seconds.
static const double k_MapsRestSeconds = 180;
static const double k_MapsWarmSeconds = 90;
// The picture of the page, in pixels, as in MapsNative.cs.
static const int k_MapsPictureWidth = 640;
static const int k_MapsPictureHeight = 360;

struct CardboardXRMapsSheet
{
    int eyes;
    CATransform3D first;
    CATransform3D toSecond;
    int corners;
    CGPoint shape[8];
    CGPoint dot;
};

static NSString* s_MapsNote = nil;
static NSString* s_MapsProblem = nil;
// Google's name for what's wrong with the key, or @"" if it gave none; nil if nothing is.
static NSString* s_MapsBadKey = nil;
static float s_MapsStatus[k_MapsStatus] = {};
static NSMutableData* s_MapsPicture = nil;

@interface CardboardXRMapsStage : UIView
@end

@implementation CardboardXRMapsStage
+ (Class)layerClass { return [CAReplicatorLayer class]; }
@end

@interface CardboardXRMaps : NSObject <WKScriptMessageHandler, WKNavigationDelegate>
@property(nonatomic, readonly) BOOL rests;
@property(nonatomic, readonly) NSString* key;
@end

// The web view's configuration would otherwise keep what it tells alive.
@interface CardboardXRMapsRelay : NSObject <WKScriptMessageHandler>
@property(nonatomic, weak) id<WKScriptMessageHandler> target;
@end

@implementation CardboardXRMapsRelay
- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    [self.target userContentController:controller didReceiveScriptMessage:message];
}
@end

static CardboardXRMaps* s_Maps = nil;
extern "C" void CardboardXR_MapsShutdown();

// Signing the app again may change its name, and with it this.
static NSString* MapsAddress()
{
    NSString* app = [NSBundle.mainBundle.bundleIdentifier lowercaseString];
    return [@"https://" stringByAppendingString:app.length > 0 ? app : @"extrudedreality.app"];
}

@implementation CardboardXRMaps
{
    WKWebView* _web;
    CardboardXRMapsStage* _stage;
    UIView* _sheet;
    UIView* _dot;
    CAShapeLayer* _mask;
    NSString* _page;
    CGSize _size;
    BOOL _fills;
    NSString* _key;
    // Getting ready or closed, and which time, for the timer that ends it.
    BOOL _rests;
    int _rest;
    CardboardXRMapsSheet _waiting[k_MapsFramesLate + 1];
    int _waitingCount;
}

- (void)prepare:(NSString*)page key:(NSString*)key warm:(BOOL)warm
{
    _page = page;
    _key = key;
    WKWebViewConfiguration* configuration = [[WKWebViewConfiguration alloc] init];
    CardboardXRMapsRelay* relay = [[CardboardXRMapsRelay alloc] init];
    relay.target = self;
    [configuration.userContentController addScriptMessageHandler:relay name:@"maps"];
    // Only letters, digits, - and _ (MapsKey.cs), so it can go into a script.
    [configuration.userContentController addUserScript:[[WKUserScript alloc] initWithSource:[NSString stringWithFormat:@"window.mapsKey = '%@'; window.mapsWarm = %@;", key, warm ? @"true" : @"false"]
        injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:YES]];
    _size = CGSizeMake(1120, 630);
    _web = [[WKWebView alloc] initWithFrame:CGRectMake(0, 0, _size.width, _size.height) configuration:configuration];
    _web.navigationDelegate = self;
    _web.scrollView.scrollEnabled = NO;
    _web.scrollView.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;
    _web.backgroundColor = UIColor.blackColor;

    UIView* unity = UnityGetGLViewController().view;
    _stage = [[CardboardXRMapsStage alloc] initWithFrame:unity.bounds];
    _stage.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    // Touches are Unity's.
    _stage.userInteractionEnabled = NO;
    _stage.clipsToBounds = YES;
    _stage.alpha = 0;
    _sheet = [[UIView alloc] initWithFrame:_web.frame];
    _sheet.layer.anchorPoint = CGPointZero;
    _dot = [[UIView alloc] initWithFrame:CGRectMake(0, 0, k_MapsDotSize, k_MapsDotSize)];
    _dot.backgroundColor = UIColor.whiteColor;
    _dot.layer.cornerRadius = k_MapsDotSize / 2;
    _dot.layer.borderWidth = 2;
    _dot.layer.borderColor = [UIColor colorWithWhite:0 alpha:0.5].CGColor;
    _mask = [CAShapeLayer layer];
    [_sheet addSubview:_web];
    [_sheet addSubview:_dot];
    [_stage addSubview:_sheet];
    [unity addSubview:_stage];
    [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(memoryIsShort) name:UIApplicationDidReceiveMemoryWarningNotification object:nil];
    [self load];
    if (warm)
        [self restFor:k_MapsWarmSeconds];
}

- (BOOL)rests { return _rests; }
- (NSString*)key { return _key; }

// Out of sight until it's opened again, and gone if it isn't for this long.
- (void)restFor:(double)seconds
{
    _rests = YES;
    int rest = ++_rest;
    _waitingCount = 0;
    _stage.alpha = 0;
    __weak CardboardXRMaps* weakSelf = self;
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(seconds * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
        CardboardXRMaps* me = weakSelf;
        if (me != nil && me == s_Maps && me->_rests && me->_rest == rest)
            CardboardXR_MapsShutdown();
    });
}

- (void)close
{
    // Before there's a map the page just goes on getting ready.
    [self act:@"leave" a:0 b:0 c:0];
    [self resize:CGSizeMake(1120, 630) fills:NO];
    [self restFor:k_MapsRestSeconds];
    _stage.hidden = s_MapsStatus[0] > 0;
}

// As if it were new: nothing of the last time counts any more.
- (void)reopen
{
    _rests = NO;
    _stage.hidden = NO;
    s_MapsStatus[0] = s_MapsStatus[1] = s_MapsStatus[2] = s_MapsStatus[3] = 0;
    [self askToOpen];
}

- (void)askToOpen { [_web evaluateJavaScript:@"window.mapsOpen && mapsOpen(false); 0" completionHandler:nil]; }

- (void)memoryIsShort
{
    if (_rests && self == s_Maps)
        CardboardXR_MapsShutdown();
}

- (void)load
{
    memset(s_MapsStatus, 0, sizeof(s_MapsStatus));
    // An address of its own, which a key can be limited to.
    [_web loadHTMLString:_page baseURL:[NSURL URLWithString:MapsAddress()]];
}

- (void)shutdown
{
    [NSNotificationCenter.defaultCenter removeObserver:self];
    [_web.configuration.userContentController removeScriptMessageHandlerForName:@"maps"];
    _web.navigationDelegate = nil;
    [_web stopLoading];
    [_web removeFromSuperview];
    [_stage removeFromSuperview];
    _web = nil;
    _stage = nil;
}

// Out of sight a page stops drawing.
- (void)sleep:(BOOL)on
{
    _stage.hidden = on;
}

// What's on the page now, for while it can't be shown itself.
- (void)takePicture
{
    if (_web == nil || _fills || s_MapsStatus[0] <= 0)
        return;
    WKSnapshotConfiguration* configuration = [[WKSnapshotConfiguration alloc] init];
    configuration.afterScreenUpdates = NO;
    configuration.snapshotWidth = @(k_MapsPictureWidth / UIScreen.mainScreen.scale);
    __weak CardboardXRMaps* weakSelf = self;
    [_web takeSnapshotWithConfiguration:configuration completionHandler:^(UIImage* image, NSError* error) {
        // Closed, or in Street View, meanwhile.
        CardboardXRMaps* me = weakSelf;
        if (me == nil || me->_web == nil || me->_fills || image.CGImage == nullptr)
            return;
        NSMutableData* pixels = [NSMutableData dataWithLength:(NSUInteger)k_MapsPictureWidth * k_MapsPictureHeight * 4];
        CGColorSpaceRef colors = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
        CGContextRef context = CGBitmapContextCreate(pixels.mutableBytes, k_MapsPictureWidth, k_MapsPictureHeight, 8, k_MapsPictureWidth * 4,
            colors, (CGBitmapInfo)kCGImageAlphaNoneSkipLast | kCGBitmapByteOrder32Big);
        CGColorSpaceRelease(colors);
        if (context == nullptr)
            return;
        CGContextDrawImage(context, CGRectMake(0, 0, k_MapsPictureWidth, k_MapsPictureHeight), image.CGImage);
        CGContextRelease(context);
        s_MapsPicture = pixels;
    }];
}

// How large the page is, in points, and whether it fills the view, with nothing of the room around it.
- (void)resize:(CGSize)size fills:(BOOL)fills
{
    _size = size;
    _fills = fills;
    _waitingCount = 0;
    _stage.backgroundColor = fills ? UIColor.blackColor : UIColor.clearColor;
    _sheet.layer.mask = nil;
    _sheet.layer.transform = CATransform3DIdentity;
    _sheet.bounds = CGRectMake(0, 0, size.width, size.height);
    _web.frame = _sheet.bounds;
}

// From shares of the page to shares of the screen, as one of the page's points to one from the screen's middle.
- (CATransform3D)transformFrom:(const float*)m
{
    const CGSize screen = _stage.bounds.size;
    CATransform3D t = CATransform3DIdentity;
    t.m11 = (m[0] - 0.5 * m[6]) * screen.width / _size.width;
    t.m21 = (m[1] - 0.5 * m[7]) * screen.width / _size.height;
    t.m41 = (m[2] - 0.5 * m[8]) * screen.width;
    t.m12 = (m[3] - 0.5 * m[6]) * screen.height / _size.width;
    t.m22 = (m[4] - 0.5 * m[7]) * screen.height / _size.height;
    t.m42 = (m[5] - 0.5 * m[8]) * screen.height;
    t.m14 = m[6] / _size.width;
    t.m24 = m[7] / _size.height;
    t.m44 = m[8];
    return t;
}

- (void)place:(const float*)maps eyes:(int)eyes shape:(const float*)shape corners:(int)corners dot:(CGPoint)dot
{
    CardboardXRMapsSheet sheet = {};
    // Nothing of it is in view.
    sheet.eyes = eyes == 2 && corners < 3 ? 0 : eyes;
    if (sheet.eyes > 0)
        sheet.first = [self transformFrom:maps];
    if (sheet.eyes == 2)
        sheet.toSecond = CATransform3DConcat(CATransform3DInvert(sheet.first), [self transformFrom:maps + 9]);
    sheet.corners = MIN(corners, 8);
    for (int i = 0; i < sheet.corners; i++)
        sheet.shape[i] = CGPointMake(shape[i * 2] * _size.width, shape[i * 2 + 1] * _size.height);
    sheet.dot = dot;
    // Filling the view, there's nothing of Unity's to keep in step with: the sooner the better.
    if (sheet.eyes == 0 || _fills)
    {
        _waitingCount = 0;
        [self show:sheet];
        return;
    }
    _waiting[_waitingCount++] = sheet;
    if (_waitingCount <= k_MapsFramesLate)
        return;
    [self show:_waiting[0]];
    for (int i = 1; i < _waitingCount; i++)
        _waiting[i - 1] = _waiting[i];
    _waitingCount--;
}

- (void)show:(const CardboardXRMapsSheet&)sheet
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
        CGFloat area = 0;
        for (int i = 0; i < sheet.corners; i++)
        {
            CGPoint a = sheet.shape[i], b = sheet.shape[(i + 1) % sheet.corners];
            area += (a.x * b.y - b.x * a.y) / 2;
        }
        if (sheet.eyes == 1 || area > 0.999 * _size.width * _size.height)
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
        _dot.center = CGPointMake(sheet.dot.x * _size.width, sheet.dot.y * _size.height);
    }
    [CATransaction commit];
}

- (void)act:(NSString*)what a:(float)a b:(float)b c:(float)c
{
    [_web evaluateJavaScript:[NSString stringWithFormat:@"window.mapsDo && mapsDo('%@', %.5f, %.5f, %.5f); 0", what, a, b, c] completionHandler:nil];
}

- (void)search:(NSString*)wanted
{
    // As JSON, whatever is in it stays text.
    NSData* json = [NSJSONSerialization dataWithJSONObject:@[ wanted ] options:0 error:nil];
    NSString* list = json == nil ? @"[\"\"]" : [[NSString alloc] initWithData:json encoding:NSUTF8StringEncoding];
    [_web evaluateJavaScript:[NSString stringWithFormat:@"window.mapsSearch && mapsSearch(%@[0]); 0", list] completionHandler:nil];
}

static float MapsNumber(id value)
{
    return [value isKindOfClass:[NSNumber class]] ? [value floatValue] : 0;
}

- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    if (![message.body isKindOfClass:[NSDictionary class]])
        return;
    NSDictionary* body = message.body;
    NSString* step = [body[@"step"] isKindOfClass:[NSString class]] ? body[@"step"] : nil;
    if (step != nil)
        s_MapsStatus[5] = [step isEqualToString:@"page"] ? 1 : [step isEqualToString:@"program"] ? 2 : 3;
    // Opened before the page that was getting ready was there to be told so.
    if (s_MapsStatus[5] == 1 && step != nil && !_rests)
        [self askToOpen];
    if (body[@"ready"] != nil)
        s_MapsStatus[0] = 1;
    if (body[@"street"] != nil)
    {
        s_MapsStatus[1] += 1;
        s_MapsStatus[2] = MapsNumber(body[@"street"]);
    }
    NSArray* drawn = body[@"drawn"];
    if ([drawn isKindOfClass:[NSArray class]] && drawn.count == 2)
    {
        s_MapsStatus[3] = MapsNumber(drawn[0]);
        s_MapsStatus[4] = MapsNumber(drawn[1]);
    }
    if ([body[@"note"] isKindOfClass:[NSString class]])
        s_MapsNote = body[@"note"];
    if ([body[@"problem"] isKindOfClass:[NSString class]])
        s_MapsProblem = body[@"problem"];
    if (body[@"badKey"] != nil)
        s_MapsBadKey = [body[@"badKey"] isKindOfClass:[NSString class]] ? body[@"badKey"] : @"";
}

// The page goes nowhere else.
- (void)webView:(WKWebView*)webView decidePolicyForNavigationAction:(WKNavigationAction*)action
    decisionHandler:(void (^)(WKNavigationActionPolicy))decisionHandler
{
    decisionHandler(action.navigationType == WKNavigationTypeOther ? WKNavigationActionPolicyAllow : WKNavigationActionPolicyCancel);
}

- (void)webView:(WKWebView*)webView didFailProvisionalNavigation:(WKNavigation*)navigation withError:(NSError*)error { [self failed:error]; }
- (void)webView:(WKWebView*)webView didFailNavigation:(WKNavigation*)navigation withError:(NSError*)error { [self failed:error]; }

- (void)failed:(NSError*)error
{
    if (error.code == NSURLErrorCancelled)
        return;
    // Nobody is waiting for it yet, and opening Maps then starts afresh instead of waiting for a page that won't come.
    if (_rests && self == s_Maps)
        CardboardXR_MapsShutdown();
    else
        s_MapsProblem = [@"Google Maps didn't open: " stringByAppendingString:error.localizedDescription ?: @""];
}

- (void)webViewWebContentProcessDidTerminate:(WKWebView*)webView
{
    if (_rests && self == s_Maps)
    {
        CardboardXR_MapsShutdown();
        return;
    }
    s_MapsProblem = @"The phone ran short of memory and closed the map. It's opening again.";
    [self load];
}

@end

// ---------- for MapsNative.cs ----------

static NSString* MapsText(const char* text)
{
    NSString* string = text == nullptr ? nil : [NSString stringWithUTF8String:text];
    return string == nil ? @"" : string;
}

// Unity frees what it's given with free().
static char* MapsTake(NSString* __strong* text)
{
    char* taken = strdup(*text == nil ? "" : (*text).UTF8String);
    *text = nil;
    return taken;
}

extern "C" void CardboardXR_MapsPrepare(const char* page, const char* key)
{
    s_MapsNote = s_MapsProblem = nil;
    s_MapsBadKey = nil;
    if (s_Maps != nil && [s_Maps.key isEqualToString:MapsText(key)])
    {
        if (s_Maps.rests)
            [s_Maps reopen];
        return;
    }
    CardboardXR_MapsShutdown();
    s_Maps = [[CardboardXRMaps alloc] init];
    [s_Maps prepare:MapsText(page) key:MapsText(key) warm:NO];
}

// A little later, so that the menu that's just opening isn't held up, and not on a phone that's hot already.
extern "C" void CardboardXR_MapsWarm(const char* page, const char* key)
{
    NSString* pageText = MapsText(page);
    NSString* keyText = MapsText(key);
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(0.6 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
        if (s_Maps != nil || NSProcessInfo.processInfo.thermalState >= NSProcessInfoThermalStateSerious)
            return;
        s_Maps = [[CardboardXRMaps alloc] init];
        [s_Maps prepare:pageText key:keyText warm:YES];
    });
}

extern "C" void CardboardXR_MapsRest() { [s_Maps close]; }

extern "C" void CardboardXR_MapsShutdown()
{
    [s_Maps shutdown];
    s_Maps = nil;
    s_MapsPicture = nil;
}

extern "C" void CardboardXR_MapsSleep(int on) { [s_Maps sleep:on != 0]; }
extern "C" void CardboardXR_MapsAskPicture() { [s_Maps takePicture]; }

extern "C" int CardboardXR_MapsTakePicture(unsigned char* pixels, int capacity)
{
    if (s_MapsPicture == nil || capacity < (int)s_MapsPicture.length)
        return 0;
    memcpy(pixels, s_MapsPicture.bytes, s_MapsPicture.length);
    s_MapsPicture = nil;
    return 1;
}

extern "C" void CardboardXR_MapsPlace(const float* maps, int eyes, const float* shape, int corners, float dotX, float dotY)
{
    [s_Maps place:maps eyes:eyes shape:shape corners:corners dot:CGPointMake(dotX, dotY)];
}

extern "C" void CardboardXR_MapsResize(float width, float height, int fills) { [s_Maps resize:CGSizeMake(width, height) fills:fills != 0]; }
extern "C" void CardboardXR_MapsDo(const char* what, float a, float b, float c) { [s_Maps act:MapsText(what) a:a b:b c:c]; }
extern "C" void CardboardXR_MapsSearch(const char* wanted) { [s_Maps search:MapsText(wanted)]; }
extern "C" void CardboardXR_MapsStatus(float* into) { memcpy(into, s_MapsStatus, sizeof(s_MapsStatus)); }
extern "C" char* CardboardXR_MapsTakeNote() { return MapsTake(&s_MapsNote); }
extern "C" char* CardboardXR_MapsTakeProblem() { return MapsTake(&s_MapsProblem); }

extern "C" int CardboardXR_MapsTakeBadKey()
{
    return s_MapsBadKey != nil ? 1 : 0;
}

extern "C" char* CardboardXR_MapsTakeTrouble() { return MapsTake(&s_MapsBadKey); }

// Where the page says it's from, which a key may be limited to.
extern "C" char* CardboardXR_MapsAddress() { return strdup(MapsAddress().UTF8String); }
