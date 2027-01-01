// SPDX-License-Identifier: GPL-3.0-or-later
// Finds the gaming PC, pairs with it and asks what it can start, over Sunshine's own web requests. The steps of pairing and their cryptography are moonlight-common-c's (LiNextPairingStep); this
// carries its requests, shows its PIN and keeps the keys in the iOS Keychain. Nothing here writes a key, a PIN or an address to the log.

#import <Foundation/Foundation.h>
#import <Security/Security.h>
#import <UIKit/UIKit.h>
#include <arpa/inet.h>
#include <errno.h>
#include <ifaddrs.h>
#include <net/if.h>
#include <netdb.h>
#include <openssl/evp.h>
#include <openssl/pem.h>
#include <openssl/x509.h>
#include <os/lock.h>
#include <poll.h>
#include <fcntl.h>
#include <stdatomic.h>
#include <sys/socket.h>
#include <time.h>
#include <unistd.h>
#include "Limelight.h"
#include "cardboard_steam.h"
#include "stream.h"

static const int k_HttpsPort = 47984;
static const NSTimeInterval k_Timeout = 6;
// How long the PIN may take to be typed in on the PC.
static const NSTimeInterval k_PinTimeout = 600;
static const NSUInteger k_MostBytes = 4 << 20;

// ---- What the app reads

static os_unfair_lock s_Lock = OS_UNFAIR_LOCK_INIT;
static int s_State;
static int s_Problem;
static int s_Detail;
static int s_Delay;
static int s_Worst;
static int s_Video;
static NSString* s_Pin;
static NSString* s_Name;
static NSString* s_Apps;
static NSString* s_Host;
static int s_Port;
static NSURLSessionTask* s_Task;
// What the PC said about itself, which the stream needs again.
static int s_Https;
static NSString* s_Version;
static NSString* s_Gfe;
static int s_Stream;
static int s_StreamProblem;
static int s_StreamDetail;
// Goes up with everything that's asked for; what's still being done for an earlier one stops.
static atomic_int s_Turn;

static bool IsCurrent(int turn) { return atomic_load(&s_Turn) == turn; }

static void Tell(int turn, int state, int problem, int detail)
{
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn))
    {
        s_State = state;
        s_Problem = problem;
        s_Detail = detail;
        if (state != STEAM_PAIRING)
            s_Pin = nil;
    }
    os_unfair_lock_unlock(&s_Lock);
}

static dispatch_queue_t Queue(void)
{
    static dispatch_queue_t queue;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ queue = dispatch_queue_create("com.cardboardxr.steam", dispatch_queue_attr_make_with_qos_class(DISPATCH_QUEUE_SERIAL, QOS_CLASS_USER_INITIATED, 0)); });
    return queue;
}

// Ends what's going on and gives the number of the next.
static int NextTurn(int state)
{
    os_unfair_lock_lock(&s_Lock);
    int turn = atomic_fetch_add(&s_Turn, 1) + 1;
    s_State = state;
    s_Problem = STEAM_FINE;
    s_Detail = s_Delay = s_Worst = 0;
    s_Stream = STEAM_STREAM_OFF;
    s_StreamProblem = s_StreamDetail = 0;
    s_Pin = nil;
    NSURLSessionTask* task = s_Task;
    s_Task = nil;
    os_unfair_lock_unlock(&s_Lock);
    [task cancel];
    SteamStreamInterrupt();
    // Whatever was streaming ends before anything else is done.
    dispatch_async(Queue(), ^{ SteamStreamStop(); });
    return turn;
}

// ---- The phone's network

static void EachAddress(void (^see)(const char* name, const struct sockaddr* address))
{
    struct ifaddrs* all = NULL;
    if (getifaddrs(&all) != 0)
        return;
    for (struct ifaddrs* one = all; one != NULL; one = one->ifa_next)
        if (one->ifa_addr != NULL && (one->ifa_flags & IFF_UP) != 0 && (one->ifa_flags & IFF_LOOPBACK) == 0)
            see(one->ifa_name, one->ifa_addr);
    freeifaddrs(all);
}

// Its own addresses: 100.64.0.0/10.
static bool IsTailscale4(uint32_t address) { return (ntohl(address) & 0xFFC00000u) == 0x64400000u; }

// Mobile networks give out the same ones, so only a VPN's counts.
static bool TailscaleIsOn(void)
{
    __block bool isOn = false;
    EachAddress(^(const char* name, const struct sockaddr* address) {
        if (strncmp(name, "utun", 4) == 0 && address->sa_family == AF_INET)
            isOn |= IsTailscale4(((const struct sockaddr_in*)address)->sin_addr.s_addr);
    });
    return isOn;
}

static bool HasNetwork(void)
{
    __block bool has = false;
    EachAddress(^(const char* name, const struct sockaddr* address) {
        if ((strncmp(name, "en", 2) == 0 || strncmp(name, "pdp_ip", 6) == 0) && (address->sa_family == AF_INET ||
            (address->sa_family == AF_INET6 && !IN6_IS_ADDR_LINKLOCAL(&((const struct sockaddr_in6*)address)->sin6_addr))))
            has = true;
    });
    return has;
}

// An address of Tailscale's, or a name only it would know.
static bool NeedsTailscale(NSString* host)
{
    struct in_addr four;
    if (inet_pton(AF_INET, host.UTF8String, &four) == 1)
        return IsTailscale4(four.s_addr);
    if ([host containsString:@":"])
        return [host.lowercaseString hasPrefix:@"fd7a:115c:a1e0"];
    return [host.lowercaseString hasSuffix:@".ts.net"] || ![host containsString:@"."];
}

