// What the port asks of SDL (shim/SDL2/SDL.h), answered from what the app hands over, and the sound on its way from
// the game to Unity. Plain C, so that it can be tried on any computer (test/sound_and_pads.c).
#include <SDL2/SDL.h>
#include <math.h>
#include <stdatomic.h>
#include <stdio.h>
#include <time.h>
#include "cardboard_mario.h"

// ---- Controllers ----

static _Atomic int s_Buttons;
static _Atomic int s_Axes[4];

static int Axis(float value) {
    if (!(value > -1.0f)) { value = -1.0f; }
    if (value > 1.0f) { value = 1.0f; }
    return (int) (value * 32767.0f);
}

void CardboardMario_Pad(int buttons, float leftX, float leftY, float rightX, float rightY) {
    atomic_store(&s_Buttons, buttons);
    // SDL's sticks are positive downward.
    atomic_store(&s_Axes[0], Axis(leftX));
    atomic_store(&s_Axes[1], Axis(-leftY));
    atomic_store(&s_Axes[2], Axis(rightX));
    atomic_store(&s_Axes[3], Axis(-rightY));
}

// PadButtons in Controllers.cs, by SDL's numbers. - and Home stay the app's.
static const int k_Bits[SDL_CONTROLLER_BUTTON_MAX] = {
    [SDL_CONTROLLER_BUTTON_A] = 1 << 0,
    [SDL_CONTROLLER_BUTTON_B] = 1 << 1,
    [SDL_CONTROLLER_BUTTON_X] = 1 << 2,
    [SDL_CONTROLLER_BUTTON_Y] = 1 << 3,
    [SDL_CONTROLLER_BUTTON_LEFTSHOULDER] = 1 << 4,
    [SDL_CONTROLLER_BUTTON_RIGHTSHOULDER] = 1 << 5,
    [SDL_CONTROLLER_BUTTON_START] = 1 << 8,
    [SDL_CONTROLLER_BUTTON_LEFTSTICK] = 1 << 11,
    [SDL_CONTROLLER_BUTTON_RIGHTSTICK] = 1 << 12,
    [SDL_CONTROLLER_BUTTON_DPAD_UP] = 1 << 13,
    [SDL_CONTROLLER_BUTTON_DPAD_DOWN] = 1 << 14,
    [SDL_CONTROLLER_BUTTON_DPAD_LEFT] = 1 << 15,
    [SDL_CONTROLLER_BUTTON_DPAD_RIGHT] = 1 << 16,
};

static int s_Controller;

SDL_bool SDL_IsGameController(int index) { return index == 0 ? SDL_TRUE : SDL_FALSE; }
SDL_GameController *SDL_GameControllerOpen(int index) { return index == 0 ? (SDL_GameController *) &s_Controller : NULL; }
void SDL_GameControllerClose(SDL_GameController *controller) { (void) controller; }
SDL_bool SDL_GameControllerGetAttached(SDL_GameController *controller) { return controller ? SDL_TRUE : SDL_FALSE; }
void SDL_GameControllerUpdate(void) {}

Sint16 SDL_GameControllerGetAxis(SDL_GameController *controller, int axis) {
    (void) controller;
    // The triggers are only pressed or not (ZL and ZR).
    if (axis == SDL_CONTROLLER_AXIS_TRIGGERLEFT) { return atomic_load(&s_Buttons) & (1 << 6) ? 32767 : 0; }
    if (axis == SDL_CONTROLLER_AXIS_TRIGGERRIGHT) { return atomic_load(&s_Buttons) & (1 << 7) ? 32767 : 0; }
    return axis >= 0 && axis < 4 ? (Sint16) atomic_load(&s_Axes[axis]) : 0;
}

Uint8 SDL_GameControllerGetButton(SDL_GameController *controller, int button) {
    (void) controller;
    return button >= 0 && button < SDL_CONTROLLER_BUTTON_MAX && (atomic_load(&s_Buttons) & k_Bits[button]) != 0;
}

SDL_bool SDL_GameControllerHasRumble(SDL_GameController *controller) { (void) controller; return SDL_FALSE; }
int SDL_GameControllerRumble(SDL_GameController *controller, Uint16 low, Uint16 high, Uint32 ms) {
    (void) controller; (void) low; (void) high; (void) ms;
    return -1;
}
int SDL_GameControllerAddMappingsFromRW(SDL_RWops *from, int close) { (void) from; (void) close; return -1; }
SDL_RWops *SDL_RWFromConstMem(const void *memory, int size) { (void) memory; (void) size; return NULL; }

int SDL_NumJoysticks(void) { return 1; }
const char *SDL_JoystickNameForIndex(int index) { (void) index; return "CardboardXR controller"; }
SDL_Joystick *SDL_JoystickOpen(int index) { (void) index; return NULL; }
void SDL_JoystickClose(SDL_Joystick *joystick) { (void) joystick; }
int SDL_JoystickNumAxes(SDL_Joystick *joystick) { (void) joystick; return 0; }
int SDL_JoystickNumButtons(SDL_Joystick *joystick) { (void) joystick; return 0; }
Sint16 SDL_JoystickGetAxis(SDL_Joystick *joystick, int axis) { (void) joystick; (void) axis; return 0; }
Uint8 SDL_JoystickGetButton(SDL_Joystick *joystick, int button) { (void) joystick; (void) button; return 0; }

