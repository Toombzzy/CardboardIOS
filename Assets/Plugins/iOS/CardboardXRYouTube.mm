// YouTube for the YouTube demo (YouTubeDemo.cs), in two web views, because YouTube only plays in its own
// player:
//   The site, to find a video in. It sits unseen under Unity's view, and Unity shows pictures of it on
//   a panel in the room and passes on where the user looks and pinches (site.txt). It can also be
//   brought to the front, to use by touch with the phone in the hand.
//   The player (player.html). A video plays in the app's own window: the player stays unseen under Unity's
//   view too, and sends each picture of the video (eyes.txt) for Unity to show there. Only when the user asks
//   for Theatre does it cover Unity, and draw the video for both eyes with the app's lens settings. Unity
//   then keeps running underneath, without drawing: its hand tracking sends the hand's joints and pinches to the page.
// Both are made when the demo starts and kept until it ends, so a video starts sooner. And speech, for
// searching by voice. Everything here runs on the main thread, as Unity's scripts do, except where noted.

#import <AVFoundation/AVFoundation.h>
#import <CoreMotion/CoreMotion.h>
#import <ImageIO/ImageIO.h>
#import <QuartzCore/QuartzCore.h>
#import <Speech/Speech.h>
#import <UIKit/UIKit.h>
#import <VideoToolbox/VideoToolbox.h>
#import <WebKit/WebKit.h>
#include <algorithm>
#include <atomic>
#include <deque>
#include <mutex>

extern "C" UIViewController* UnityGetGLViewController();

typedef NS_ENUM(int, CardboardXRYouTubeState)
{
    CardboardXRYouTubeClosed = 0,
    CardboardXRYouTubeBrowsing = 1,
    CardboardXRYouTubeWatching = 2,
    CardboardXRYouTubeInWindow = 3,
};

// The site's view in the room, in points, and how many pixels wide its pictures are.
static const CGFloat k_SiteWidth = 640;
static const CGFloat k_SiteHeight = 371;
static const int k_PictureWidth = 1280;
static const int k_PictureHeight = 742;
// The player's view while it plays in the app's window, in points, which YouTube picks the video's quality by, and the
// video's pictures there, in pixels: as large as eyes.txt makes them, or larger.
static const CGFloat k_PlayerWidth = 1280;
static const CGFloat k_PlayerHeight = 720;
static const int k_VideoWidth = 1280;
static const int k_VideoHeight = 720;
// Between pictures of the site, in seconds: for a while after something happens there, and otherwise.
static const NSTimeInterval k_BusyInterval = 0.12;
static const NSTimeInterval k_IdleInterval = 1.0;
static const NSTimeInterval k_BusySeconds = 2.5;

// What Unity hasn't been told yet: why a video wouldn't play, what's playing (its id, then its title),
// a line for the log, the video picked on the site, and whether a text field there was pressed.
static NSString* s_Problem = nil;
static NSString* s_Playing = nil;
static NSString* s_Note = nil;
static NSString* s_Picked = nil;
static BOOL s_Typing = NO;
// A game controller's step on the site had nowhere to go there.
static BOOL s_SiteEdge = NO;
// Whether the player wants the camera's view, which Unity draws, behind it.
static BOOL s_WantsCamera = NO;
// Whether what the player draws is where the head points.
static BOOL s_HasGaze = NO;
// Of the video in the window: whether it plays, how far it is and how long, in seconds, and how it's laid out (VIEWS in player.html).
static float s_Status[4] = { 0, 0, 0, 0 };

@interface CardboardXRYouTubeController : UIViewController <WKScriptMessageHandler, WKScriptMessageHandlerWithReply, WKUIDelegate, WKNavigationDelegate>
@property(nonatomic, copy) NSString* page;
@property(nonatomic, copy) NSString* eyes;
@property(nonatomic, copy) NSString* site;
@property(nonatomic, copy) NSString* settings;
@property(nonatomic, readonly) CardboardXRYouTubeState state;
@end

static CardboardXRYouTubeController* s_Controller = nil;

// Fills pixels with an image, 32-bit RGBA, top row first. Any thread.
static NSMutableData* PixelsFrom(CGImageRef image, int width, int height)
{
    if (image == nullptr)
        return nil;
    NSMutableData* pixels = [NSMutableData dataWithLength:(NSUInteger)width * height * 4];
    CGColorSpaceRef colors = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGContextRef context = CGBitmapContextCreate(pixels.mutableBytes, width, height, 8, width * 4,
        colors, (CGBitmapInfo)kCGImageAlphaNoneSkipLast | kCGBitmapByteOrder32Big);
    CGColorSpaceRelease(colors);
    if (context == nullptr)
        return nil;
    CGContextDrawImage(context, CGRectMake(0, 0, width, height), image);
    CGContextRelease(context);
    return pixels;
}

// Reads the film the player makes of its video (eyes.txt), with the phone's video chip, and has each picture ready when it's due. They come a little sooner or later than
// they were made, by how busy the phone is: shown as they come, motion stutters, so each waits until it's as old as the others.
@interface CardboardXRFilm : NSObject
// On a queue of its own: whether it could be read. Nothing else is for that queue.
- (BOOL)read:(NSDictionary*)piece;
// The newest picture that's due, if it wasn't taken yet, as 32-bit RGBA, top row first: 0 without one, 1 lying down, 2 upright. Any thread.
- (int)copyInto:(void*)into capacity:(int)capacity;
- (void)clear;
@end

@implementation CardboardXRFilm
{
    CMVideoFormatDescriptionRef _format;
    VTDecompressionSessionRef _session;
    NSData* _how;
    std::mutex _lock;
    std::deque<std::pair<CVPixelBufferRef, double>> _line;
    // The least that a picture was late by, which creeps up again in case the phone's and the page's clocks drift.
    double _late;
    BOOL _began;
    // Whether the video is an upright one, which the page tells.
    std::atomic<bool> _upright;
}

static const size_t k_FilmLine = 5;
// How much later than the quickest each is shown, in seconds.
static const double k_FilmWait = 0.035;

- (void)dealloc
{
    [self clear];
    [self endSession];
}

- (void)endSession
{
    if (_session != NULL)
    {
        VTDecompressionSessionInvalidate(_session);
        CFRelease(_session);
    }
    if (_format != NULL)
        CFRelease(_format);
    _session = NULL;
    _format = NULL;
}

- (void)clear
{
    std::lock_guard<std::mutex> guard(_lock);
    for (auto& picture : _line)
        CVPixelBufferRelease(picture.first);
    _line.clear();
    _began = NO;
}

// The largest a picture goes in the window's without changing its shape, in even numbers.
static void FitFilm(int width, int height, bool upright, int* fitWidth, int* fitHeight)
{
    const double roomWidth = upright ? k_VideoHeight : k_VideoWidth, roomHeight = upright ? k_VideoWidth : k_VideoHeight;
    const double scale = MIN(roomWidth / MAX(1, width), roomHeight / MAX(1, height));
    *fitWidth = MIN((int)roomWidth, MAX(2, (int)lround(width * scale / 2) * 2));
    *fitHeight = MIN((int)roomHeight, MAX(2, (int)lround(height * scale / 2) * 2));
}