static bool IsOnWifi(void)
{
    __block bool is = false;
    EachAddress(^(const char* name, const struct sockaddr* address) { is |= strcmp(name, "en0") == 0 && address->sa_family == AF_INET; });
    return is;
}

static double Now(void) { return clock_gettime_nsec_np(CLOCK_UPTIME_RAW) / 1e6; }

// How long the PC takes to answer a connection, in milliseconds, which is once there and back. Below 0 if it doesn't.
static double Knock(const struct addrinfo* to)
{
    int fd = socket(to->ai_family, SOCK_STREAM, 0);
    if (fd < 0)
        return -1;
    fcntl(fd, F_SETFL, O_NONBLOCK);
    double took = -1, from = Now();
    int done = connect(fd, to->ai_addr, to->ai_addrlen);
    if (done != 0 && errno == EINPROGRESS)
    {
        struct pollfd wait = { .fd = fd, .events = POLLOUT };
        int error = 0;
        socklen_t size = sizeof(error);
        if (poll(&wait, 1, 1000) == 1 && getsockopt(fd, SOL_SOCKET, SO_ERROR, &error, &size) == 0 && error == 0)
            done = 0;
    }
    if (done == 0)
        took = Now() - from;
    close(fd);
    return took;
}

static int ByTime(const void* a, const void* b) { return *(const double*)a < *(const double*)b ? -1 : *(const double*)a > *(const double*)b; }

// Whether it's quick enough to play over, for about two seconds.
static void Measure(NSString* host, int port, int turn)
{
    enum { k_Knocks = 15 };
    struct addrinfo ask = { .ai_socktype = SOCK_STREAM };
    struct addrinfo* to = NULL;
    if (getaddrinfo(host.UTF8String, [NSString stringWithFormat:@"%d", port].UTF8String, &ask, &to) != 0 || to == NULL)
        return;
    double times[k_Knocks];
    int count = 0;
    // The first one finds the way, and doesn't count.
    Knock(to);
    for (int i = 0; i < k_Knocks && IsCurrent(turn); i++)
    {
        double took = Knock(to);
        // One that's lost is as bad as one that took all that time.
        times[count++] = took >= 0 ? took : 1000;
        usleep(100 * 1000);
    }
    freeaddrinfo(to);
    if (count < k_Knocks)
        return;
    qsort(times, (size_t)count, sizeof(times[0]), ByTime);
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn))
    {
        s_Delay = MAX(1, (int)(times[count / 2] + 0.5));
        s_Worst = MAX(1, (int)(times[count - 1] + 0.5));
    }
    os_unfair_lock_unlock(&s_Lock);
}

static int ProblemOf(NSError* error, NSString* host)
{
    bool isOff = NeedsTailscale(host) && !TailscaleIsOn();
    switch (error.code)
    {
        case NSURLErrorNotConnectedToInternet:
        case NSURLErrorDataNotAllowed:
        case NSURLErrorInternationalRoamingOff:
            // iOS says the same when it was told not to let the app look around at home.
            return !HasNetwork() ? STEAM_NO_NETWORK : isOff ? STEAM_TAILSCALE_OFF : STEAM_NOT_ALLOWED;
        case NSURLErrorCannotFindHost:
        case NSURLErrorDNSLookupFailed:
            return isOff ? STEAM_TAILSCALE_OFF : STEAM_NOT_FOUND;
        case NSURLErrorCannotConnectToHost:
        {
            // Only a PC that's awake refuses. One that's gone from the network can't be reached either.
            int why = [error.userInfo[@"_kCFStreamErrorCodeKey"] intValue];
            return isOff ? STEAM_TAILSCALE_OFF : why == 0 || why == ECONNREFUSED ? STEAM_REFUSED : STEAM_NO_ANSWER;
        }
        case NSURLErrorSecureConnectionFailed:
        case NSURLErrorServerCertificateUntrusted:
        case NSURLErrorClientCertificateRejected:
            return STEAM_ODD_ANSWER;
        default:
            return !HasNetwork() ? STEAM_NO_NETWORK : isOff ? STEAM_TAILSCALE_OFF : STEAM_NO_ANSWER;
    }
}

// ---- The Keychain

static NSString* const k_Service = @"CardboardXR Steam";

static NSMutableDictionary* Secret(NSString* name)
{
    return [@{ (__bridge id)kSecClass : (__bridge id)kSecClassGenericPassword, (__bridge id)kSecAttrService : k_Service, (__bridge id)kSecAttrAccount : name } mutableCopy];
}

static NSData* ReadSecret(NSString* name, OSStatus* status)
{
    NSMutableDictionary* ask = Secret(name);
    ask[(__bridge id)kSecReturnData] = @YES;
    CFTypeRef found = NULL;
    *status = SecItemCopyMatching((__bridge CFDictionaryRef)ask, &found);
    return *status == errSecSuccess ? (__bridge_transfer NSData*)found : nil;
}