SDL_Haptic *SDL_HapticOpen(int index) { (void) index; return NULL; }
void SDL_HapticClose(SDL_Haptic *haptic) { (void) haptic; }
int SDL_HapticRumbleSupported(SDL_Haptic *haptic) { (void) haptic; return 0; }
int SDL_HapticRumbleInit(SDL_Haptic *haptic) { (void) haptic; return -1; }
int SDL_HapticRumblePlay(SDL_Haptic *haptic, float strength, Uint32 ms) { (void) haptic; (void) strength; (void) ms; return -1; }
int SDL_HapticRumbleStop(SDL_Haptic *haptic) { (void) haptic; return -1; }

// ---- Mouse and keyboard ----

static Uint32 NoMouse(int *x, int *y) {
    if (x) { *x = 0; }
    if (y) { *y = 0; }
    return 0;
}
Uint32 SDL_GetMouseState(int *x, int *y) { return NoMouse(x, y); }
Uint32 SDL_GetRelativeMouseState(int *x, int *y) { return NoMouse(x, y); }
int SDL_SetRelativeMouseMode(SDL_bool enabled) { (void) enabled; return 0; }
const char *SDL_GetScancodeName(SDL_Scancode code) { (void) code; return ""; }
SDL_Keycode SDL_GetKeyFromScancode(SDL_Scancode code) { (void) code; return 0; }
const char *SDL_GetKeyName(SDL_Keycode key) { (void) key; return ""; }

// ---- The rest ----

static Uint32 s_Started;

int SDL_Init(Uint32 flags) { return SDL_InitSubSystem(flags); }
int SDL_InitSubSystem(Uint32 flags) {
    if (flags & SDL_INIT_HAPTIC) { return -1; }
    s_Started |= flags;
    return 0;
}
void SDL_QuitSubSystem(Uint32 flags) { s_Started &= ~flags; }
Uint32 SDL_WasInit(Uint32 flags) { return flags ? s_Started & flags : s_Started; }
const char *SDL_GetError(void) { return ""; }
void SDL_free(void *memory) { free(memory); }
// The folder is always given (platform_ios_get_user_path).
char *SDL_GetPrefPath(const char *organization, const char *app) { (void) organization; (void) app; return NULL; }
SDL_bool SDL_SetHint(const char *name, const char *value) { (void) name; (void) value; return SDL_TRUE; }
int SDL_ShowSimpleMessageBox(Uint32 flags, const char *title, const char *message, SDL_Window *window) {
    (void) flags; (void) title; (void) window;
    mario_note_problem(message);
    return 0;
}
Uint64 SDL_GetPerformanceFrequency(void) { return 1000000000ull; }
Uint64 SDL_GetPerformanceCounter(void) {
    struct timespec now;
    clock_gettime(CLOCK_MONOTONIC, &now);
    return (Uint64) now.tv_sec * 1000000000ull + (Uint64) now.tv_nsec;
}

// ---- Sound ----

// One writes, the game, and one reads, Unity's sound thread, so counts are enough. A power of two, a quarter second.
#define k_Kept 8192
static int16_t s_Kept[k_Kept][2];
static _Atomic uint32_t s_Written;
static _Atomic uint32_t s_Read;
// How far the reader is between two of the game's samples, and the one before.
static double s_Between;
static float s_Last[2];

int mario_queued_sound(void) {
    return (int) (atomic_load(&s_Written) - atomic_load(&s_Read));
}

void mario_queue_sound(const int16_t *samples, int frames) {
    uint32_t written = atomic_load_explicit(&s_Written, memory_order_relaxed);
    int room = k_Kept - mario_queued_sound();
    if (frames > room) { frames = room; }
    for (int i = 0; i < frames; i++) {
        int16_t *to = s_Kept[(written + (uint32_t) i) % k_Kept];
        to[0] = samples[2 * i];
        to[1] = samples[2 * i + 1];
    }
    atomic_store_explicit(&s_Written, written + (uint32_t) frames, memory_order_release);
}

void CardboardMario_Sound(float *samples, int frames, int channels, int rate) {
    if (channels <= 0 || rate <= 0) { return; }
    uint32_t read = atomic_load_explicit(&s_Read, memory_order_relaxed);
    uint32_t written = atomic_load_explicit(&s_Written, memory_order_acquire);
    double step = (double) MARIO_RATE / rate;
    for (int i = 0; i < frames; i++) {
        s_Between += step;
        while (s_Between >= 1.0 && read != written) {
            const int16_t *from = s_Kept[read % k_Kept];
            s_Last[0] = from[0] / 32768.0f;
            s_Last[1] = from[1] / 32768.0f;
            read++;
            s_Between -= 1.0;
        }
        float out[2];
        if (read == written) {
            // None left: fades out, since stopping dead clicks.
            if (s_Between > 1.0) { s_Between = 1.0; }
            s_Last[0] *= 0.995f;
            s_Last[1] *= 0.995f;
            out[0] = s_Last[0];
            out[1] = s_Last[1];
        } else {
            const int16_t *next = s_Kept[read % k_Kept];
            float share = (float) s_Between;
            out[0] = s_Last[0] + (next[0] / 32768.0f - s_Last[0]) * share;
            out[1] = s_Last[1] + (next[1] / 32768.0f - s_Last[1]) * share;
        }
        for (int c = 0; c < channels; c++) {
            samples[i * channels + c] = channels == 1 ? (out[0] + out[1]) * 0.5f : c < 2 ? out[c] : 0.0f;
        }
    }
    atomic_store_explicit(&s_Read, read, memory_order_release);
}