// The chip makes its pictures the window's size as it reads them.
- (BOOL)open:(NSData*)how width:(int)width height:(int)height
{
    [self endSession];
    int fitWidth, fitHeight;
    FitFilm(width, height, _upright, &fitWidth, &fitHeight);
    NSDictionary* more = @{ (id)kCMFormatDescriptionExtension_SampleDescriptionExtensionAtoms : @{ @"avcC" : how } };
    if (CMVideoFormatDescriptionCreate(kCFAllocatorDefault, kCMVideoCodecType_H264, width, height, (__bridge CFDictionaryRef)more, &_format) != noErr)
        return NO;
    NSDictionary* into = @{
        (id)kCVPixelBufferPixelFormatTypeKey : @(kCVPixelFormatType_32BGRA),
        (id)kCVPixelBufferWidthKey : @(fitWidth),
        (id)kCVPixelBufferHeightKey : @(fitHeight),
    };
    return VTDecompressionSessionCreate(kCFAllocatorDefault, _format, NULL, (__bridge CFDictionaryRef)into, NULL, &_session) == noErr;
}

- (BOOL)read:(NSDictionary*)piece
{
    NSString *film = piece[@"film"], *how = piece[@"how"];
    NSNumber *at = piece[@"at"], *width = piece[@"width"], *height = piece[@"height"];
    if (![film isKindOfClass:[NSString class]] || ![at isKindOfClass:[NSNumber class]] || ![width isKindOfClass:[NSNumber class]] || ![height isKindOfClass:[NSNumber class]])
        return NO;
    NSData* data = [[NSData alloc] initWithBase64EncodedString:film options:0];
    if (data.length == 0)
        return NO;
    if ([piece[@"upright"] isKindOfClass:[NSNumber class]])
        _upright = [piece[@"upright"] boolValue];
    if ([how isKindOfClass:[NSString class]])
    {
        NSData* description = [[NSData alloc] initWithBase64EncodedString:how options:0];
        if (description.length == 0)
            return NO;
        if (_session == NULL || ![description isEqualToData:_how])
        {
            _how = [self open:description width:width.intValue height:height.intValue] ? description : nil;
            if (_how == nil)
                return NO;
        }
    }
    if (_session == NULL)
        return NO;
    CMBlockBufferRef block = NULL;
    CMSampleBufferRef sample = NULL;
    const size_t size = data.length;
    BOOL read = NO;
    if (CMBlockBufferCreateWithMemoryBlock(kCFAllocatorDefault, NULL, size, kCFAllocatorDefault, NULL, 0, size, kCMBlockBufferAssureMemoryNowFlag, &block) == noErr &&
        CMBlockBufferReplaceDataBytes(data.bytes, block, 0, size) == noErr &&
        CMSampleBufferCreateReady(kCFAllocatorDefault, block, _format, 1, 0, NULL, 1, &size, &sample) == noErr)
    {
        __block CVPixelBufferRef picture = NULL;
        // Without the flag for it, this only returns once the picture is there.
        OSStatus status = VTDecompressionSessionDecodeFrameWithOutputHandler(_session, sample, 0, NULL,
            ^(OSStatus result, VTDecodeInfoFlags flags, CVImageBufferRef image, CMTime time, CMTime duration) {
                if (result == noErr && image != NULL)
                    picture = CVPixelBufferRetain(image);
            });
        if (status == kVTInvalidSessionErr)
            [self endSession];
        // One that's larger than the window's picture after all can't be shown, and the page is told so.
        const int most = MAX(k_VideoWidth, k_VideoHeight), least = MIN(k_VideoWidth, k_VideoHeight);
        read = status == noErr && picture != NULL && (int)CVPixelBufferGetWidth(picture) <= (_upright ? least : most) && (int)CVPixelBufferGetHeight(picture) <= (_upright ? most : least);
        if (read)
            [self add:picture at:at.doubleValue];
        else if (picture != NULL)
            CVPixelBufferRelease(picture);
    }
    if (sample != NULL)
        CFRelease(sample);
    if (block != NULL)
        CFRelease(block);
    return read;
}

- (void)add:(CVPixelBufferRef)picture at:(double)at
{
    std::lock_guard<std::mutex> guard(_lock);
    double late = CACurrentMediaTime() - at;
    _late = _began ? MIN(_late + 0.0005, late) : late;
    _began = YES;
    _line.push_back({ picture, at });
    while (_line.size() > k_FilmLine)
    {
        CVPixelBufferRelease(_line.front().first);
        _line.pop_front();
    }
}

- (int)copyInto:(void*)into capacity:(int)capacity
{
    CVPixelBufferRef picture = NULL;
    {
        std::lock_guard<std::mutex> guard(_lock);
        double now = CACurrentMediaTime();
        while (!_line.empty() && _line.front().second + _late + k_FilmWait <= now)
        {
            if (picture != NULL)
                CVPixelBufferRelease(picture);
            picture = _line.front().first;
            _line.pop_front();
        }
    }
    if (picture == NULL)
        return 0;
    int width = (int)CVPixelBufferGetWidth(picture), height = (int)CVPixelBufferGetHeight(picture), got = 0;
    const BOOL upright = _upright;
    const int across = upright ? k_VideoHeight : k_VideoWidth, down = upright ? k_VideoWidth : k_VideoHeight;
    if (width <= across && height <= down && capacity >= across * down * 4 && CVPixelBufferLockBaseAddress(picture, kCVPixelBufferLock_ReadOnly) == kCVReturnSuccess)
    {
        const uint8_t* from = (const uint8_t*)CVPixelBufferGetBaseAddress(picture);
        const size_t row = CVPixelBufferGetBytesPerRow(picture);
        const int left = (across - width) / 2, top = (down - height) / 2;
        uint32_t* out = (uint32_t*)into;
        for (int y = 0; y < down; y++, out += across)
        {
            // Black around a video of another shape.
            if (y < top || y >= top + height)
            {
                std::fill_n(out, across, 0xff000000u);
                continue;
            }
            const uint32_t* line = (const uint32_t*)(from + (y - top) * row);
            uint32_t* to = out + left;
            std::fill_n(out, left, 0xff000000u);
            // Red and blue the other way around.
            for (int x = 0; x < width; x++)
                to[x] = (line[x] & 0xff00ff00u) | (line[x] >> 16 & 0xffu) | (line[x] & 0xffu) << 16;
            std::fill_n(to + width, across - left - width, 0xff000000u);
        }
        CVPixelBufferUnlockBaseAddress(picture, kCVPixelBufferLock_ReadOnly);
        got = upright ? 2 : 1;
    }
    CVPixelBufferRelease(picture);
    return got;
}

@end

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

@interface CardboardXRReplyRelay : NSObject <WKScriptMessageHandlerWithReply>
@property(nonatomic, weak) id<WKScriptMessageHandlerWithReply> target;
@end

@implementation CardboardXRReplyRelay
- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
                 replyHandler:(void (^)(id, NSString*))replyHandler
{
    if (self.target == nil)
        replyHandler(@0, nil);
    else
        [self.target userContentController:controller didReceiveScriptMessage:message replyHandler:replyHandler];
}
@end