// Only on this phone: not in its backups, nor on the user's other devices.
static OSStatus WriteSecret(NSString* name, NSData* data)
{
    SecItemDelete((__bridge CFDictionaryRef)Secret(name));
    NSMutableDictionary* item = Secret(name);
    item[(__bridge id)kSecValueData] = data;
    item[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly;
    return SecItemAdd((__bridge CFDictionaryRef)item, NULL);
}

static NSData* KeyTag(void) { return [@"com.cardboardxr.steam.key" dataUsingEncoding:NSUTF8StringEncoding]; }

static void DeleteIdentity(void)
{
    SecItemDelete((__bridge CFDictionaryRef)@{ (__bridge id)kSecClass : (__bridge id)kSecClassCertificate, (__bridge id)kSecAttrLabel : k_Service });
    SecItemDelete((__bridge CFDictionaryRef)@{ (__bridge id)kSecClass : (__bridge id)kSecClassKey, (__bridge id)kSecAttrApplicationTag : KeyTag() });
}

static NSData* CertificateBytes(const char* pem)
{
    BIO* text = BIO_new_mem_buf(pem, -1);
    X509* certificate = text != NULL ? PEM_read_bio_X509(text, NULL, NULL, NULL) : NULL;
    BIO_free(text);
    unsigned char* bytes = NULL;
    int length = certificate != NULL ? i2d_X509(certificate, &bytes) : 0;
    X509_free(certificate);
    NSData* data = length > 0 ? [NSData dataWithBytes:bytes length:(NSUInteger)length] : nil;
    OPENSSL_free(bytes);
    return data;
}

static NSData* KeyBytes(const char* pem)
{
    BIO* text = BIO_new_mem_buf(pem, -1);
    EVP_PKEY* key = text != NULL ? PEM_read_bio_PrivateKey(text, NULL, NULL, NULL) : NULL;
    BIO_free(text);
    unsigned char* bytes = NULL;
    // An RSA key's own form, which is the one iOS takes.
    int length = key != NULL ? i2d_PrivateKey(key, &bytes) : 0;
    EVP_PKEY_free(key);
    NSData* data = length > 0 ? [NSData dataWithBytes:bytes length:(NSUInteger)length] : nil;
    OPENSSL_clear_free(bytes, length > 0 ? (size_t)length : 0);
    return data;
}

// This phone as the PC knows it. iOS makes an identity of a key and a certificate by itself once both are in the Keychain.
static SecIdentityRef CopyIdentity(void)
{
    NSDictionary* ask = @{ (__bridge id)kSecClass : (__bridge id)kSecClassIdentity, (__bridge id)kSecAttrApplicationTag : KeyTag(), (__bridge id)kSecReturnRef : @YES };
    CFTypeRef found = NULL;
    return SecItemCopyMatching((__bridge CFDictionaryRef)ask, &found) == errSecSuccess ? (SecIdentityRef)found : NULL;
}

static OSStatus AddIdentity(const char* certificatePem, const char* keyPem)
{
    DeleteIdentity();
    NSData* certificateBytes = CertificateBytes(certificatePem);
    NSData* keyBytes = KeyBytes(keyPem);
    if (certificateBytes == nil || keyBytes == nil)
        return errSecDecode;
    SecCertificateRef certificate = SecCertificateCreateWithData(NULL, (__bridge CFDataRef)certificateBytes);
    SecKeyRef key = SecKeyCreateWithData((__bridge CFDataRef)keyBytes,
        (__bridge CFDictionaryRef) @{ (__bridge id)kSecAttrKeyType : (__bridge id)kSecAttrKeyTypeRSA, (__bridge id)kSecAttrKeyClass : (__bridge id)kSecAttrKeyClassPrivate }, NULL);
    OSStatus status = certificate != NULL && key != NULL ? errSecSuccess : errSecDecode;
    if (status == errSecSuccess)
        status = SecItemAdd((__bridge CFDictionaryRef)@{ (__bridge id)kSecClass : (__bridge id)kSecClassKey, (__bridge id)kSecValueRef : (__bridge id)key,
            (__bridge id)kSecAttrApplicationTag : KeyTag(), (__bridge id)kSecAttrLabel : k_Service,
            (__bridge id)kSecAttrAccessible : (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly }, NULL);
    if (status == errSecSuccess)
        status = SecItemAdd((__bridge CFDictionaryRef)@{ (__bridge id)kSecClass : (__bridge id)kSecClassCertificate, (__bridge id)kSecValueRef : (__bridge id)certificate,
            (__bridge id)kSecAttrLabel : k_Service, (__bridge id)kSecAttrAccessible : (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly }, NULL);
    if (certificate != NULL)
        CFRelease(certificate);
    if (key != NULL)
        CFRelease(key);
    return status;
}

// This phone's certificate, key and number, made the first time. Nil if the Keychain won't.
static NSDictionary<NSString*, NSString*>* Keys(OSStatus* status)
{
    NSData* kept = ReadSecret(@"phone", status);
    if (kept != nil)
    {
        id keys = [NSPropertyListSerialization propertyListWithData:kept options:0 format:NULL error:NULL];
        if ([keys isKindOfClass:NSDictionary.class] && [keys[@"certificate"] isKindOfClass:NSString.class] && [keys[@"key"] isKindOfClass:NSString.class] &&
            [keys[@"id"] isKindOfClass:NSString.class])
        {
            SecIdentityRef identity = CopyIdentity();
            *status = identity != NULL ? errSecSuccess : AddIdentity([keys[@"certificate"] UTF8String], [keys[@"key"] UTF8String]);
            if (identity != NULL)
                CFRelease(identity);
            return *status == errSecSuccess ? keys : nil;
        }
    }
    else if (*status != errSecItemNotFound)
        return nil;

    PCLIENT_KEYPAIR made = LiGenerateClientKeyPair(NULL);
    uint64_t number;
    if (made == NULL || SecRandomCopyBytes(kSecRandomDefault, sizeof(number), (uint8_t*)&number) != errSecSuccess)
    {
        LiFreeClientKeyPair(made);
        *status = errSecAllocate;
        return nil;
    }
    NSDictionary* keys = @{ @"certificate" : @(made->clientCertPem), @"key" : @(made->clientKeyPem), @"id" : [NSString stringWithFormat:@"%016llX", number] };
    LiFreeClientKeyPair(made);
    *status = AddIdentity([keys[@"certificate"] UTF8String], [keys[@"key"] UTF8String]);
    if (*status == errSecSuccess)
        *status = WriteSecret(@"phone", [NSPropertyListSerialization dataWithPropertyList:keys format:NSPropertyListBinaryFormat_v1_0 options:0 error:NULL]);
    return *status == errSecSuccess ? keys : nil;
}

// ---- Asking the PC

// A certificate's public key, by which a PC is known again: it can renew the rest.
static NSData* PublicKey(NSData* certificateBytes)
{
    SecCertificateRef certificate = certificateBytes != nil ? SecCertificateCreateWithData(NULL, (__bridge CFDataRef)certificateBytes) : NULL;
    SecKeyRef key = certificate != NULL ? SecCertificateCopyKey(certificate) : NULL;
    NSData* bytes = key != NULL ? (__bridge_transfer NSData*)SecKeyCopyExternalRepresentation(key, NULL) : nil;
    if (key != NULL)
        CFRelease(key);
    if (certificate != NULL)
        CFRelease(certificate);
    return bytes;
}

@interface SteamRequest : NSObject <NSURLSessionDataDelegate>
@property(nonatomic) NSData* pinned;
@property(nonatomic) NSMutableData* body;
@property(nonatomic) NSError* error;
@property(nonatomic) NSInteger status;
@property(nonatomic) BOOL isOther;
@property(nonatomic) dispatch_semaphore_t done;
@end

@implementation SteamRequest

// body is nil if it didn't work, and then error or isOther says why. pinned: for https, the certificate the PC has to have.
+ (SteamRequest*)to:(NSString*)host port:(int)port path:(NSString*)path query:(NSString*)query post:(NSData*)post type:(NSString*)type pinned:(NSData*)pinned https:(BOOL)https
    timeout:(NSTimeInterval)timeout turn:(int)turn
{
    SteamRequest* request = [SteamRequest new];
    request.pinned = pinned;
    request.done = dispatch_semaphore_create(0);
    NSURLComponents* parts = [NSURLComponents new];
    parts.scheme = https ? @"https" : @"http";
    if ([host containsString:@":"])
        parts.percentEncodedHost = [NSString stringWithFormat:@"[%@]", host];
    else
        parts.host = host;
    parts.port = @(port);
    parts.path = path;
    parts.percentEncodedQuery = query;
    NSURL* url = parts.URL;
    if (url == nil)
    {
        request.error = [NSError errorWithDomain:NSURLErrorDomain code:NSURLErrorCannotFindHost userInfo:nil];
        return request;
    }
    NSURLSessionConfiguration* how = NSURLSessionConfiguration.ephemeralSessionConfiguration;
    how.timeoutIntervalForRequest = how.timeoutIntervalForResource = timeout;
    how.requestCachePolicy = NSURLRequestReloadIgnoringLocalCacheData;
    how.URLCache = nil;
    how.HTTPShouldSetCookies = NO;
    how.URLCredentialStorage = nil;
    // Straight to the PC, whatever the phone uses for the web.
    how.connectionProxyDictionary = @{};
    NSMutableURLRequest* ask = [NSMutableURLRequest requestWithURL:url];
    if (post != nil)
    {
        ask.HTTPMethod = @"POST";
        ask.HTTPBody = post;
        if (type != nil)
            [ask setValue:type forHTTPHeaderField:@"Content-Type"];
    }
    NSURLSession* session = [NSURLSession sessionWithConfiguration:how delegate:request delegateQueue:nil];
    NSURLSessionTask* task = [session dataTaskWithRequest:ask];
    os_unfair_lock_lock(&s_Lock);
    bool isCurrent = IsCurrent(turn);
    if (isCurrent)
        s_Task = task;
    os_unfair_lock_unlock(&s_Lock);
    if (isCurrent)
    {
        [task resume];
        dispatch_semaphore_wait(request.done, DISPATCH_TIME_FOREVER);
    }
    else
        request.error = [NSError errorWithDomain:NSURLErrorDomain code:NSURLErrorCancelled userInfo:nil];
    [session invalidateAndCancel];
    if (request.error != nil)
        request.body = nil;
    return request;
}

- (void)URLSession:(NSURLSession*)session dataTask:(NSURLSessionDataTask*)task didReceiveResponse:(NSURLResponse*)response
    completionHandler:(void (^)(NSURLSessionResponseDisposition))answer
{
    self.status = [response isKindOfClass:NSHTTPURLResponse.class] ? ((NSHTTPURLResponse*)response).statusCode : 0;
    self.body = [NSMutableData data];
    answer(NSURLSessionResponseAllow);
}

- (void)URLSession:(NSURLSession*)session dataTask:(NSURLSessionDataTask*)task didReceiveData:(NSData*)data
{
    [self.body appendData:data];
    if (self.body.length > k_MostBytes)
        [task cancel];
}

- (void)URLSession:(NSURLSession*)session task:(NSURLSessionTask*)task didCompleteWithError:(NSError*)error
{
    self.error = error;
    dispatch_semaphore_signal(self.done);
}

// Sunshine never sends anybody elsewhere.
- (void)URLSession:(NSURLSession*)session task:(NSURLSessionTask*)task willPerformHTTPRedirection:(NSHTTPURLResponse*)response newRequest:(NSURLRequest*)request
    completionHandler:(void (^)(NSURLRequest*))answer
{
    answer(nil);
}

- (void)URLSession:(NSURLSession*)session didReceiveChallenge:(NSURLAuthenticationChallenge*)challenge
    completionHandler:(void (^)(NSURLSessionAuthChallengeDisposition, NSURLCredential*))answer
{
    NSString* method = challenge.protectionSpace.authenticationMethod;
    if ([method isEqualToString:NSURLAuthenticationMethodServerTrust])
    {
        // Its certificate is its own making, so it has to be the very PC that was paired.
        SecTrustRef trust = challenge.protectionSpace.serverTrust;
        NSArray* chain = trust != NULL ? (__bridge_transfer NSArray*)SecTrustCopyCertificateChain(trust) : nil;
        NSData* key = chain.count > 0 ? PublicKey((__bridge_transfer NSData*)SecCertificateCopyData((__bridge SecCertificateRef)chain[0])) : nil;
        if (key != nil && self.pinned != nil && [key isEqualToData:PublicKey(self.pinned)])
        {
            answer(NSURLSessionAuthChallengeUseCredential, [NSURLCredential credentialForTrust:trust]);
            return;
        }
        self.isOther = YES;
    }
    else if ([method isEqualToString:NSURLAuthenticationMethodClientCertificate])
    {
        SecIdentityRef identity = CopyIdentity();
        if (identity != NULL)
        {
            NSURLCredential* phone = [NSURLCredential credentialWithIdentity:identity certificates:nil persistence:NSURLCredentialPersistenceNone];
            CFRelease(identity);
            answer(NSURLSessionAuthChallengeUseCredential, phone);
            return;
        }
    }
    answer(NSURLSessionAuthChallengeCancelAuthenticationChallenge, nil);
}

@end

// ---- Its answers

// Sunshine's are small: a root with a status, one value in each element under it, and for the apps one element each with their own.
@interface SteamAnswer : NSObject <NSXMLParserDelegate>
@property(nonatomic) NSMutableDictionary<NSString*, NSString*>* values;
@property(nonatomic) NSMutableArray<NSDictionary<NSString*, NSString*>*>* apps;
@property(nonatomic) NSMutableDictionary<NSString*, NSString*>* app;
@property(nonatomic) NSMutableString* text;
// 200 if it did what was asked.
@property(nonatomic) NSInteger status;
@end

@implementation SteamAnswer

+ (SteamAnswer*)from:(NSData*)body
{
    SteamAnswer* answer = [SteamAnswer new];
    answer.values = [NSMutableDictionary dictionary];
    answer.apps = [NSMutableArray array];
    NSXMLParser* parser = [[NSXMLParser alloc] initWithData:body];
    parser.shouldResolveExternalEntities = NO;
    parser.delegate = answer;
    return [parser parse] ? answer : nil;
}

- (void)parser:(NSXMLParser*)parser didStartElement:(NSString*)name namespaceURI:(NSString*)space qualifiedName:(NSString*)full attributes:(NSDictionary<NSString*, NSString*>*)attributes
{
    if ([name isEqualToString:@"root"])
        self.status = attributes[@"status_code"].integerValue;
    else if ([name isEqualToString:@"App"])
        self.app = [NSMutableDictionary dictionary];
    self.text = [NSMutableString string];
}

- (void)parser:(NSXMLParser*)parser foundCharacters:(NSString*)more { [self.text appendString:more]; }

- (void)parser:(NSXMLParser*)parser didEndElement:(NSString*)name namespaceURI:(NSString*)space qualifiedName:(NSString*)full
{
    if ([name isEqualToString:@"App"])
    {
        if (self.app != nil)
            [self.apps addObject:self.app];
        self.app = nil;
    }
    else if (self.text != nil)
        (self.app ?: self.values)[name] = self.text;
    self.text = nil;
}

@end

// On one line, as the apps are passed on in lines.
static NSString* Plain(NSString* text)
{
    return [[text componentsSeparatedByCharactersInSet:NSCharacterSet.controlCharacterSet] componentsJoinedByString:@" "];
}

// ---- What's asked for

static NSData* PairedPc(void)
{
    OSStatus status;
    return ReadSecret(@"pc", &status);
}

// Whom it's talking to, its name and its port for what's private. 0 if it didn't work, which was told.
static int AskWho(NSString* host, int port, int turn)
{
    SteamRequest* asked = [SteamRequest to:host port:port path:@"/serverinfo" query:nil post:nil type:nil pinned:nil https:NO timeout:k_Timeout turn:turn];
    if (asked.body == nil)
    {
        Tell(turn, STEAM_FAILED, ProblemOf(asked.error, host), (int)asked.error.code);
        return 0;
    }
    SteamAnswer* answer = [SteamAnswer from:asked.body];
    if (answer.status != 200 || answer.values[@"appversion"] == nil)
    {
        Tell(turn, STEAM_FAILED, STEAM_ODD_ANSWER, (int)asked.status);
        return 0;
    }
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn))
    {
        s_Name = Plain(answer.values[@"hostname"] ?: @"");
        s_Video = answer.values[@"ServerCodecModeSupport"].intValue;
    }
    os_unfair_lock_unlock(&s_Lock);
    int https = answer.values[@"HttpsPort"].intValue;
    https = https > 0 && https < 65536 ? https : k_HttpsPort;
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn))
    {
        s_Https = https;
        s_Version = answer.values[@"appversion"];
        s_Gfe = answer.values[@"GfeVersion"];
    }
    os_unfair_lock_unlock(&s_Lock);
    return https;
}

