// Runs Apple's hand pose model (the Vision framework) on ARKit's camera images, for HandVision.cs.
// It takes the image straight from the AR session, so nothing is converted or copied, except in the dark, where it's brightened first. It works on its
// own thread, so the frame never waits. Only the newest image waits its turn: with one being looked at,
// a newer one replaces any still waiting, so the answers are never about an old image.

#import <ARKit/ARKit.h>
#import <CoreImage/CoreImage.h>
#import <Foundation/Foundation.h>
#import <Vision/Vision.h>
#include <math.h>
#include <os/lock.h>
#include <string.h>

// ARFoundation's XRSessionSubsystem.nativePtr on iOS.
typedef struct
{
    int version;
    void* session;
} CardboardXRNativeSession;

static const int kHands = 2;
static const int kJoints = 21;
static const int kKept = 4;

typedef struct
{
    int64_t timeNs;
    float milliseconds;
    int hands;
    // For each hand, each joint's x, y (from the turned image's lower left corner, 0 to 1) and confidence.
    float joints[kHands * kJoints * 3];
} CardboardXRSighting;

static os_unfair_lock s_Lock = OS_UNFAIR_LOCK_INIT;
static CardboardXRSighting s_Sightings[kKept];
static int64_t s_Written;
static bool s_Busy;
static CVPixelBufferRef s_Waiting;
static int64_t s_WaitingNs;
static int s_WaitingOrientation;
static float s_WaitingStops;
static int64_t s_LastNs;
static int s_Failures;

static dispatch_queue_t Queue()
{
    static dispatch_queue_t queue;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        queue = dispatch_queue_create("CardboardXR.HandVision",
            dispatch_queue_attr_make_with_qos_class(DISPATCH_QUEUE_SERIAL, QOS_CLASS_USER_INTERACTIVE, 0));
    });
    return queue;
}

// In MediaPipe's order.
static NSArray<VNHumanHandPoseObservationJointName>* JointNames()
{
    static NSArray<VNHumanHandPoseObservationJointName>* names;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        names = @[
            VNHumanHandPoseObservationJointNameWrist,
            VNHumanHandPoseObservationJointNameThumbCMC, VNHumanHandPoseObservationJointNameThumbMP,
            VNHumanHandPoseObservationJointNameThumbIP, VNHumanHandPoseObservationJointNameThumbTip,
            VNHumanHandPoseObservationJointNameIndexMCP, VNHumanHandPoseObservationJointNameIndexPIP,
            VNHumanHandPoseObservationJointNameIndexDIP, VNHumanHandPoseObservationJointNameIndexTip,
            VNHumanHandPoseObservationJointNameMiddleMCP, VNHumanHandPoseObservationJointNameMiddlePIP,
            VNHumanHandPoseObservationJointNameMiddleDIP, VNHumanHandPoseObservationJointNameMiddleTip,
            VNHumanHandPoseObservationJointNameRingMCP, VNHumanHandPoseObservationJointNameRingPIP,
            VNHumanHandPoseObservationJointNameRingDIP, VNHumanHandPoseObservationJointNameRingTip,
            VNHumanHandPoseObservationJointNameLittleMCP, VNHumanHandPoseObservationJointNameLittlePIP,
            VNHumanHandPoseObservationJointNameLittleDIP, VNHumanHandPoseObservationJointNameLittleTip,
        ];
    });
    return names;
}

// Whether the model answered, on its thread. The image is let go of by the caller.
static bool Look(CVPixelBufferRef image, int orientation, float stops, CardboardXRSighting* sighting)
{
    static VNDetectHumanHandPoseRequest* request;
    if (request == nil)
    {
        request = [[VNDetectHumanHandPoseRequest alloc] init];
        request.maximumHandCount = kHands;
    }
    CFTimeInterval start = [NSProcessInfo processInfo].systemUptime;
    VNImageRequestHandler* handler = nil;
    if (stops > 0.0f)
    {
        CIImage* brighter = [[CIImage imageWithCVPixelBuffer:image] imageByApplyingFilter:@"CIExposureAdjust"
            withInputParameters:@{ @"inputEV" : @(stops) }];
        if (brighter != nil)
            handler = [[VNImageRequestHandler alloc] initWithCIImage:brighter
                orientation:(CGImagePropertyOrientation)orientation options:@{}];
    }
    if (handler == nil)
        handler = [[VNImageRequestHandler alloc] initWithCVPixelBuffer:image
            orientation:(CGImagePropertyOrientation)orientation options:@{}];
    NSError* error = nil;
    if (![handler performRequests:@[request] error:&error])
    {
        if (s_Failures++ == 0)
            NSLog(@"[Hands] Apple's hand model failed: %@", error);
        return false;
    }
    sighting->hands = 0;
    NSArray<VNHumanHandPoseObservationJointName>* names = JointNames();
    for (VNHumanHandPoseObservation* hand in request.results)
    {
        if (sighting->hands >= kHands)
            break;
        NSDictionary<VNHumanHandPoseObservationJointName, VNRecognizedPoint*>* points =
            [hand recognizedPointsForJointsGroupName:VNHumanHandPoseObservationJointsGroupNameAll error:nil];
        if (points == nil)
            continue;
        float* values = sighting->joints + sighting->hands * kJoints * 3;
        for (int i = 0; i < kJoints; i++)
        {
            VNRecognizedPoint* point = points[names[i]];
            values[i * 3] = point != nil ? (float)point.location.x : 0.0f;
            values[i * 3 + 1] = point != nil ? (float)point.location.y : 0.0f;
            values[i * 3 + 2] = point != nil ? point.confidence : 0.0f;
        }
        sighting->hands++;
    }
    sighting->milliseconds = (float)(([NSProcessInfo processInfo].systemUptime - start) * 1000.0);
    return true;
}