@implementation CardboardXRYouTubeController
{
    WKWebView* _browser;
    WKWebView* _player;
    UIView* _bar;
    UIButton* _watch;
    UIButton* _back;
    CMMotionManager* _motion;
    BOOL _observing;
    BOOL _sendingHead;
    BOOL _sendingHand;
    BOOL _sendingPlace;
    BOOL _sendingJoints;
    // Goes up with each video, so a late answer about the last one is ignored.
    int _watchCount;

    // The site's latest picture, for Unity to copy, and whether it's new.
    NSMutableData* _picture;
    BOOL _pictureNew;
    BOOL _takingPicture;
    NSTimeInterval _pictureAt;
    NSTimeInterval _busyUntil;

    // The video's latest picture, in the window, and whether it's new.
    NSData* _videoPicture;
    BOOL _videoPictureNew;
    BOOL _videoUpright;
    // Or the film they come as.
    CardboardXRFilm* _film;
    dispatch_queue_t _filmQueue;
}

- (void)viewDidLoad
{
    [super viewDidLoad];
    // The player's page is black itself, except where it lets the camera's view under it through.
    self.view.backgroundColor = UIColor.clearColor;
}

// ---------- made once ----------

- (void)prepare
{
    [self preparePlayer];
    [self prepareBrowser];
}

// Under Unity's view: a web view has to be in a window to run and to be pictured.
- (void)hideWebView:(WKWebView*)view frame:(CGRect)frame
{
    [view removeFromSuperview];
    view.translatesAutoresizingMaskIntoConstraints = YES;
    view.autoresizingMask = UIViewAutoresizingNone;
    view.frame = frame;
    UIView* unity = UnityGetGLViewController().view;
    UIView* host = unity.window != nil ? (UIView*)unity.window : unity.superview;
    [host insertSubview:view atIndex:0];
}

- (void)preparePlayer
{
    WKWebViewConfiguration* configuration = [[WKWebViewConfiguration alloc] init];
    configuration.allowsInlineMediaPlayback = YES;
    // The video starts by itself, with sound.
    configuration.mediaTypesRequiringUserActionForPlayback = WKAudiovisualMediaTypeNone;
    CardboardXRMessageRelay* relay = [[CardboardXRMessageRelay alloc] init];
    relay.target = self;
    [configuration.userContentController addScriptMessageHandler:relay name:@"vr"];
    // The video's pictures come from YouTube's own frame inside the page (eyes.txt).
    CardboardXRReplyRelay* pictures = [[CardboardXRReplyRelay alloc] init];
    pictures.target = self;
    [configuration.userContentController addScriptMessageHandlerWithReply:pictures contentWorld:WKContentWorld.pageWorld name:@"vrPicture"];
    // The settings are JSON from YouTubeDemo, which is also JavaScript.
    NSString* setup = [NSString stringWithFormat:@"window.ytvrNative = %@;", self.settings];
    [configuration.userContentController addUserScript:[[WKUserScript alloc]
        initWithSource:setup injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:YES]];
    // In every frame: the one it's for is YouTube's, inside the page.
    [configuration.userContentController addUserScript:[[WKUserScript alloc]
        initWithSource:self.eyes injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:NO]];

    _player = [[WKWebView alloc] initWithFrame:CGRectZero configuration:configuration];
    _player.navigationDelegate = self;
    _player.opaque = NO;
    _player.backgroundColor = UIColor.clearColor;
    _player.scrollView.backgroundColor = UIColor.clearColor;
    _player.scrollView.scrollEnabled = NO;
    _player.scrollView.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;
    [self hideWebView:_player frame:UnityGetGLViewController().view.bounds];
    [self loadPlayerPage];
}

- (void)loadPlayerPage
{
    // YouTube's player wants to know which app it's in, as https://<app id> (error 153 otherwise).
    NSString* app = [NSBundle.mainBundle.bundleIdentifier lowercaseString];
    [_player loadHTMLString:self.page baseURL:[NSURL URLWithString:[@"https://" stringByAppendingString:app]]];
}

- (void)prepareBrowser
{
    WKWebViewConfiguration* configuration = [[WKWebViewConfiguration alloc] init];
    configuration.allowsInlineMediaPlayback = YES;
    configuration.mediaTypesRequiringUserActionForPlayback = WKAudiovisualMediaTypeAll;
    [configuration.userContentController addUserScript:[[WKUserScript alloc]
        initWithSource:self.site injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:YES]];
    _browser = [[WKWebView alloc] initWithFrame:CGRectZero configuration:configuration];
    _browser.UIDelegate = self;
    _browser.navigationDelegate = self;
    _browser.allowsBackForwardNavigationGestures = YES;
    [self hideBrowser];
    // YouTube's site changes page without loading one, which only the address shows.
    [_browser addObserver:self forKeyPath:@"URL" options:0 context:nil];
    _observing = YES;
    [self openSite:@"https://m.youtube.com/"];
}

- (void)hideBrowser
{
    [self hideWebView:_browser frame:CGRectMake(0, 0, k_SiteWidth, k_SiteHeight)];
}

- (void)shutdown
{
    [self close];
    if (_observing)
        [_browser removeObserver:self forKeyPath:@"URL"];
    _observing = NO;
    [_player.configuration.userContentController removeScriptMessageHandlerForName:@"vr"];
    [_player.configuration.userContentController removeScriptMessageHandlerForName:@"vrPicture" contentWorld:WKContentWorld.pageWorld];
    for (WKWebView* view in @[ _player, _browser ])
    {
        view.navigationDelegate = nil;
        view.UIDelegate = nil;
        [view stopLoading];
        [view removeFromSuperview];
    }
    _player = nil;
    _browser = nil;
}

// Neither plays nor draws while the app rests. The page with the video isn't hidden, which could make it pause by itself.
- (void)sleep:(BOOL)on
{
    if (_state == CardboardXRYouTubeWatching || _state == CardboardXRYouTubeBrowsing)
        return;
    [_player setAllMediaPlaybackSuspended:on completionHandler:nil];
    [_browser setAllMediaPlaybackSuspended:on || _state == CardboardXRYouTubeInWindow completionHandler:nil];
    _browser.hidden = on || _state == CardboardXRYouTubeInWindow;
}

// iOS stops a web view's process when memory runs short, which leaves it blank.
- (void)webViewWebContentProcessDidTerminate:(WKWebView*)webView
{
    if (webView == _browser)
    {
        [_browser reload];
        return;
    }
    [self loadPlayerPage];
    if (_state == CardboardXRYouTubeWatching || _state == CardboardXRYouTubeInWindow)
    {
        s_Problem = @"The phone ran short of memory and stopped the video. Try it again.";
        [self close];
    }
}

// ---------- shown over Unity, or not ----------

- (void)showOverUnity
{
    UIViewController* unity = UnityGetGLViewController();
    if (self.parentViewController != nil)
        return;
    [unity addChildViewController:self];
    self.view.frame = unity.view.bounds;
    self.view.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    [unity.view addSubview:self.view];
    [self didMoveToParentViewController:unity];
}