static void AskApps(NSString* host, int port, int https, NSData* pc, NSString* phone, int turn)
{
    SteamRequest* asked = [SteamRequest to:host port:https path:@"/applist" query:[@"uniqueid=" stringByAppendingString:phone] post:nil type:nil pinned:pc https:YES timeout:k_Timeout turn:turn];
    if (asked.body == nil)
    {
        Tell(turn, STEAM_FAILED, asked.isOther ? STEAM_OTHER_PC : ProblemOf(asked.error, host), (int)asked.error.code);
        return;
    }
    SteamAnswer* answer = [SteamAnswer from:asked.body];
    if (asked.status == 401 || answer.status == 401)
    {
        Tell(turn, STEAM_NOT_PAIRED, STEAM_FORGOTTEN, 401);
        return;
    }
    if (answer.status != 200)
    {
        Tell(turn, STEAM_FAILED, STEAM_ODD_ANSWER, (int)(answer != nil ? answer.status : asked.status));
        return;
    }
    NSMutableArray<NSString*>* lines = [NSMutableArray array];
    for (NSDictionary<NSString*, NSString*>* app in answer.apps)
        if (app[@"ID"].length > 0 && app[@"AppTitle"].length > 0)
            [lines addObject:[NSString stringWithFormat:@"%@\t%@", Plain(app[@"ID"]), Plain(app[@"AppTitle"])]];
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn))
        s_Apps = [lines componentsJoinedByString:@"\n"];
    os_unfair_lock_unlock(&s_Lock);
    Tell(turn, STEAM_READY, STEAM_FINE, 0);
    Measure(host, port, turn);
}

