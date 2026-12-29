// Runs the hand landmark model with Core ML, on the Neural Engine, for HandLandmarkerCoreMl.cs. It's the same model
// HandTracker otherwise runs on the CPU (Tools/make_coreml_hand_model.py makes the file). One picture at a time, on its
// own thread, so the frame never waits. The file is compiled for this phone as the app starts, which takes a moment.

#import <CoreML/CoreML.h>
#import <Foundation/Foundation.h>
#include <os/lock.h>
#include <string.h>

static const int kSize = 224;
static const int kPoints = 63;

enum { kFailed = -1, kLoading = 0, kReady = 1 };

typedef struct
{
    float landmarks[kPoints];
    float presence;
    float handedness;
    float shape[kPoints];
    float milliseconds;
} CardboardXRLandmarks;

static os_unfair_lock s_Lock = OS_UNFAIR_LOCK_INIT;
static bool s_Asked;
static int s_State = kLoading;
// Held for as long as the app runs, however this file's memory is managed.
static CFTypeRef s_Model;
static CFTypeRef s_Input;
// Whether a picture is being looked at, and the last one's answer: 0 none yet, 1 there, -1 failed.
static bool s_Busy;
static int s_Answered;
static CardboardXRLandmarks s_Answer;

static dispatch_queue_t LandmarkQueue()
{
    static dispatch_queue_t queue;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        queue = dispatch_queue_create("CardboardXR.HandLandmarker",
            dispatch_queue_attr_make_with_qos_class(DISPATCH_QUEUE_SERIAL, QOS_CLASS_USER_INTERACTIVE, 0));
    });
    return queue;
}

static void SetState(int state)
{
    os_unfair_lock_lock(&s_Lock);
    s_State = state;
    os_unfair_lock_unlock(&s_Lock);
}

static bool CopyValues(id<MLFeatureProvider> answer, NSString* name, float* values, int count)
{
    MLMultiArray* array = [answer featureValueForName:name].multiArrayValue;
    if (array == nil || array.count != count)
        return false;
    for (int i = 0; i < count; i++)
        values[i] = [array objectAtIndexedSubscript:i].floatValue;
    return true;
}

// On the model's thread.
static bool Predict(CardboardXRLandmarks* landmarks)
{
    CFTimeInterval start = [NSProcessInfo processInfo].systemUptime;
    NSError* error = nil;
    MLDictionaryFeatureProvider* input = [[MLDictionaryFeatureProvider alloc]
        initWithDictionary:@{ @"image" : (__bridge MLMultiArray*)s_Input } error:&error];
    id<MLFeatureProvider> answer = input != nil ? [(__bridge MLModel*)s_Model predictionFromFeatures:input error:&error] : nil;
    if (answer == nil || !CopyValues(answer, @"landmarks", landmarks->landmarks, kPoints) ||
        !CopyValues(answer, @"presence", &landmarks->presence, 1) ||
        !CopyValues(answer, @"handedness", &landmarks->handedness, 1) ||
        !CopyValues(answer, @"shape", landmarks->shape, kPoints))
    {
        NSLog(@"[Hands] The Core ML hand model failed: %@", error);
        return false;
    }
    landmarks->milliseconds = (float)(([NSProcessInfo processInfo].systemUptime - start) * 1000.0);
    return true;
}

// Compiles and loads the model file, once. CardboardXR_HandLandmarkerState says when it's ready.
extern "C" void CardboardXR_HandLandmarkerLoad(const char* path)
{
    if (s_Asked || path == NULL)
        return;
    s_Asked = true;
    // As a file URL, copied now: the caller's string is gone by the time the block runs.
    CFTypeRef file = CFBridgingRetain([NSURL fileURLWithPath:[NSString stringWithUTF8String:path]]);
    dispatch_async(LandmarkQueue(), ^{
        @autoreleasepool
        {
            NSError* error = nil;
            NSURL* compiled = [MLModel compileModelAtURL:(__bridge NSURL*)file error:&error];
            CFRelease(file);
            MLModelConfiguration* configuration = [[MLModelConfiguration alloc] init];
            // Not the GPU, which draws the view.
            if (@available(iOS 16.0, *))
                configuration.computeUnits = MLComputeUnitsCPUAndNeuralEngine;
            else
                configuration.computeUnits = MLComputeUnitsAll;
            MLModel* model = compiled != nil ? [MLModel modelWithContentsOfURL:compiled configuration:configuration error:&error] : nil;
            MLMultiArray* input = model != nil
                ? [[MLMultiArray alloc] initWithShape:@[ @3, @(kSize), @(kSize) ] dataType:MLMultiArrayDataTypeFloat32 error:&error] : nil;
            if (input == nil)
            {
                NSLog(@"[Hands] The Core ML hand model didn't load: %@", error);
                SetState(kFailed);
                return;
            }
            s_Model = CFBridgingRetain(model);
            s_Input = CFBridgingRetain(input);
            // The first look is slow, so it's at nothing.
            memset(input.dataPointer, 0, sizeof(float) * 3 * kSize * kSize);
            CardboardXRLandmarks first;
            SetState(Predict(&first) ? kReady : kFailed);
        }
    });
}

extern "C" int CardboardXR_HandLandmarkerState()
{
    os_unfair_lock_lock(&s_Lock);
    int state = s_State;
    os_unfair_lock_unlock(&s_Lock);
    return state;
}

// Starts on a picture: kSize rows of kSize pixels of red, green and blue, 0 to 1. Returns 0 if it can't, as when it's
// still at the last one.
extern "C" int CardboardXR_HandLandmarkerLook(const float* pixels)
{
    os_unfair_lock_lock(&s_Lock);
    bool can = s_State == kReady && !s_Busy;
    if (can)
    {
        s_Busy = true;
        s_Answered = 0;
    }
    os_unfair_lock_unlock(&s_Lock);
    if (!can)
        return 0;
    // The model wants all the red first, then green, then blue. Nothing else touches the input while it isn't busy.
    float* planes = (float*)((__bridge MLMultiArray*)s_Input).dataPointer;
    const int count = kSize * kSize;
    for (int i = 0; i < count; i++)
    {
        planes[i] = pixels[i * 3];
        planes[count + i] = pixels[i * 3 + 1];
        planes[2 * count + i] = pixels[i * 3 + 2];
    }
    dispatch_async(LandmarkQueue(), ^{
        @autoreleasepool
        {
            CardboardXRLandmarks landmarks;
            bool good = Predict(&landmarks);
            os_unfair_lock_lock(&s_Lock);
            if (good)
                s_Answer = landmarks;
            s_Answered = good ? 1 : -1;
            s_Busy = false;
            os_unfair_lock_unlock(&s_Lock);
        }
    });
    return 1;
}

// The answer about the last picture: 1 if it's there, 0 if not yet, -1 if the model failed on it.
extern "C" int CardboardXR_HandLandmarkerTake(float* landmarks, float* presence, float* handedness, float* shape, float* milliseconds)
{
    os_unfair_lock_lock(&s_Lock);
    int answered = s_Answered;
    if (answered == 1)
    {
        memcpy(landmarks, s_Answer.landmarks, sizeof(s_Answer.landmarks));
        memcpy(shape, s_Answer.shape, sizeof(s_Answer.shape));
        *presence = s_Answer.presence;
        *handedness = s_Answer.handedness;
        *milliseconds = s_Answer.milliseconds;
    }
    os_unfair_lock_unlock(&s_Lock);
    return answered;
}
