// Runs Mario 64 on a thread of its own and hands its pictures to Unity without copying them through the processor:
// the game draws with OpenGL ES, on a context of its own, into pictures that Unity's Metal reads (IOSurface).
//   It keeps Unity's time. Showing a picture waits for Unity to have taken the one before (CardboardMario_Frame), so
// the game draws 60 a second as the app does. Paused, or with the app in the background, where iOS closes an app that
// draws, it waits in between two pictures.
#import <CoreVideo/CoreVideo.h>
#import <Foundation/Foundation.h>
#import <OpenGLES/EAGL.h>
#import <OpenGLES/ES3/gl.h>
#import <OpenGLES/ES3/glext.h>
#import <UIKit/UIKit.h>
#include <dlfcn.h>
#include <pthread.h>
#include <stdatomic.h>
#include "cardboard_mario.h"

void mario_save_settings(void);

// One shown, one that Unity's last frames may still be reading, one ready and one being drawn.
#define k_Pictures 4
#define k_Samples 4
// The game goes on without Unity after this long, so that its clock doesn't stop with a slow frame.
#define k_MostWait (50 * NSEC_PER_MSEC)
#define k_StackBytes (16 * 1024 * 1024)

static EAGLContext* s_Context;
static CVPixelBufferRef s_Pictures[k_Pictures];
static GLuint s_Targets[k_Pictures];
static GLuint s_Drawing;
static int s_Next;
static _Atomic int s_Newest = -1;
static dispatch_semaphore_t s_Taken;

static _Atomic int s_State = MARIO_OFF;
static pthread_t s_Thread;
static char s_Folder[1024];
static char s_Problem[1024];
static _Atomic bool s_Quit;

static pthread_mutex_t s_Lock = PTHREAD_MUTEX_INITIALIZER;
static pthread_cond_t s_Changed = PTHREAD_COND_INITIALIZER;
static bool s_Paused;
static bool s_Background;
static bool s_Waiting;

// ---- Ending ----

void mario_note_problem(const char* problem)
{
    strlcpy(s_Problem, problem == NULL ? "" : problem, sizeof(s_Problem));
    NSLog(@"[Mario] %s", s_Problem);
}

// Instead of exit(), which would close the whole app. The game's other threads only stop.
void mario_end(const char* problem)
{
    if (problem != NULL && s_Problem[0] == 0)
        mario_note_problem(problem);
    pthread_mutex_lock(&s_Lock);
    s_Waiting = true;
    pthread_cond_broadcast(&s_Changed);
    pthread_mutex_unlock(&s_Lock);
    atomic_store(&s_State, MARIO_ENDED);
    if (pthread_equal(pthread_self(), s_Thread))
        [EAGLContext setCurrentContext:nil];
    pthread_exit(NULL);
}

// The port is compiled to call this one for exit().
void mario_exit(int code)
{
    mario_end(code == 0 ? NULL : "Mario 64 stopped because of a problem.");
}

// And its menu's Quit this one: the window closes, and the game waits for it to open again.
void mario_quit(void)
{
    atomic_store(&s_Quit, true);
}

// ---- Pausing ----

void mario_wait_while_paused(void)
{
    pthread_mutex_lock(&s_Lock);
    if (s_Paused || s_Background)
    {
        glFinish();
        s_Waiting = true;
        pthread_cond_broadcast(&s_Changed);
        pthread_mutex_unlock(&s_Lock);
        mario_save_settings();
        pthread_mutex_lock(&s_Lock);
        while (s_Paused || s_Background)
            pthread_cond_wait(&s_Changed, &s_Lock);
        s_Waiting = false;
    }
    pthread_mutex_unlock(&s_Lock);
}

void CardboardMario_Pause(int paused)
{
    pthread_mutex_lock(&s_Lock);
    s_Paused = paused != 0;
    pthread_cond_broadcast(&s_Changed);
    pthread_mutex_unlock(&s_Lock);
}

// iOS gives an app going to the background until this returns to stop drawing.
static void SetBackground(bool background)
{
    pthread_mutex_lock(&s_Lock);
    s_Background = background;
    pthread_cond_broadcast(&s_Changed);
    struct timespec until;
    clock_gettime(CLOCK_REALTIME, &until);
    until.tv_sec += 2;
    while (background && !s_Waiting && atomic_load(&s_State) == MARIO_RUNNING)
    {
        if (pthread_cond_timedwait(&s_Changed, &s_Lock, &until) != 0)
            break;
    }
    pthread_mutex_unlock(&s_Lock);
}

// ---- Pictures ----

static void CopyTo(int picture)
{
    glBindFramebuffer(GL_READ_FRAMEBUFFER, s_Drawing);
    glBindFramebuffer(GL_DRAW_FRAMEBUFFER, s_Targets[picture]);
    glBlitFramebuffer(0, 0, MARIO_WIDTH, MARIO_HEIGHT, 0, 0, MARIO_WIDTH, MARIO_HEIGHT, GL_COLOR_BUFFER_BIT, GL_NEAREST);
}