static void Look(NSString* host, int port, int turn)
{
    if (!IsCurrent(turn))
        return;
    int https = AskWho(host, port, turn);
    if (https == 0)
        return;
    NSData* pc = PairedPc();
    if (pc == nil)
    {
        Tell(turn, STEAM_NOT_PAIRED, STEAM_FINE, 0);
        return;
    }
    OSStatus status;
    NSDictionary* keys = Keys(&status);
    if (keys == nil)
        Tell(turn, STEAM_FAILED, STEAM_KEYS, (int)status);
    else
        AskApps(host, port, https, pc, keys[@"id"], turn);
}

static int ProblemOfPairing(int status)
{
    switch (status)
    {
        case LI_PS_INCORRECT_PIN: return STEAM_WRONG_PIN;
        case LI_PS_ALREADY_IN_PROGRESS: return STEAM_BUSY;
        case LI_PS_SERVER_ERROR: return STEAM_DECLINED;
        case LI_PS_CRYPTO_ERROR: return STEAM_KEYS;
        default: return STEAM_ODD_ANSWER;
    }
}

static void Pair(NSString* host, int port, int turn)
{
    int https = IsCurrent(turn) ? AskWho(host, port, turn) : 0;
    if (https == 0)
        return;
    OSStatus kept;
    NSDictionary<NSString*, NSString*>* keys = Keys(&kept);
    if (keys == nil)
    {
        Tell(turn, STEAM_FAILED, STEAM_KEYS, (int)kept);
        return;
    }
    char* pin = LiGeneratePairingPin();
    PAIRING_CONFIG config = { 0 };
    config.pin = pin;
    config.clientCertPem = keys[@"certificate"].UTF8String;
    config.clientKeyPem = keys[@"key"].UTF8String;
    config.uniqueId = keys[@"id"].UTF8String;
    config.clientDeviceName = "iPhone-VR";
    PPAIRING_CONTEXT pairing = pin != NULL ? LiAllocatePairingContext(&config) : NULL;
    if (pairing == NULL)
    {
        LiFreePairingPin(pin);
        Tell(turn, STEAM_FAILED, STEAM_KEYS, 0);
        return;
    }
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn))
        s_Pin = @(pin);
    os_unfair_lock_unlock(&s_Lock);
    LiFreePairingPin(pin);

    NSData* answer = nil;
    NSData* pc = nil;
    NSError* error = nil;
    int status;
    PHTTP_REQUEST_DATA next = NULL;
    // Stopped half way, it's called without an answer, and tells the PC so.
    while ((status = LiNextPairingStep(pairing, &next, answer.bytes, answer.length)) == LI_PS_SEND_REQ && next != NULL)
    {
        answer = nil;
        if (next->unverifiedCertPem != NULL)
            pc = CertificateBytes(next->unverifiedCertPem);
        NSString* path = @(next->path);
        bool isLast = [path isEqualToString:@"/unpair"];
        // A PC with a certificate from an authority instead of its own isn't one this can pair with.
        if ((IsCurrent(turn) || isLast) && (!next->useHttps || pc != nil))
        {
            SteamRequest* asked = [SteamRequest to:host port:next->useHttps ? https : port path:path query:next->query != NULL ? @(next->query) : nil
                post:next->postBody != NULL ? [NSData dataWithBytes:next->postBody length:next->postBodyLength] : nil type:next->contentType != NULL ? @(next->contentType) : nil
                pinned:next->useHttps ? pc : nil https:next->useHttps timeout:next->timeoutMs > 0 ? next->timeoutMs / 1000.0 : k_PinTimeout turn:isLast ? atomic_load(&s_Turn) : turn];
            answer = asked.body;
            if (asked.error != nil && error == nil)
                error = asked.error;
        }
        LiFreeHttpRequestData(next);
        next = NULL;
    }
    LiFreePairingContext(pairing);
    if (!IsCurrent(turn))
        return;
    if (status != LI_PS_OK || pc == nil)
    {
        // Without an answer it's the network, or nobody typed the PIN in.
        bool isNetwork = status == LI_PS_MISSING_RESP && error != nil;
        bool isLate = isNetwork && (error.code == NSURLErrorTimedOut || error.code == NSURLErrorNetworkConnectionLost);
        Tell(turn, STEAM_FAILED, isLate ? STEAM_PIN_LATE : isNetwork ? ProblemOf(error, host) : ProblemOfPairing(status), isNetwork ? (int)error.code : status);
        return;
    }
    kept = WriteSecret(@"pc", pc);
    if (kept != errSecSuccess)
        Tell(turn, STEAM_FAILED, STEAM_KEYS, (int)kept);
    else
        AskApps(host, port, https, pc, keys[@"id"], turn);
}