// On the model's thread: looks at the waiting image, and any that came meanwhile, until none is left.
static void Work()
{
    while (true)
    {
        os_unfair_lock_lock(&s_Lock);
        CVPixelBufferRef image = s_Waiting;
        int64_t timeNs = s_WaitingNs;
        int orientation = s_WaitingOrientation;
        float stops = s_WaitingStops;
        s_Waiting = NULL;
        if (image == NULL)
            s_Busy = false;
        os_unfair_lock_unlock(&s_Lock);
        if (image == NULL)
            return;

        CardboardXRSighting sighting;
        memset(&sighting, 0, sizeof(sighting));
        sighting.timeNs = timeNs;
        bool answered;
        @autoreleasepool
        {
            answered = Look(image, orientation, stops, &sighting);
        }
        CVPixelBufferRelease(image);
        if (!answered)
            continue;
        os_unfair_lock_lock(&s_Lock);
        s_Sightings[s_Written % kKept] = sighting;
        s_Written++;
        os_unfair_lock_unlock(&s_Lock);
    }
}

// Has the model look at the AR session's newest image, if it hasn't yet. Returns whether there was one.
extern "C" int CardboardXR_HandVisionLook(void* nativeSession, int orientation, float stops)
{
    if (nativeSession == NULL)
        return 0;
    @autoreleasepool
    {
        ARSession* session = (__bridge ARSession*)((CardboardXRNativeSession*)nativeSession)->session;
        ARFrame* frame = session.currentFrame;
        if (frame == nil)
            return 0;
        int64_t timeNs = (int64_t)llround(frame.timestamp * 1e9);
        if (timeNs == s_LastNs)
            return 0;
        s_LastNs = timeNs;
        // Only the image is kept, not the frame: ARKit stops sending frames if they're held on to.
        CVPixelBufferRef image = CVPixelBufferRetain(frame.capturedImage);
        os_unfair_lock_lock(&s_Lock);
        CVPixelBufferRef replaced = s_Waiting;
        s_Waiting = image;
        s_WaitingNs = timeNs;
        s_WaitingOrientation = orientation;
        s_WaitingStops = stops;
        bool start = !s_Busy;
        s_Busy = true;
        os_unfair_lock_unlock(&s_Lock);
        if (replaced != NULL)
            CVPixelBufferRelease(replaced);
        if (start)
            dispatch_async(Queue(), ^{ Work(); });
    }
    return 1;
}

// The answer numbered *next, counting from 0, and moves *next on. Returns how many hands it has, or -1
// if it isn't there yet. Skips ahead if older ones are already gone.
extern "C" int CardboardXR_HandVisionTake(int64_t* next, int64_t* timeNs, float* milliseconds, float* joints)
{
    os_unfair_lock_lock(&s_Lock);
    if (*next < s_Written - kKept)
        *next = s_Written - kKept;
    int hands = -1;
    if (*next < s_Written)
    {
        const CardboardXRSighting* sighting = &s_Sightings[*next % kKept];
        *timeNs = sighting->timeNs;
        *milliseconds = sighting->milliseconds;
        memcpy(joints, sighting->joints, sizeof(sighting->joints));
        hands = sighting->hands;
        (*next)++;
    }
    os_unfair_lock_unlock(&s_Lock);
    return hands;
}

// How many images the model has failed on.
extern "C" int CardboardXR_HandVisionFailures()
{
    return s_Failures;
}