- (void)close
{
    if (_state == CardboardXRYouTubeClosed)
        return;
    _videoPicture = nil;
    _videoPictureNew = NO;
    [_film clear];
    _watchCount++;
    s_WantsCamera = NO;
    s_HasGaze = NO;
    _state = CardboardXRYouTubeClosed;
    [_motion stopDeviceMotionUpdates];
    _motion = nil;
    _sendingHead = NO;
    _sendingHand = NO;
    _sendingPlace = NO;
    _sendingJoints = NO;
    [_player evaluateJavaScript:@"window.nativeStart && stop(); 0" completionHandler:nil];
    [self hideWebView:_player frame:UnityGetGLViewController().view.bounds];
    [_bar removeFromSuperview];
    _bar = nil;
    [self hideBrowser];
    _browser.hidden = NO;
    [_browser setAllMediaPlaybackSuspended:NO completionHandler:nil];
    [self siteBusy];
    [self leaveUnity];
}

- (void)leaveUnity
{
    if (self.parentViewController == nil)
        return;
    [self willMoveToParentViewController:nil];
    [self.view removeFromSuperview];
    [self removeFromParentViewController];
}

// Touches the web views leave alone would otherwise go on to Unity, which would take them as clicks.
- (void)touchesBegan:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesMoved:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesEnded:(NSSet*)touches withEvent:(UIEvent*)event {}
- (void)touchesCancelled:(NSSet*)touches withEvent:(UIEvent*)event {}

// ---------- the site ----------

- (void)openSite:(NSString*)address
{
    NSURL* url = [NSURL URLWithString:address];
    if (url == nil)
        return;
    [_browser loadRequest:[NSURLRequest requestWithURL:url]];
    [self siteBusy];
}

- (void)siteBusy
{
    _busyUntil = NSProcessInfo.processInfo.systemUptime + k_BusySeconds;
}

// The id of the video whose page the site is on, or nil.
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

- (void)observeValueForKeyPath:(NSString*)keyPath ofObject:(id)object change:(NSDictionary*)change context:(void*)context
{
    [self siteBusy];
    NSString* video = [self videoId];
    _watch.enabled = video != nil;
    _back.enabled = _browser.canGoBack;
    // By touch, the user says when. In the room, opening a video's page is choosing it, and the site
    // goes back to the list it was picked from.
    if (video == nil || _state == CardboardXRYouTubeBrowsing || s_Picked != nil)
        return;
    // Said with it, so that the window has a Short's shape at once.
    s_Picked = [_browser.URL.path hasPrefix:@"/shorts/"] ? [video stringByAppendingString:@"/short"] : video;
    __weak CardboardXRYouTubeController* weakSelf = self;
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(0.5 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil && [me videoId] != nil && me->_browser.canGoBack)
            [me->_browser goBack];
    });
}

// Links that ask for a new window open in this one.
- (WKWebView*)webView:(WKWebView*)webView createWebViewWithConfiguration:(WKWebViewConfiguration*)configuration
    forNavigationAction:(WKNavigationAction*)navigationAction windowFeatures:(WKWindowFeatures*)windowFeatures
{
    if (webView == _browser)
        [_browser loadRequest:navigationAction.request];
    return nil;
}

- (void)tapSiteAcross:(float)across down:(float)down
{
    [self pressSite:[NSString stringWithFormat:@"window.ytvrTap ? ytvrTap(%.4f, %.4f) : ''", across, down]];
}

// Presses the link a game controller has stepped to.
- (void)pressSiteChoice
{
    [self pressSite:@"window.ytvrPress ? ytvrPress() : ''"];
}

- (void)stepSite:(int)right down:(int)down
{
    [self siteBusy];
    [_browser evaluateJavaScript:[NSString stringWithFormat:@"window.ytvrStep ? ytvrStep(%d, %d) : 'edge'", right, down]
               completionHandler:^(id result, NSError* error) {
        if (error != nil || ([result isKindOfClass:[NSString class]] && [result isEqualToString:@"edge"]))
            s_SiteEdge = YES;
    }];
}

- (void)pressSite:(NSString*)script
{
    [self siteBusy];
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_browser evaluateJavaScript:script completionHandler:^(id result, NSError* error) {
        [weakSelf heardTyping:result];
        // The site's search button only opens its text field a moment later.
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(0.4 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
            [weakSelf askTyping];
        });
    }];
}

- (void)askTyping
{
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_browser evaluateJavaScript:@"window.ytvrTyping ? ytvrTyping() : ''" completionHandler:^(id result, NSError* error) {
        [weakSelf heardTyping:result];
    }];
}

// Only on YouTube itself: what's typed is searched for there, so it's no use on a sign-in page.
- (void)heardTyping:(id)result
{
    if ([result isKindOfClass:[NSString class]] && [result isEqualToString:@"type"] && [_browser.URL.host hasSuffix:@"youtube.com"])
        s_Typing = YES;
}

- (void)scrollSite:(float)share smooth:(BOOL)smooth
{
    [self siteBusy];
    [_browser evaluateJavaScript:[NSString stringWithFormat:@"window.ytvrScroll && ytvrScroll(%.4f, %d); 0", share, smooth ? 1 : 0]
               completionHandler:nil];
}

- (void)siteBack
{
    [self siteBusy];
    if (_browser.canGoBack)
        [_browser goBack];
}

// Copies the site's latest picture if it's new, and starts the next when it's time. 32-bit RGBA, top row first.
- (BOOL)copyPicture:(void*)into capacity:(int)capacity
{
    if (_browser == nil || _state != CardboardXRYouTubeClosed)
        return NO;
    NSTimeInterval now = NSProcessInfo.processInfo.systemUptime;
    NSTimeInterval interval = now < _busyUntil || _browser.isLoading ? k_BusyInterval : k_IdleInterval;
    if (!_takingPicture && now - _pictureAt >= interval)
        [self takePicture];
    const NSUInteger size = (NSUInteger)k_PictureWidth * k_PictureHeight * 4;
    if (!_pictureNew || _picture.length != size || capacity < (int)size)
        return NO;
    memcpy(into, _picture.bytes, size);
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
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_browser takeSnapshotWithConfiguration:configuration completionHandler:^(UIImage* image, NSError* error) {
        CGImageRef source = image.CGImage;
        if (source == nullptr)
        {
            CardboardXRYouTubeController* me = weakSelf;
            if (me != nil)
                me->_takingPicture = NO;
            return;
        }
        // Unpacked away from the main thread, which draws the room. The block keeps image, and so source.
        dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
            NSMutableData* pixels = PixelsFrom(image.CGImage, k_PictureWidth, k_PictureHeight);
            dispatch_async(dispatch_get_main_queue(), ^{
                CardboardXRYouTubeController* me = weakSelf;
                if (me == nil)
                    return;
                me->_takingPicture = NO;
                if (pixels == nil)
                    return;
                me->_picture = pixels;
                me->_pictureNew = YES;
            });
        });
    }];
}

// ---------- the site by touch, with the phone in the hand ----------