// ---- The stream

static void TellStream(int turn, int state, int problem, int detail)
{
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn))
    {
        s_Stream = state;
        s_StreamProblem = problem;
        s_StreamDetail = detail;
    }
    os_unfair_lock_unlock(&s_Lock);
}

// Nil if it didn't work, which was told.
static SteamAnswer* AskPrivately(NSString* host, int https, NSData* pc, NSString* path, NSString* query, NSTimeInterval timeout, int turn)
{
    SteamRequest* asked = [SteamRequest to:host port:https path:path query:query post:nil type:nil pinned:pc https:YES timeout:timeout turn:turn];
    if (asked.body == nil)
    {
        TellStream(turn, STEAM_STREAM_ENDED, asked.isOther ? STEAM_STREAM_FORGOTTEN : STEAM_STREAM_NO_ANSWER, (int)asked.error.code);
        return nil;
    }
    SteamAnswer* answer = [SteamAnswer from:asked.body];
    NSInteger status = asked.status == 401 || answer == nil ? asked.status : answer.status;
    if (answer != nil && status == 200)
        return answer;
    // Sunshine's own numbers: 503 is a screen it can't show.
    TellStream(turn, STEAM_STREAM_ENDED, status == 401 ? STEAM_STREAM_FORGOTTEN : status == 503 ? STEAM_STREAM_NO_SCREEN : STEAM_STREAM_DECLINED, (int)status);
    return nil;
}

