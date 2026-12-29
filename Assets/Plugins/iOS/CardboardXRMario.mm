// Mario 64, for MarioNative.cs. The game is a framework of its own in the app (Native/Mario64), loaded when it's first
// opened, so that an app built without it still builds and runs. This also gives Unity the game's pictures as Metal
// textures.

#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#include <dlfcn.h>
#include <string.h>

extern "C" id<MTLDevice> UnityGetMetalDevice(void);

// Native/Mario64/cardboard_mario.h
static struct
{
    void (*Start)(const char*);
    int (*State)(void);
    const char* (*Problem)(void);
    void (*Pause)(int);
    int (*TakeQuit)(void);
    void (*Pad)(int, float, float, float, float);
    int (*Frame)(void);
    void* (*Surface)(int);
    int (*Surfaces)(void);
    void (*Sound)(float*, int, int, int);
} s_Game;
static bool s_Loaded;
static NSMutableDictionary<NSNumber*, id<MTLTexture>>* s_Textures;

static NSString* GamePath()
{
    return [NSBundle.mainBundle.privateFrameworksPath stringByAppendingPathComponent:@"Mario64.framework/Mario64"];
}

template <typename T> static bool Find(void* library, const char* name, T& function)
{
    function = (T)dlsym(library, name);
    if (function == NULL)
        NSLog(@"[Mario] %s is missing", name);
    return function != NULL;
}

extern "C" int CardboardXR_MarioIsBuilt()
{
    return [NSFileManager.defaultManager fileExistsAtPath:GamePath()];
}

// Whether it started, or had already.
extern "C" int CardboardXR_MarioStart(const char* folder)
{
    if (!s_Loaded)
    {
        void* library = dlopen(GamePath().UTF8String, RTLD_NOW | RTLD_LOCAL);
        if (library == NULL)
        {
            NSLog(@"[Mario] Couldn't load the game: %s", dlerror());
            return 0;
        }
        s_Loaded = Find(library, "CardboardMario_Start", s_Game.Start) && Find(library, "CardboardMario_State", s_Game.State) &&
            Find(library, "CardboardMario_Problem", s_Game.Problem) && Find(library, "CardboardMario_Pause", s_Game.Pause) &&
            Find(library, "CardboardMario_TakeQuit", s_Game.TakeQuit) && Find(library, "CardboardMario_Pad", s_Game.Pad) &&
            Find(library, "CardboardMario_Frame", s_Game.Frame) && Find(library, "CardboardMario_Surface", s_Game.Surface) &&
            Find(library, "CardboardMario_Surfaces", s_Game.Surfaces) && Find(library, "CardboardMario_Sound", s_Game.Sound);
        if (!s_Loaded)
            return 0;
        s_Textures = [[NSMutableDictionary alloc] init];
    }
    s_Game.Start(folder);
    return 1;
}

extern "C" int CardboardXR_MarioState() { return s_Loaded ? s_Game.State() : 0; }

// Unity frees what it's given with free().
extern "C" char* CardboardXR_MarioProblem() { return strdup(s_Loaded ? s_Game.Problem() : ""); }

extern "C" void CardboardXR_MarioPause(int paused)
{
    if (s_Loaded)
        s_Game.Pause(paused);
}

extern "C" int CardboardXR_MarioTakeQuit() { return s_Loaded ? s_Game.TakeQuit() : 0; }

extern "C" void CardboardXR_MarioPad(int buttons, float leftX, float leftY, float rightX, float rightY)
{
    if (s_Loaded)
        s_Game.Pad(buttons, leftX, leftY, rightX, rightY);
}

extern "C" int CardboardXR_MarioFrame() { return s_Loaded ? s_Game.Frame() : -1; }

// One of the pictures as an MTLTexture, which is kept: there are only a few.
extern "C" void* CardboardXR_MarioTexture(int index, int width, int height)
{
    if (!s_Loaded)
        return NULL;
    id<MTLTexture> texture = s_Textures[@(index)];
    if (texture == nil)
    {
        IOSurfaceRef surface = (IOSurfaceRef)s_Game.Surface(index);
        if (surface == NULL)
            return NULL;
        // Its colors are as for a screen, and Unity works in linear ones.
        MTLTextureDescriptor* like = [MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatBGRA8Unorm_sRGB
            width:(NSUInteger)width height:(NSUInteger)height mipmapped:NO];
        like.usage = MTLTextureUsageShaderRead;
        like.storageMode = MTLStorageModeShared;
        texture = [UnityGetMetalDevice() newTextureWithDescriptor:like iosurface:surface plane:0];
        if (texture == nil)
        {
            NSLog(@"[Mario] No texture for picture %d", index);
            return NULL;
        }
        s_Textures[@(index)] = texture;
    }
    return (__bridge void*)texture;
}

// On Unity's sound thread, which only asks once the game has started.
extern "C" void CardboardXR_MarioSound(float* samples, int frames, int channels, int rate)
{
    if (s_Loaded)
        s_Game.Sound(samples, frames, channels, rate);
}