- (void)browse
{
    if (_state != CardboardXRYouTubeClosed)
        return;
    _state = CardboardXRYouTubeBrowsing;
    [self showOverUnity];
    self.view.backgroundColor = UIColor.blackColor;

    UIButton* leave = [self buttonWithTitle:@"Close" action:@selector(close)];
    _back = [self buttonWithTitle:@"Back" action:@selector(siteBack)];
    _watch = [self buttonWithTitle:@"Watch in VR" action:@selector(watchChosen)];
    UIView* space = [[UIView alloc] init];
    [space setContentHuggingPriority:1 forAxis:UILayoutConstraintAxisHorizontal];
    UIStackView* bar = [[UIStackView alloc] initWithArrangedSubviews:@[ leave, _back, space, _watch ]];
    bar.axis = UILayoutConstraintAxisHorizontal;
    bar.spacing = 20;
    bar.translatesAutoresizingMaskIntoConstraints = NO;
    _bar = bar;

    [_browser removeFromSuperview];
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
    _watch.enabled = [self videoId] != nil;
    _back.enabled = _browser.canGoBack;
}

- (UIButton*)buttonWithTitle:(NSString*)title action:(SEL)action
{
    UIButton* button = [UIButton buttonWithType:UIButtonTypeSystem];
    [button setTitle:title forState:UIControlStateNormal];
    button.titleLabel.font = [UIFont systemFontOfSize:18 weight:UIFontWeightSemibold];
    [button addTarget:self action:action forControlEvents:UIControlEventTouchUpInside];
    return button;
}

- (void)watchChosen
{
    [self watchVideo:[self videoId]];
}

// ---------- the player ----------

// In the app's window: the player is only heard, and its pictures are Unity's to show.
- (void)watchVideo:(NSString*)video
{
    // Only what an id can hold, since it goes into a script.
    if (video == nil || [video rangeOfString:@"^[A-Za-z0-9_-]{11}$" options:NSRegularExpressionSearch].location == NSNotFound ||
        _state == CardboardXRYouTubeWatching || _state == CardboardXRYouTubeInWindow)
        return;
    // From the site by touch.
    if (_state == CardboardXRYouTubeBrowsing)
    {
        [_bar removeFromSuperview];
        _bar = nil;
        [self hideBrowser];
        [self leaveUnity];
    }
    _state = CardboardXRYouTubeInWindow;
    // The site isn't seen while a video plays: all of the phone is the video's.
    [_browser setAllMediaPlaybackSuspended:YES completionHandler:nil];
    _browser.hidden = YES;
    s_WantsCamera = NO;
    s_HasGaze = NO;
    memset(s_Status, 0, sizeof(s_Status));
    [self hideWebView:_player frame:CGRectMake(0, 0, k_PlayerWidth, k_PlayerHeight)];
    [self startVideo:video count:++_watchCount tries:0];
}

// The same video, drawn by the player itself for both eyes, over Unity: Theatre.
- (void)coverUnity
{
    if (_state != CardboardXRYouTubeInWindow)
        return;
    _state = CardboardXRYouTubeWatching;
    _videoPicture = nil;
    _videoPictureNew = NO;
    [_film clear];
    self.view.backgroundColor = UIColor.clearColor;
    [self showOverUnity];
    [_player removeFromSuperview];
    _player.frame = self.view.bounds;
    _player.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    [self.view addSubview:_player];
    [self startHead];
    [_player evaluateJavaScript:[NSString stringWithFormat:@"window.nativeCover && nativeCover(%@); 0", self.settings] completionHandler:nil];
}

// A piece of the film: the next ones need it, so they're read in the order they come. Away from the main thread, which draws the room.
- (void)readFilm:(NSDictionary*)piece replyHandler:(void (^)(id, NSString*))replyHandler
{
    if (_film == nil)
    {
        _film = [[CardboardXRFilm alloc] init];
        _filmQueue = dispatch_queue_create("cardboardxr.film", dispatch_queue_attr_make_with_qos_class(DISPATCH_QUEUE_SERIAL, QOS_CLASS_USER_INITIATED, 0));
    }
    CardboardXRFilm* film = _film;
    dispatch_async(_filmQueue, ^{
        BOOL read = [film read:piece];
        dispatch_async(dispatch_get_main_queue(), ^{ replyHandler(read ? @1 : @2, nil); });
    });
}

// A picture of the video as a JPEG in base 64, and how the player is sent on for the next one.
- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
                 replyHandler:(void (^)(id, NSString*))replyHandler
{
    if (_state == CardboardXRYouTubeInWindow && [message.body isKindOfClass:[NSDictionary class]])
    {
        [self readFilm:message.body replyHandler:replyHandler];
        return;
    }
    NSString* text = message.body;
    if (_state != CardboardXRYouTubeInWindow || ![text isKindOfClass:[NSString class]])
    {
        replyHandler(@0, nil);
        return;
    }
    int count = _watchCount;
    __weak CardboardXRYouTubeController* weakSelf = self;
    // Unpacked away from the main thread, which draws the room.
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
        NSData* jpeg = [[NSData alloc] initWithBase64EncodedString:text options:0];
        NSMutableData* pixels = nil;
        BOOL upright = NO;
        if (jpeg != nil)
        {
            CGImageSourceRef source = CGImageSourceCreateWithData((__bridge CFDataRef)jpeg, nullptr);
            CGImageRef image = source == nullptr ? nullptr : CGImageSourceCreateImageAtIndex(source, 0, nullptr);
            // An upright one is as many pixels, on its side.
            upright = image != nullptr && CGImageGetHeight(image) > CGImageGetWidth(image);
            pixels = upright ? PixelsFrom(image, k_VideoHeight, k_VideoWidth) : PixelsFrom(image, k_VideoWidth, k_VideoHeight);
            CGImageRelease(image);
            if (source != nullptr)
                CFRelease(source);
        }
        dispatch_async(dispatch_get_main_queue(), ^{
            CardboardXRYouTubeController* me = weakSelf;
            if (me != nil && pixels != nil && me->_state == CardboardXRYouTubeInWindow && me->_watchCount == count)
            {
                me->_videoPicture = pixels;
                me->_videoPictureNew = YES;
                me->_videoUpright = upright;
            }
            replyHandler(pixels == nil ? @0 : @1, nil);
        });
    });
}

// 0 without a new one, 1 for one lying down and 2 for an upright one, whose width and height are the other way around.
- (int)copyVideo:(void*)into capacity:(int)capacity
{
    if (_state == CardboardXRYouTubeInWindow && _film != nil)
    {
        int got = [_film copyInto:into capacity:capacity];
        if (got != 0)
        {
            // A single one from before the film was ready is older.
            _videoPictureNew = NO;
            return got;
        }
    }
    if (!_videoPictureNew || capacity < (int)_videoPicture.length)
        return 0;
    memcpy(into, _videoPicture.bytes, _videoPicture.length);
    _videoPictureNew = NO;
    return _videoUpright ? 2 : 1;
}

- (void)seek:(float)share
{
    if (_state == CardboardXRYouTubeInWindow)
        [_player evaluateJavaScript:[NSString stringWithFormat:@"window.nativeSeek && nativeSeek(%.4f); 0", share] completionHandler:nil];
}

