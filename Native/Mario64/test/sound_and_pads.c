// Tries sdl.c on any computer:
//   cc -I Native/Mario64/shim -I Native/Mario64 Native/Mario64/sdl.c Native/Mario64/test/sound_and_pads.c -lm && ./a.out
#include <SDL2/SDL.h>
#include <math.h>
#include <stdio.h>
#include "cardboard_mario.h"

void mario_note_problem(const char *problem) { (void) problem; }

static int s_Failed;
static void Check(int right, const char *what) {
    printf("%s: %s\n", right ? "ok" : "WRONG", what);
    s_Failed += !right;
}

int main(void) {
    SDL_GameController *pad = SDL_GameControllerOpen(0);
    CardboardMario_Pad((1 << 0) | (1 << 6) | (1 << 8) | (1 << 9) | (1 << 16), 1.0f, 1.0f, -2.0f, -0.5f);
    Check(SDL_GameControllerGetButton(pad, SDL_CONTROLLER_BUTTON_A) && !SDL_GameControllerGetButton(pad, SDL_CONTROLLER_BUTTON_B), "A and not B");
    Check(SDL_GameControllerGetButton(pad, SDL_CONTROLLER_BUTTON_START) && !SDL_GameControllerGetButton(pad, SDL_CONTROLLER_BUTTON_BACK), "+ is Start, - is the app's");
    Check(SDL_GameControllerGetButton(pad, SDL_CONTROLLER_BUTTON_DPAD_RIGHT), "right");
    Check(SDL_GameControllerGetAxis(pad, SDL_CONTROLLER_AXIS_TRIGGERLEFT) == 32767 && SDL_GameControllerGetAxis(pad, SDL_CONTROLLER_AXIS_TRIGGERRIGHT) == 0, "ZL and not ZR");
    Check(SDL_GameControllerGetAxis(pad, SDL_CONTROLLER_AXIS_LEFTX) == 32767 && SDL_GameControllerGetAxis(pad, SDL_CONTROLLER_AXIS_LEFTY) == -32767, "up is negative");
    Check(SDL_GameControllerGetAxis(pad, SDL_CONTROLLER_AXIS_RIGHTX) == -32767 && SDL_GameControllerGetAxis(pad, SDL_CONTROLLER_AXIS_RIGHTY) > 16000, "past the end is the end");

    // A second of a 440 Hz tone, made 1066 at a time as the game does and taken 1024 at a time at 48 kHz as Unity does.
    static int16_t made[1066 * 2];
    static float taken[1024 * 2];
    float loudest = 0.0f, jump = 0.0f, last = 0.0f;
    int crossings = 0, frames = 0;
    long at = 0;
    while (frames < 48000) {
        while (mario_queued_sound() < 1600) {
            for (int i = 0; i < 1066; i++, at++) {
                made[2 * i] = (int16_t) (16000.0 * sin(at * 2.0 * 3.14159265358979 * 440.0 / MARIO_RATE));
                made[2 * i + 1] = (int16_t) -made[2 * i];
            }
            mario_queue_sound(made, 1066);
        }
        CardboardMario_Sound(taken, 1024, 2, 48000);
        for (int i = 0; i < 1024; i++) {
            float now = taken[2 * i];
            if (fabsf(now) > loudest) { loudest = fabsf(now); }
            if (fabsf(now - last) > jump) { jump = fabsf(now - last); }
            if (last < 0.0f && now >= 0.0f) { crossings++; }
            if (fabsf(now + taken[2 * i + 1]) > 0.001f) { Check(0, "left and right are each their own"); return 1; }
            last = now;
        }
        frames += 1024;
    }
    Check(abs(crossings - 440 * frames / 48000) <= 2, "the same pitch");
    Check(loudest > 0.47f && loudest < 0.49f, "as loud");
    Check(jump < 0.03f, "no clicks");

    // Nothing more comes: it fades to silence, and starts again when there is.
    for (int i = 0; i < 20; i++) { CardboardMario_Sound(taken, 1024, 2, 48000); }
    Check(fabsf(taken[2047]) < 0.001f && mario_queued_sound() == 0, "silent once it runs out");
    for (int i = 0; i < 40; i++) { mario_queue_sound(made, 1066); }
    Check(mario_queued_sound() == 8192, "never more than there's room for");
    printf(s_Failed ? "%d wrong\n" : "All right\n", s_Failed);
    return s_Failed;
}
