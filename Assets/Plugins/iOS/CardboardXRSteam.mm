// Steam from a gaming PC, for SteamNative.cs. What talks to the PC is a framework of its own in the app (Native/Steam), loaded when it's first needed, so that an app built without it still builds
// and runs.

#import <Foundation/Foundation.h>
#include <dlfcn.h>
#include <string.h>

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
        Find(library, "CardboardSteam_Number", s_Pc.Number) && Find(library, "CardboardSteam_Detail", s_Pc.Detail) && Find(library, "CardboardSteam_TailscaleIsOn", s_Pc.TailscaleIsOn) && Find(library, "CardboardSteam_Text", s_Pc.Text);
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