// The page may still be loading if a video is chosen at once.
- (void)startVideo:(NSString*)video count:(int)count tries:(int)tries
{
    NSString* script = [NSString stringWithFormat:@"window.nativeStart ? (nativeStart('%@', %@), 1) : 0", video, self.settings];
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_player evaluateJavaScript:script completionHandler:^(id result, NSError* error) {
        CardboardXRYouTubeController* me = weakSelf;
        if (me == nil || me->_watchCount != count)
            return;
        if (error == nil && [result isKindOfClass:[NSNumber class]] && [result intValue] == 1)
            return;
        if (tries >= 50)
        {
            s_Problem = @"YouTube's player didn't open. Check your connection and try again.";
            [me close];
            return;
        }
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(0.1 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
            CardboardXRYouTubeController* later = weakSelf;
            if (later != nil && later->_watchCount == count)
                [later startVideo:video count:count tries:tries + 1];
        });
    }];
}

- (void)startHead
{
    _motion = [[CMMotionManager alloc] init];
    _motion.deviceMotionUpdateInterval = 1.0 / 100.0;
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_motion startDeviceMotionUpdatesUsingReferenceFrame:CMAttitudeReferenceFrameXArbitraryZVertical
                                                 toQueue:NSOperationQueue.mainQueue
                                             withHandler:^(CMDeviceMotion* motion, NSError* error) {
        // Those that waited while the main thread was busy come all at once: only the newest is any use.
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil && motion != nil)
            [me sendHead:me->_motion.deviceMotion ?: motion];
    }];
}

- (void)sendHead:(CMDeviceMotion*)motion
{
    // One at a time: a late rotation is worse than a skipped one.
    if (_state != CardboardXRYouTubeWatching || _sendingHead)
        return;
    _sendingHead = YES;
    // Core Motion's matrix turns the room into the phone's axes; the page wants the other way.
    CMRotationMatrix r = motion.attitude.rotationMatrix;
    CMRotationRate turning = motion.rotationRate;
    int angle = self.view.window.windowScene.interfaceOrientation == UIInterfaceOrientationLandscapeLeft ? -90 : 90;
    NSString* script = [NSString stringWithFormat:
        @"window.nativeHead && nativeHead([%.5f,%.5f,%.5f,%.5f,%.5f,%.5f,%.5f,%.5f,%.5f],%d,[%.4f,%.4f,%.4f],%.4f); 0",
        r.m11, r.m21, r.m31, r.m12, r.m22, r.m32, r.m13, r.m23, r.m33, angle, turning.x, turning.y, turning.z, motion.timestamp];
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_player evaluateJavaScript:script completionHandler:^(id result, NSError* error) {
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil)
            me->_sendingHead = NO;
    }];
}

// Where the thumb's and index finger's tips meet, from the head, in meters (right, up, ahead), and whether they
// pinch; or null where there are no joints, and then whether a hand is seen at all.
- (void)sendHand:(const float*)fingers pinching:(BOOL)pinching
{
    if (_state != CardboardXRYouTubeWatching || (_sendingHand && fingers != nullptr))
        return;
    NSString* at = fingers == nullptr ? @"null" : [NSString stringWithFormat:@"[%.4f,%.4f,%.4f]", fingers[0], fingers[1], fingers[2]];
    NSString* script = [NSString stringWithFormat:@"window.nativeHand && nativeHand(%@,%d); 0", at, pinching ? 1 : 0];
    _sendingHand = YES;
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_player evaluateJavaScript:script completionHandler:^(id result, NSError* error) {
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil)
            me->_sendingHand = NO;
    }];
}

// The hand's joints from the eyes, three numbers each (right, up and ahead, in meters), or none. One at a time, as they come for every frame.
- (void)sendJoints:(const float*)joints count:(int)count pinching:(BOOL)pinching
{
    if (_state != CardboardXRYouTubeWatching || (_sendingJoints && count > 0))
        return;
    NSMutableString* list = [NSMutableString stringWithCapacity:512];
    for (int i = 0; i < count * 3; i++)
        [list appendFormat:i == 0 ? @"%.3f" : @",%.3f", joints[i]];
    _sendingJoints = YES;
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_player evaluateJavaScript:[NSString stringWithFormat:@"window.nativeJoints && nativeJoints([%@],%d); 0", list, pinching ? 1 : 0]
        completionHandler:^(id result, NSError* error) {
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil)
            me->_sendingJoints = NO;
    }];
}

// Where the head is in Unity's world, in the page's axes (right, up and back, in meters), which way it faces
// (radians to the left), a number that changes when that world is turned or moved, and when it was
// there, in seconds on Unity's clock.
- (void)sendPlace:(const float*)place era:(int)era seconds:(double)seconds
{
    if (_state != CardboardXRYouTubeWatching || _sendingPlace)
        return;
    _sendingPlace = YES;
    NSString* script = [NSString stringWithFormat:@"window.nativePlace && nativePlace(%.4f,%.4f,%.4f,%.5f,%d,%.4f); 0",
        place[0], place[1], place[2], place[3], era, seconds];
    __weak CardboardXRYouTubeController* weakSelf = self;
    [_player evaluateJavaScript:script completionHandler:^(id result, NSError* error) {
        CardboardXRYouTubeController* me = weakSelf;
        if (me != nil)
            me->_sendingPlace = NO;
    }];
}

// The player's screen: its middle in meters, heading and tilt in radians, and size in degrees, in the app's world.
- (void)sendScreen:(const float*)at
{
    if (_state != CardboardXRYouTubeWatching)
        return;
    [_player evaluateJavaScript:[NSString stringWithFormat:@"window.nativeScreen && nativeScreen(%.4f,%.4f,%.4f,%.5f,%.5f,%.3f); 0",
        at[0], at[1], at[2], at[3], at[4], at[5]] completionHandler:nil];
}

- (void)sendPinch
{
    if (_state == CardboardXRYouTubeWatching)
        [_player evaluateJavaScript:@"window.nativePinch && nativePinch(); 0" completionHandler:nil];
}

// A game controller's button, by the name player.html knows it by.
- (void)sendButton:(NSString*)name
{
    if (_state == CardboardXRYouTubeWatching || _state == CardboardXRYouTubeInWindow)
        [_player evaluateJavaScript:[NSString stringWithFormat:@"window.nativeButton && nativeButton('%@'); 0", name] completionHandler:nil];
}

- (void)sendCamera:(int)state
{
    if (_state == CardboardXRYouTubeWatching)
        [_player evaluateJavaScript:[NSString stringWithFormat:@"window.nativeCamera && nativeCamera(%d); 0", state] completionHandler:nil];
}