static void Play(int app, int width, int height, int perSecond, int kilobits, int turn)
{
    if (!IsCurrent(turn))
        return;
    os_unfair_lock_lock(&s_Lock);
    NSString* host = s_Host;
    NSString* version = s_Version;
    NSString* gfe = s_Gfe;
    int https = s_Https, video = s_Video;
    os_unfair_lock_unlock(&s_Lock);
    OSStatus status;
    NSDictionary<NSString*, NSString*>* keys = Keys(&status);
    NSData* pc = PairedPc();
    SteamStream what = { .video = video, .width = width, .height = height, .perSecond = perSecond, .kilobits = kilobits };
    if (host == nil || version == nil || keys == nil || pc == nil || SecRandomCopyBytes(kSecRandomDefault, sizeof(what.key), what.key) != errSecSuccess)
    {
        TellStream(turn, STEAM_STREAM_ENDED, STEAM_STREAM_FORGOTTEN, 0);
        return;
    }
    // For this stream only. The number is the beginning of the other half, the highest byte first.
    uint32_t number = arc4random_uniform(0x7fffffff);
    uint32_t first = htonl(number);
    memcpy(what.iv, &first, sizeof(first));
    NSMutableString* key = [NSMutableString string];
    for (size_t i = 0; i < sizeof(what.key); i++)
        [key appendString:[NSString stringWithFormat:@"%02x", (uint8_t)what.key[i]]];

    SteamAnswer* now = AskPrivately(host, https, pc, @"/serverinfo", [@"uniqueid=" stringByAppendingString:keys[@"id"]], k_Timeout, turn);
    if (now == nil)
        return;
    int running = now.values[@"currentgame"].intValue;
    // Something else, which has to end first.
    if (running != 0 && running != app && AskPrivately(host, https, pc, @"/cancel", [@"uniqueid=" stringByAppendingString:keys[@"id"]], 20, turn) == nil)
        return;
    bool goesOn = running == app;
    NSString* query = [NSString stringWithFormat:@"uniqueid=%@&appid=%d&mode=%dx%dx%d&additionalStates=1&sops=0&rikey=%@&rikeyid=%u&localAudioPlayMode=0&surroundAudioInfo=%d&"
        "remoteControllersBitmap=1&gcmap=1&gcpersist=0%s", keys[@"id"], app, width, height, perSecond, key, number, SURROUNDAUDIOINFO_FROM_AUDIO_CONFIGURATION(AUDIO_CONFIGURATION_STEREO),
        LiGetLaunchUrlQueryParameters()];
    SteamAnswer* answer = AskPrivately(host, https, pc, goesOn ? @"/resume" : @"/launch", query, 60, turn);
    if (answer == nil)
        return;
    if (answer.values[goesOn ? @"resume" : @"gamesession"].intValue == 0)
    {
        TellStream(turn, STEAM_STREAM_ENDED, STEAM_STREAM_DECLINED, 0);
        return;
    }
    NSString* url = answer.values[@"sessionUrl0"];
    what.address = host.UTF8String;
    what.version = version.UTF8String;
    what.gfe = gfe.UTF8String;
    what.url = url.UTF8String;
    what.isVpn = NeedsTailscale(host);
    if (!IsCurrent(turn))
        return;
    int detail = 0;
    int problem = SteamStreamStart(&what, ^(int why, int number) {
        TellStream(turn, STEAM_STREAM_ENDED, why, number);
        dispatch_async(Queue(), ^{
            if (IsCurrent(turn))
                SteamStreamStop();
        });
    }, &detail);
    memset(what.key, 0, sizeof(what.key));
    if (problem != STEAM_STREAM_FINE)
    {
        TellStream(turn, STEAM_STREAM_ENDED, problem, detail);
        return;
    }
    // Unless it ended while it began.
    os_unfair_lock_lock(&s_Lock);
    if (IsCurrent(turn) && s_Stream == STEAM_STREAM_STARTING)
        s_Stream = STEAM_STREAM_ON;
    os_unfair_lock_unlock(&s_Lock);
}