// What the game draws on, before it's copied to a picture. False if that doesn't work with this many samples.
static bool MakeDrawing(GLsizei samples)
{
    while (glGetError() != GL_NO_ERROR) {}
    GLuint buffers[2];
    glGenRenderbuffers(2, buffers);
    glGenFramebuffers(1, &s_Drawing);
    glBindFramebuffer(GL_FRAMEBUFFER, s_Drawing);
    glBindRenderbuffer(GL_RENDERBUFFER, buffers[0]);
    glRenderbufferStorageMultisample(GL_RENDERBUFFER, samples, GL_RGBA8, MARIO_WIDTH, MARIO_HEIGHT);
    glFramebufferRenderbuffer(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_RENDERBUFFER, buffers[0]);
    glBindRenderbuffer(GL_RENDERBUFFER, buffers[1]);
    glRenderbufferStorageMultisample(GL_RENDERBUFFER, samples, GL_DEPTH_COMPONENT24, MARIO_WIDTH, MARIO_HEIGHT);
    glFramebufferRenderbuffer(GL_FRAMEBUFFER, GL_DEPTH_ATTACHMENT, GL_RENDERBUFFER, buffers[1]);
    if (glCheckFramebufferStatus(GL_FRAMEBUFFER) == GL_FRAMEBUFFER_COMPLETE)
    {
        CopyTo(0);
        if (glGetError() == GL_NO_ERROR)
        {
            glBindFramebuffer(GL_FRAMEBUFFER, s_Drawing);
            NSLog(@"[Mario] Drawing %d by %d with %d samples", MARIO_WIDTH, MARIO_HEIGHT, (int)samples);
            return true;
        }
    }
    glDeleteFramebuffers(1, &s_Drawing);
    glDeleteRenderbuffers(2, buffers);
    return false;
}

static bool MakePictures(void)
{
    NSDictionary* attributes = @{
        (id)kCVPixelBufferIOSurfacePropertiesKey: @{},
        (id)kCVPixelBufferOpenGLESCompatibilityKey: @YES,
        (id)kCVPixelBufferMetalCompatibilityKey: @YES,
    };
    CVOpenGLESTextureCacheRef cache = NULL;
    if (CVOpenGLESTextureCacheCreate(kCFAllocatorDefault, NULL, s_Context, NULL, &cache) != kCVReturnSuccess)
        return false;
    glGenFramebuffers(k_Pictures, s_Targets);
    for (int i = 0; i < k_Pictures; i++)
    {
        if (CVPixelBufferCreate(kCFAllocatorDefault, MARIO_WIDTH, MARIO_HEIGHT, kCVPixelFormatType_32BGRA,
                (__bridge CFDictionaryRef)attributes, &s_Pictures[i]) != kCVReturnSuccess)
            return false;
        // Kept for good, like the pictures: the game never lets go of its screen.
        CVOpenGLESTextureRef texture = NULL;
        if (CVOpenGLESTextureCacheCreateTextureFromImage(kCFAllocatorDefault, cache, s_Pictures[i], NULL, GL_TEXTURE_2D,
                GL_RGBA, MARIO_WIDTH, MARIO_HEIGHT, GL_BGRA_EXT, GL_UNSIGNED_BYTE, 0, &texture) != kCVReturnSuccess)
            return false;
        GLuint name = CVOpenGLESTextureGetName(texture);
        glBindTexture(GL_TEXTURE_2D, name);
        glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);
        glBindFramebuffer(GL_FRAMEBUFFER, s_Targets[i]);
        glFramebufferTexture2D(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_TEXTURE_2D, name, 0);
        if (glCheckFramebufferStatus(GL_FRAMEBUFFER) != GL_FRAMEBUFFER_COMPLETE)
            return false;
    }
    glBindTexture(GL_TEXTURE_2D, 0);

    // With smooth edges if the phone can turn them into a picture like these, or without.
    return MakeDrawing(k_Samples) || MakeDrawing(0);
}

void mario_screen_init(void)
{
    s_Context = [[EAGLContext alloc] initWithAPI:kEAGLRenderingAPIOpenGLES3];
    if (s_Context == nil || ![EAGLContext setCurrentContext:s_Context] || !MakePictures())
        mario_end("Mario 64 couldn't set up its screen.");
}

