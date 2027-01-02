// Steam from a gaming PC, for SteamNative.cs. What talks to the PC is a framework of its own in the app (Native/Steam), loaded when it's first needed, so that an app built without it still builds
// and runs.

#import <CoreVideo/CoreVideo.h>
#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#include <dlfcn.h>
#include <string.h>

extern "C" id<MTLDevice> UnityGetMetalDevice(void);

// Native/Steam/cardboard_steam.h
static struct
{
    void (*Look)(const char*, int);
    void (*Pair)(void);
    void (*Cancel)(void);
    void (*Forget)(void);
    int (*State)(void);
    int (*Problem)(void);
    int (*Detail)(void);
    int (*TailscaleIsOn)(void);
    int (*Number)(int);
    char* (*Text)(int);
    void (*Play)(int, int, int, int, int);
    void (*Leave)(void);
    int (*Stream)(void);
    int (*StreamProblem)(void);
    int (*StreamDetail)(void);
    void* (*Picture)(void);
    void (*Sound)(float*, int, int, int);
    void (*Plug)(int);
    void (*Pad)(int, int, int, float, float, float, float);
    void (*Point)(float, float);
    void (*Press)(int);
    void (*Stats)(float*, int);
} s_Pc;
static bool s_Loaded;

static NSString* SteamPath()
{
    return [NSBundle.mainBundle.privateFrameworksPath stringByAppendingPathComponent:@"Steam.framework/Steam"];
}

template <typename T> static bool Find(void* library, const char* name, T& function)
{
    function = (T)dlsym(library, name);
    if (function == NULL)
        NSLog(@"[Steam] %s is missing", name);
    return function != NULL;
}

// Whether it's in this copy of the app and could be loaded.
extern "C" int CardboardXR_SteamIsBuilt()
{
    static bool tried;
    if (tried)
        return s_Loaded;
    tried = true;
    void* library = dlopen(SteamPath().UTF8String, RTLD_NOW | RTLD_LOCAL);
    if (library == NULL)
    {
        NSLog(@"[Steam] Couldn't load it: %s", dlerror());
        return 0;
    }
    s_Loaded = Find(library, "CardboardSteam_Look", s_Pc.Look) && Find(library, "CardboardSteam_Pair", s_Pc.Pair) && Find(library, "CardboardSteam_Cancel", s_Pc.Cancel) &&
        Find(library, "CardboardSteam_Forget", s_Pc.Forget) && Find(library, "CardboardSteam_State", s_Pc.State) && Find(library, "CardboardSteam_Problem", s_Pc.Problem) &&
        Find(library, "CardboardSteam_Number", s_Pc.Number) && Find(library, "CardboardSteam_Detail", s_Pc.Detail) && Find(library, "CardboardSteam_TailscaleIsOn", s_Pc.TailscaleIsOn) &&
        Find(library, "CardboardSteam_Text", s_Pc.Text) && Find(library, "CardboardSteam_Play", s_Pc.Play) && Find(library, "CardboardSteam_Leave", s_Pc.Leave) &&
        Find(library, "CardboardSteam_Stream", s_Pc.Stream) && Find(library, "CardboardSteam_StreamProblem", s_Pc.StreamProblem) &&
        Find(library, "CardboardSteam_StreamDetail", s_Pc.StreamDetail) && Find(library, "CardboardSteam_Picture", s_Pc.Picture) && Find(library, "CardboardSteam_Sound", s_Pc.Sound) &&
        Find(library, "CardboardSteam_Plug", s_Pc.Plug) && Find(library, "CardboardSteam_Pad", s_Pc.Pad) && Find(library, "CardboardSteam_Point", s_Pc.Point) && Find(library, "CardboardSteam_Press", s_Pc.Press) &&
        Find(library, "CardboardSteam_Stats", s_Pc.Stats);
    return s_Loaded;
}

extern "C" void CardboardXR_SteamLook(const char* host, int port)
{
    if (s_Loaded)
        s_Pc.Look(host, port);
}

extern "C" void CardboardXR_SteamPair()
{
    if (s_Loaded)
        s_Pc.Pair();
}

extern "C" void CardboardXR_SteamCancel()
{
    if (s_Loaded)
        s_Pc.Cancel();
}

extern "C" void CardboardXR_SteamForget()
{
    if (s_Loaded)
        s_Pc.Forget();
}

