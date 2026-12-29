// Mario 64 inside CardboardXR: what its framework offers the app (CardboardXRMario.mm loads it), and what its own
// files share. The game runs on a thread of its own and draws into pictures that Unity shows on a window.
#pragma once
#include <stdbool.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#define MARIO_EXPORT __attribute__((visibility("default")))

// The picture: as wide for its height as the view a full-screen window fills (DemoManager.k_FullAcross and k_FullUp).
#define MARIO_WIDTH 1408
#define MARIO_HEIGHT 960
// The sound the game makes, two channels.
#define MARIO_RATE 32000

enum { MARIO_OFF, MARIO_RUNNING, MARIO_ENDED };

// Starts the game with its saves and the ROM in this folder. Once for as long as the app is open: it keeps its state
// all over, so it can only be paused, not started again.
MARIO_EXPORT void CardboardMario_Start(const char *folder);
MARIO_EXPORT int CardboardMario_State(void);
// Why it ended, or empty.
MARIO_EXPORT const char *CardboardMario_Problem(void);
MARIO_EXPORT void CardboardMario_Pause(int paused);
// Whether Quit was picked in the game's menu since last asked.
MARIO_EXPORT int CardboardMario_TakeQuit(void);
// The app's controllers as one: PadButtons in Controllers.cs, and the sticks from -1 to 1, up positive.
MARIO_EXPORT void CardboardMario_Pad(int buttons, float leftX, float leftY, float rightX, float rightY);
// Which picture is newest, or -1 before the first, and lets the game draw the next: once each of Unity's frames.
MARIO_EXPORT int CardboardMario_Frame(void);
// A picture's IOSurfaceRef.
MARIO_EXPORT void *CardboardMario_Surface(int index);
MARIO_EXPORT int CardboardMario_Surfaces(void);
// Fills stereo sound at the given rate, silent when there's none. On Unity's sound thread.
MARIO_EXPORT void CardboardMario_Sound(float *samples, int frames, int channels, int rate);

// Between the framework's own files.
void mario_end(const char *problem) __attribute__((noreturn));
void mario_note_problem(const char *problem);
// Holds the game here while it's paused or the app is in the background.
void mario_wait_while_paused(void);
void mario_queue_sound(const int16_t *samples, int frames);
int mario_queued_sound(void);
int mario_main(int argc, char **argv);

#ifdef __cplusplus
}
#endif