// A frame is drawn: puts it in the next picture for Unity.
void mario_screen_show(void)
{
    // Blitting would be cut to the last part the game drew in.
    GLboolean cut = glIsEnabled(GL_SCISSOR_TEST);
    glDisable(GL_SCISSOR_TEST);
    CopyTo(s_Next);
    // The game leaves parts see-through, which would show the room.
    glColorMask(GL_FALSE, GL_FALSE, GL_FALSE, GL_TRUE);
    glClearColor(0, 0, 0, 1);
    glClear(GL_COLOR_BUFFER_BIT);
    glColorMask(GL_TRUE, GL_TRUE, GL_TRUE, GL_TRUE);
    const GLenum done[] = { GL_COLOR_ATTACHMENT0, GL_DEPTH_ATTACHMENT };
    glInvalidateFramebuffer(GL_READ_FRAMEBUFFER, 2, done);
    glBindFramebuffer(GL_FRAMEBUFFER, s_Drawing);
    if (cut)
        glEnable(GL_SCISSOR_TEST);
    // Unity could otherwise show it half drawn: Metal doesn't wait for OpenGL.
    glFinish();
    atomic_store(&s_Newest, s_Next);
    s_Next = (s_Next + 1) % k_Pictures;
    dispatch_semaphore_wait(s_Taken, dispatch_time(DISPATCH_TIME_NOW, k_MostWait));
}

int CardboardMario_Frame(void)
{
    if (atomic_load(&s_State) != MARIO_RUNNING)
        return atomic_load(&s_Newest);
    // Never more than one waiting, or the game would run ahead after a pause.
    dispatch_semaphore_wait(s_Taken, DISPATCH_TIME_NOW);
    dispatch_semaphore_signal(s_Taken);
    return atomic_load(&s_Newest);
}

void* CardboardMario_Surface(int index)
{
    return index < 0 || index >= k_Pictures || s_Pictures[index] == NULL ? NULL : CVPixelBufferGetIOSurface(s_Pictures[index]);
}

int CardboardMario_Surfaces(void)
{
    return k_Pictures;
}

// ---- Starting ----

static void* Run(void* unused)
{
    @autoreleasepool
    {
        pthread_setname_np("Mario 64");
        // Straight into a game for one: the port's menu of servers is for playing with others.
        char* arguments[] = { "mario", "--savepath", s_Folder, "--skip-update-check", "--server", "7777", "--playercount", "1", NULL };
        mario_main((int)(sizeof(arguments) / sizeof(arguments[0])) - 1, arguments);
        mario_end("Mario 64 couldn't start.");
    }
    return NULL;
}

void CardboardMario_Start(const char* folder)
{
    if (atomic_load(&s_State) != MARIO_OFF || folder == NULL)
        return;
    strlcpy(s_Folder, folder, sizeof(s_Folder));
    s_Taken = dispatch_semaphore_create(0);
    NSNotificationCenter* center = NSNotificationCenter.defaultCenter;
    [center addObserverForName:UIApplicationWillResignActiveNotification object:nil queue:nil usingBlock:^(NSNotification* note) { SetBackground(true); }];
    [center addObserverForName:UIApplicationDidBecomeActiveNotification object:nil queue:nil usingBlock:^(NSNotification* note) { SetBackground(false); }];

    atomic_store(&s_State, MARIO_RUNNING);
    pthread_attr_t attributes;
    pthread_attr_init(&attributes);
    // A phone's other threads get half a megabyte; the port expects a main thread's.
    pthread_attr_setstacksize(&attributes, k_StackBytes);
    pthread_attr_setdetachstate(&attributes, PTHREAD_CREATE_DETACHED);
    pthread_attr_set_qos_class_np(&attributes, QOS_CLASS_USER_INTERACTIVE, 0);
    if (pthread_create(&s_Thread, &attributes, Run, NULL) != 0)
    {
        mario_note_problem("Mario 64 couldn't start.");
        atomic_store(&s_State, MARIO_ENDED);
    }
    pthread_attr_destroy(&attributes);
}

int CardboardMario_State(void)
{
    return atomic_load(&s_State);
}

const char* CardboardMario_Problem(void)
{
    return s_Problem;
}

int CardboardMario_TakeQuit(void)
{
    return atomic_exchange(&s_Quit, false);
}

// ---- What the port asks of the phone (its platform_ios.m) ----

// As many as the app draws, whatever the screen could.
unsigned int platform_ios_get_refresh_rate(void) { return 60; }
const char* platform_ios_get_user_path(void) { return s_Folder; }
float platform_ios_get_keyboard_height(void) { return 0; }
float platform_ios_get_safe_area_left(void) { return 0; }
void platform_ios_init_keyboard_observer(void) {}
void platform_ios_open_folder(const char* path) {}
// The app only starts the game once it has seen the ROM, so this is one the game turned down.
void platform_ios_open_rom_picker(void) { mario_end("Mario 64 couldn't read your game file."); }
bool platform_ios_is_picker_active(void) { return false; }

// The port looks for its own files, such as its languages, beside its program: that's this framework, not the app.
int mario_program_path(char* path, uint32_t* size)
{
    Dl_info info;
    if (dladdr((void*)&CardboardMario_Start, &info) == 0 || strlcpy(path, info.dli_fname, *size) >= *size)
        return -1;
    return 1;
}