extern "C" int CardboardXR_SteamState() { return s_Loaded ? s_Pc.State() : 0; }
extern "C" int CardboardXR_SteamProblem() { return s_Loaded ? s_Pc.Problem() : 0; }
extern "C" int CardboardXR_SteamDetail() { return s_Loaded ? s_Pc.Detail() : 0; }
extern "C" int CardboardXR_SteamTailscaleIsOn() { return s_Loaded ? s_Pc.TailscaleIsOn() : 0; }
extern "C" int CardboardXR_SteamNumber(int what) { return s_Loaded ? s_Pc.Number(what) : 0; }

// Unity frees what it's given with free().
extern "C" char* CardboardXR_SteamText(int what) { return s_Loaded ? s_Pc.Text(what) : strdup(""); }

// ---- The stream

extern "C" void CardboardXR_SteamPlay(int app, int width, int height, int perSecond, int kilobits)
{
    if (s_Loaded)
        s_Pc.Play(app, width, height, perSecond, kilobits);
}

extern "C" void CardboardXR_SteamLeave()
{
    if (s_Loaded)
        s_Pc.Leave();
}

extern "C" int CardboardXR_SteamStream() { return s_Loaded ? s_Pc.Stream() : 0; }
extern "C" int CardboardXR_SteamStreamProblem() { return s_Loaded ? s_Pc.StreamProblem() : 0; }
extern "C" int CardboardXR_SteamStreamDetail() { return s_Loaded ? s_Pc.StreamDetail() : 0; }

// Those the graphics chip may still be drawing, the newest last.
static const int k_Kept = 5;
static CVMetalTextureRef s_Kept[k_Kept];
static CVMetalTextureCacheRef s_Cache;

static void Keep(CVMetalTextureRef texture)
{
    if (s_Kept[0] != NULL)
        CFRelease(s_Kept[0]);
    for (int i = 1; i < k_Kept; i++)
        s_Kept[i - 1] = s_Kept[i];
    s_Kept[k_Kept - 1] = texture;
}

// Once for every frame: the picture that's due as an MTLTexture, which is the video chip's own memory, or NULL to go on with the last one. It stays good for the next few.
extern "C" void* CardboardXR_SteamPicture(int* width, int* height)
{
    CVPixelBufferRef picture = s_Loaded ? (CVPixelBufferRef)s_Pc.Picture() : NULL;
    if (picture == NULL)
        return NULL;
    if (s_Cache == NULL && CVMetalTextureCacheCreate(kCFAllocatorDefault, NULL, UnityGetMetalDevice(), NULL, &s_Cache) != kCVReturnSuccess)
        NSLog(@"[Steam] No cache for the pictures");
    CVMetalTextureRef made = NULL;
    *width = (int)CVPixelBufferGetWidth(picture);
    *height = (int)CVPixelBufferGetHeight(picture);
    // Its colors are as for a screen, and Unity works in linear ones.
    if (s_Cache != NULL)
        CVMetalTextureCacheCreateTextureFromImage(kCFAllocatorDefault, s_Cache, picture, NULL, MTLPixelFormatBGRA8Unorm_sRGB, (size_t)*width, (size_t)*height, 0, &made);
    CVPixelBufferRelease(picture);
    if (made == NULL)
        return NULL;
    Keep(made);
    return (__bridge void*)CVMetalTextureGetTexture(made);
}

// Once Unity shows none of them any more.
extern "C" void CardboardXR_SteamDropPictures()
{
    for (int i = 0; i < k_Kept; i++)
        Keep(NULL);
    if (s_Cache != NULL)
        CVMetalTextureCacheFlush(s_Cache, 0);
}

// On Unity's sound thread, which only asks once it's loaded.
extern "C" void CardboardXR_SteamSound(float* samples, int frames, int channels, int rate)
{
    if (s_Loaded)
        s_Pc.Sound(samples, frames, channels, rate);
}

extern "C" void CardboardXR_SteamPlug(int kind)
{
    if (s_Loaded)
        s_Pc.Plug(kind);
}

extern "C" void CardboardXR_SteamPad(int buttons, int leftTrigger, int rightTrigger, float leftX, float leftY, float rightX, float rightY)
{
    if (s_Loaded)
        s_Pc.Pad(buttons, leftTrigger, rightTrigger, leftX, leftY, rightX, rightY);
}

extern "C" void CardboardXR_SteamPoint(float x, float y)
{
    if (s_Loaded)
        s_Pc.Point(x, y);
}

extern "C" void CardboardXR_SteamPress(int down)
{
    if (s_Loaded)
        s_Pc.Press(down);
}

extern "C" void CardboardXR_SteamStats(float* into, int count)
{
    if (s_Loaded)
        s_Pc.Stats(into, count);
}