__attribute__((visibility("default"))) void CardboardSteam_Play(int app, int width, int height, int perSecond, int kilobits)
{
    int turn = NextTurn(STEAM_READY);
    TellStream(turn, STEAM_STREAM_STARTING, STEAM_STREAM_FINE, 0);
    dispatch_async(Queue(), ^{ Play(app, width, height, perSecond, kilobits, turn); });
}

__attribute__((visibility("default"))) void CardboardSteam_Leave(void) { NextTurn(STEAM_READY); }

__attribute__((visibility("default"))) void CardboardSteam_Look(const char* host, int port)
{
    NSString* to = @(host);
    int turn = NextTurn(STEAM_LOOKING);
    os_unfair_lock_lock(&s_Lock);
    s_Host = to;
    s_Port = port;
    s_Name = s_Apps = nil;
    os_unfair_lock_unlock(&s_Lock);
    dispatch_async(Queue(), ^{ Look(to, port, turn); });
}

__attribute__((visibility("default"))) void CardboardSteam_Pair(void)
{
    os_unfair_lock_lock(&s_Lock);
    NSString* host = s_Host;
    int port = s_Port;
    os_unfair_lock_unlock(&s_Lock);
    if (host == nil)
        return;
    int turn = NextTurn(STEAM_PAIRING);
    // So that it isn't cut off at once if the PIN is typed in on this very phone.
    __block UIBackgroundTaskIdentifier stay = UIBackgroundTaskInvalid;
    stay = [UIApplication.sharedApplication beginBackgroundTaskWithName:@"Pairing" expirationHandler:^{
        [UIApplication.sharedApplication endBackgroundTask:stay];
        stay = UIBackgroundTaskInvalid;
    }];
    dispatch_async(Queue(), ^{
        Pair(host, port, turn);
        dispatch_async(dispatch_get_main_queue(), ^{
            if (stay != UIBackgroundTaskInvalid)
                [UIApplication.sharedApplication endBackgroundTask:stay];
            stay = UIBackgroundTaskInvalid;
        });
    });
}

__attribute__((visibility("default"))) void CardboardSteam_Cancel(void) { NextTurn(STEAM_OFF); }

__attribute__((visibility("default"))) void CardboardSteam_Forget(void)
{
    NextTurn(STEAM_OFF);
    dispatch_async(Queue(), ^{
        SecItemDelete((__bridge CFDictionaryRef)Secret(@"pc"));
        SecItemDelete((__bridge CFDictionaryRef)Secret(@"phone"));
        DeleteIdentity();
    });
}

static int Read(const int* from)
{
    os_unfair_lock_lock(&s_Lock);
    int value = *from;
    os_unfair_lock_unlock(&s_Lock);
    return value;
}

__attribute__((visibility("default"))) int CardboardSteam_State(void) { return Read(&s_State); }
__attribute__((visibility("default"))) int CardboardSteam_Problem(void) { return Read(&s_Problem); }
__attribute__((visibility("default"))) int CardboardSteam_Detail(void) { return Read(&s_Detail); }
__attribute__((visibility("default"))) int CardboardSteam_Stream(void) { return Read(&s_Stream); }
__attribute__((visibility("default"))) int CardboardSteam_StreamProblem(void) { return Read(&s_StreamProblem); }
__attribute__((visibility("default"))) int CardboardSteam_StreamDetail(void) { return Read(&s_StreamDetail); }
__attribute__((visibility("default"))) int CardboardSteam_TailscaleIsOn(void) { return TailscaleIsOn(); }

__attribute__((visibility("default"))) int CardboardSteam_Number(int what)
{
    return what == STEAM_NUMBER_WIFI ? IsOnWifi() : Read(what == STEAM_NUMBER_DELAY ? &s_Delay : what == STEAM_NUMBER_WORST ? &s_Worst : &s_Video);
}

__attribute__((visibility("default"))) char* CardboardSteam_Text(int what)
{
    os_unfair_lock_lock(&s_Lock);
    NSString* text = what == STEAM_TEXT_PIN ? s_Pin : what == STEAM_TEXT_NAME ? s_Name : s_Apps;
    os_unfair_lock_unlock(&s_Lock);
    return strdup(text.UTF8String ?: "");
}