// The page says what's playing, something for the log, or that it's done: the user's Exit, or a video
// that won't play. The last two go back to the demo's own panel.
- (void)userContentController:(WKUserContentController*)controller didReceiveScriptMessage:(WKScriptMessage*)message
{
    if (![message.body isKindOfClass:[NSDictionary class]])
        return;
    NSString* note = message.body[@"note"];
    if ([note isKindOfClass:[NSString class]])
    {
        s_Note = note;
        return;
    }
    if (_state != CardboardXRYouTubeWatching && _state != CardboardXRYouTubeInWindow)
        return;
    NSArray* status = message.body[@"status"];
    if ([status isKindOfClass:[NSArray class]] && status.count == 4)
    {
        for (int i = 0; i < 4; i++)
            s_Status[i] = [status[i] isKindOfClass:[NSNumber class]] ? [status[i] floatValue] : 0;
        return;
    }
    NSNumber* camera = message.body[@"camera"];
    if ([camera isKindOfClass:[NSNumber class]])
    {
        s_WantsCamera = [camera intValue] != 0;
        return;
    }
    NSNumber* gaze = message.body[@"gaze"];
    if ([gaze isKindOfClass:[NSNumber class]])
    {
        s_HasGaze = [gaze intValue] != 0;
        return;
    }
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

@end

// ---------- speech ----------

typedef NS_ENUM(int, CardboardXRVoiceState)
{
    CardboardXRVoiceOff = 0,
    CardboardXRVoiceListening = 1,
    CardboardXRVoiceDone = 2,
    CardboardXRVoiceFailed = 3,
};

// Turns one spoken phrase into text, ending by itself after a silence. On the phone alone where iOS can.
@interface CardboardXRVoice : NSObject
@property(nonatomic, readonly) CardboardXRVoiceState state;
// What's been heard, or why it failed.
@property(nonatomic, readonly, copy) NSString* text;
- (void)start;
- (void)stop;
@end

static CardboardXRVoice* s_Voice = nil;

@implementation CardboardXRVoice
{
    SFSpeechRecognizer* _recognizer;
    SFSpeechAudioBufferRecognitionRequest* _request;
    SFSpeechRecognitionTask* _task;
    AVAudioEngine* _engine;
    NSTimer* _timer;
    // Goes up with each start and stop, so late answers are ignored.
    int _count;
    AVAudioSessionCategory _category;
    AVAudioSessionMode _mode;
    AVAudioSessionCategoryOptions _options;
}

- (void)start
{
    [self stop];
    int count = ++_count;
    _text = @"";
    _state = CardboardXRVoiceListening;
    [SFSpeechRecognizer requestAuthorization:^(SFSpeechRecognizerAuthorizationStatus status) {
        [AVAudioSession.sharedInstance requestRecordPermission:^(BOOL granted) {
            dispatch_async(dispatch_get_main_queue(), ^{
                if (count != self->_count)
                    return;
                if (status != SFSpeechRecognizerAuthorizationStatusAuthorized || !granted)
                    [self fail:@"To search by voice, allow the microphone and speech recognition for this app in iPhone Settings."];
                else
                    [self listen:count];
            });
        }];
    }];
}

- (void)listen:(int)count
{
    _recognizer = [[SFSpeechRecognizer alloc] init];
    if (_recognizer == nil || !_recognizer.isAvailable)
    {
        [self fail:@"Speech recognition isn't available right now. Use the keyboard instead."];
        return;
    }
    AVAudioSession* session = AVAudioSession.sharedInstance;
    _category = session.category;
    _mode = session.mode;
    _options = session.categoryOptions;
    NSError* error = nil;
    [session setCategory:AVAudioSessionCategoryPlayAndRecord
                    mode:AVAudioSessionModeDefault
                 options:AVAudioSessionCategoryOptionDefaultToSpeaker | AVAudioSessionCategoryOptionAllowBluetoothA2DP
                   error:&error];
    if (error == nil)
        [session setActive:YES error:&error];
    _engine = [[AVAudioEngine alloc] init];
    AVAudioInputNode* input = _engine.inputNode;
    AVAudioFormat* format = [input outputFormatForBus:0];
    // A format without a rate or channels makes installing the tap throw.
    if (error != nil || format.sampleRate <= 0 || format.channelCount == 0)
    {
        [self fail:@"The microphone couldn't be used. Use the keyboard instead."];
        return;
    }

    _request = [[SFSpeechAudioBufferRecognitionRequest alloc] init];
    _request.shouldReportPartialResults = YES;
    _request.taskHint = SFSpeechRecognitionTaskHintSearch;
    if (_recognizer.supportsOnDeviceRecognition)
        _request.requiresOnDeviceRecognition = YES;
    SFSpeechAudioBufferRecognitionRequest* request = _request;
    // On the audio thread.
    [input installTapOnBus:0 bufferSize:1024 format:format block:^(AVAudioPCMBuffer* buffer, AVAudioTime* when) {
        [request appendAudioPCMBuffer:buffer];
    }];
    [_engine prepare];
    if (![_engine startAndReturnError:&error])
    {
        [self fail:@"The microphone couldn't be used. Use the keyboard instead."];
        return;
    }
    __weak CardboardXRVoice* weakSelf = self;
    _task = [_recognizer recognitionTaskWithRequest:_request resultHandler:^(SFSpeechRecognitionResult* result, NSError* problem) {
        NSString* heard = result.bestTranscription.formattedString;
        BOOL ended = result.isFinal || problem != nil;
        dispatch_async(dispatch_get_main_queue(), ^{
            [weakSelf heard:heard ended:ended count:count];
        });
    }];
    // Longer to begin than between words.
    [self finishAfter:6];
}

- (void)heard:(NSString*)heard ended:(BOOL)ended count:(int)count
{
    if (count != _count || _state != CardboardXRVoiceListening)
        return;
    if (heard.length > 0 && ![heard isEqualToString:_text])
    {
        _text = [heard copy];
        [self finishAfter:1.3];
    }
    if (ended)
        [self finish];
}

- (void)finishAfter:(NSTimeInterval)seconds
{
    [_timer invalidate];
    __weak CardboardXRVoice* weakSelf = self;
    _timer = [NSTimer scheduledTimerWithTimeInterval:seconds repeats:NO block:^(NSTimer* timer) {
        [weakSelf finish];
    }];
}

- (void)finish
{
    if (_state != CardboardXRVoiceListening)
        return;
    if (_text.length == 0)
    {
        [self fail:@"I didn't hear anything. Try again, or use the keyboard."];
        return;
    }
    [self letGo];
    _state = CardboardXRVoiceDone;
}

- (void)fail:(NSString*)why
{
    [self letGo];
    _text = [why copy];
    _state = CardboardXRVoiceFailed;
}

- (void)stop
{
    [self letGo];
    _state = CardboardXRVoiceOff;
}

// Lets go of the microphone and puts the sound back as it was, for the video.
- (void)letGo
{
    _count++;
    [_timer invalidate];
    _timer = nil;
    [_task cancel];
    _task = nil;
    [_request endAudio];
    _request = nil;
    _recognizer = nil;
    if (_engine != nil)
    {
        [_engine.inputNode removeTapOnBus:0];
        [_engine stop];
        _engine = nil;
    }
    if (_category != nil)
    {
        [AVAudioSession.sharedInstance setCategory:_category mode:_mode options:_options error:nil];
        [AVAudioSession.sharedInstance setActive:YES error:nil];
        _category = nil;
    }
}

@end

// ---------- for YouTubeDemo.cs ----------

static NSString* TextFrom(const char* text)
{
    NSString* string = text == nullptr ? nil : [NSString stringWithUTF8String:text];
    return string == nil ? @"" : string;
}

// Unity frees what it's given with free().
static char* TextFor(NSString* text)
{
    return strdup(text == nil ? "" : text.UTF8String);
}

// Hands over a waiting message once.
static char* Take(NSString* __strong* text)
{
    char* taken = TextFor(*text);
    *text = nil;
    return taken;
}

// Gets both web views ready. page, eyes and site are player.html, eyes.txt and site.txt; settings is JSON.
extern "C" void CardboardXR_YouTubePrepare(const char* page, const char* eyes, const char* site, const char* settings)
{
    if (s_Controller != nil)
        return;
    s_Problem = s_Playing = s_Note = s_Picked = nil;
    s_Typing = NO;
    s_Controller = [[CardboardXRYouTubeController alloc] init];
    s_Controller.page = TextFrom(page);
    s_Controller.eyes = TextFrom(eyes);
    s_Controller.site = TextFrom(site);
    s_Controller.settings = TextFrom(settings);
    [s_Controller prepare];
}

extern "C" void CardboardXR_YouTubeShutdown()
{
    [s_Voice stop];
    s_Voice = nil;
    [s_Controller shutdown];
    s_Controller = nil;
}

extern "C" void CardboardXR_YouTubeSleep(int on) { [s_Controller sleep:on != 0]; }

// Plays the video with this id in the app's window, with the settings as they are now.
extern "C" void CardboardXR_YouTubeWatch(const char* video, const char* settings)
{
    s_Controller.settings = TextFrom(settings);
    [s_Controller watchVideo:TextFrom(video)];
}

// The site by touch. Watch in VR there uses these settings.
extern "C" void CardboardXR_YouTubeBrowse(const char* settings)
{
    s_Controller.settings = TextFrom(settings);
    [s_Controller browse];
}

// Theatre: the video that plays in the window goes on over all of the view. Settings as they are now.
extern "C" void CardboardXR_YouTubeCover(const char* settings)
{
    s_Controller.settings = TextFrom(settings);
    [s_Controller coverUnity];
}

// Ends the video.
extern "C" void CardboardXR_YouTubeClose()
{
    [s_Controller close];
}

// To this share of the video, from 0 to 1.
extern "C" void CardboardXR_YouTubeSeek(float share)
{
    [s_Controller seek:share];
}

// Four numbers, as s_Status has them.
extern "C" void CardboardXR_YouTubeStatus(float* into)
{
    memcpy(into, s_Status, sizeof(s_Status));
}

// Copies the video's picture (1280 by 720, RGBA, top row first) into pixels if there's a new one: 1, or 2 for an upright one, whose width and height are the other way around, or 0.
extern "C" int CardboardXR_YouTubeVideoPicture(unsigned char* pixels, int capacity)
{
    return [s_Controller copyVideo:pixels capacity:capacity];
}

// 0 closed, 1 on YouTube's site by touch, 2 in Theatre, 3 in the app's window.
extern "C" int CardboardXR_YouTubeState()
{
    return s_Controller == nil ? 0 : (int)s_Controller.state;
}

extern "C" void CardboardXR_YouTubeHand(const float* fingers, int pinching)
{
    [s_Controller sendHand:fingers pinching:pinching != 0];
}

// count joints, as sendJoints has them.
extern "C" void CardboardXR_YouTubeJoints(const float* joints, int count, int pinching)
{
    [s_Controller sendJoints:joints count:count pinching:pinching != 0];
}

// Four numbers, as sendPlace has them.
extern "C" void CardboardXR_YouTubePlace(const float* place, int era, double seconds)
{
    [s_Controller sendPlace:place era:era seconds:seconds];
}

// Six numbers, as sendScreen has them.
extern "C" void CardboardXR_YouTubeScreen(const float* at)
{
    [s_Controller sendScreen:at];
}

extern "C" void CardboardXR_YouTubePinch()
{
    [s_Controller sendPinch];
}

// name is one of ControllerAction's (ControllerInput.cs).
extern "C" void CardboardXR_YouTubeButton(const char* name)
{
    [s_Controller sendButton:TextFrom(name)];
}

// Whether the player wants the camera's view behind it.
extern "C" int CardboardXR_YouTubeWantsCamera()
{
    return s_WantsCamera ? 1 : 0;
}

// Whether the video, its buttons or its lists are where the head points, rather than what's around them.
extern "C" int CardboardXR_YouTubeHasGaze()
{
    return s_HasGaze ? 1 : 0;
}

// Tells the player about that view: 1 once it's drawn, -1 if it can't be.
extern "C" void CardboardXR_YouTubeCamera(int state)
{
    [s_Controller sendCamera:state];
}

// Each of these is given once, or empty: why the last video wouldn't play; the video that started, its
// 11-character id and then its title; a line for the log; the id of the video picked on the site.
extern "C" char* CardboardXR_YouTubeTakeProblem() { return Take(&s_Problem); }
extern "C" char* CardboardXR_YouTubeTakePlaying() { return Take(&s_Playing); }
extern "C" char* CardboardXR_YouTubeTakeNote() { return Take(&s_Note); }
extern "C" char* CardboardXR_YouTubeTakePicked() { return Take(&s_Picked); }

// Whether a text field on the site was pressed since the last call.
extern "C" int CardboardXR_YouTubeTakeTyping()
{
    BOOL typing = s_Typing;
    s_Typing = NO;
    return typing ? 1 : 0;
}

extern "C" void CardboardXR_YouTubeSiteOpen(const char* address)
{
    [s_Controller openSite:TextFrom(address)];
}

// Presses the site at a point, as shares of its picture from the top left.
extern "C" void CardboardXR_YouTubeSiteTap(float across, float down)
{
    [s_Controller tapSiteAcross:across down:down];
}

// Scrolls the site down by a share of its height.
extern "C" void CardboardXR_YouTubeSiteScroll(float share, int smooth)
{
    [s_Controller scrollSite:share smooth:smooth != 0];
}

// To the next link that way for a game controller; 0 and 0 lets go of it.
extern "C" void CardboardXR_YouTubeSiteStep(int right, int down)
{
    [s_Controller stepSite:right down:down];
}

extern "C" void CardboardXR_YouTubeSitePress()
{
    [s_Controller pressSiteChoice];
}

// Whether a step had nowhere to go on the site, once.
extern "C" int CardboardXR_YouTubeTakeSiteEdge()
{
    BOOL edge = s_SiteEdge;
    s_SiteEdge = NO;
    return edge ? 1 : 0;
}

extern "C" void CardboardXR_YouTubeSiteBack()
{
    [s_Controller siteBack];
}

// Copies the site's picture (1280 by 742, RGBA, top row first) into pixels if there's a new one: 1, or 0.
extern "C" int CardboardXR_YouTubeSitePicture(unsigned char* pixels, int capacity)
{
    return [s_Controller copyPicture:pixels capacity:capacity] ? 1 : 0;
}

extern "C" void CardboardXR_VoiceStart()
{
    if (s_Voice == nil)
        s_Voice = [[CardboardXRVoice alloc] init];
    [s_Voice start];
}

extern "C" void CardboardXR_VoiceStop()
{
    [s_Voice stop];
}

// 0 off, 1 listening, 2 done, 3 failed.
extern "C" int CardboardXR_VoiceState()
{
    return s_Voice == nil ? 0 : (int)s_Voice.state;
}

// What's been heard so far, or why it failed.
extern "C" char* CardboardXR_VoiceText()
{
    return TextFor(s_Voice.text);
}
