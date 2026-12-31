// The port's sound and window, in place of its audio_sdl.c and gfx_sdl.c, and what the app's menu needs of the game.
// Drawing and threads are in screen.m.
#include <stdio.h>
#include <unistd.h>
#include "pc/audio/audio_api.h"
#include "pc/configfile.h"
#include "pc/controller/controller_bind_mapping.h"
#include "pc/gfx/gfx_window_manager_api.h"
#include "pc/pc_main.h"
#include "cardboard_mario.h"

void mario_screen_init(void);
void mario_screen_show(void);

// ---- Sound ----

// The game makes 33 ms of sound at a time and Unity takes 21 ms, or 43 at half the rate: this much waiting, 75 ms, covers a late frame too.
#define k_Wanted 2400
#define k_Most 6000

static bool SoundInit(void) { return true; }
static int SoundBuffered(void) { return mario_queued_sound(); }
static int SoundWanted(void) { return k_Wanted; }
static void SoundPlay(const uint8_t *samples, size_t bytes) {
    if (mario_queued_sound() < k_Most) { mario_queue_sound((const int16_t *) samples, (int) (bytes / 4)); }
}
static void SoundShutdown(void) {}

struct AudioAPI audio_sdl = { SoundInit, SoundBuffered, SoundWanted, SoundPlay, SoundShutdown };

// ---- Window ----

static void Init(const char *title) {
    (void) title;
    mario_screen_init();
    controller_bind_init();
}
static void SetKeyboard(kb_callback_t down, kb_callback_t up, void (*allUp)(void), void (*text)(char *), void (*editing)(char *, int)) {
    (void) down; (void) up; (void) allUp; (void) text; (void) editing;
}
static void SetScroll(void (*scrolled)(float, float)) { (void) scrolled; }
static void MainLoop(void (*once)(void)) { once(); }
static void Dimensions(uint32_t *width, uint32_t *height) {
    if (width) { *width = MARIO_WIDTH; }
    if (height) { *height = MARIO_HEIGHT; }
}
static void HandleEvents(void) { configWindow.settings_changed = false; }
static bool StartFrame(void) { return true; }
static void ShowFrame(void) {
    mario_screen_show();
    mario_wait_while_paused();
}
static void Nothing(void) {}
static double Time(void) { return 0.0; }
static char *Clipboard(void) { static char s_Empty[1]; return s_Empty; }
static void SetClipboard(const char *text) { (void) text; }
static void SetCursor(bool visible) { (void) visible; }
static void Delay(unsigned int ms) { usleep(ms * 1000); }
static int MaxMsaa(void) { return 0; }
static void SetTitle(const char *title) { (void) title; }
static bool HasFocus(void) { return true; }

struct GfxWindowManagerAPI gfx_sdl = {
    .init = Init,
    .set_keyboard_callbacks = SetKeyboard,
    .set_scroll_callback = SetScroll,
    .main_loop = MainLoop,
    .get_dimensions = Dimensions,
    .handle_events = HandleEvents,
    .start_frame = StartFrame,
    .swap_buffers_begin = ShowFrame,
    .swap_buffers_end = Nothing,
    .get_time = Time,
    .shutdown = Nothing,
    .start_text_input = Nothing,
    .stop_text_input = Nothing,
    .get_clipboard_text = Clipboard,
    .set_clipboard_text = SetClipboard,
    .set_cursor_visible = SetCursor,
    .delay = Delay,
    .get_max_msaa = MaxMsaa,
    .set_window_title = SetTitle,
    .reset_window_title = Nothing,
    .has_focus = HasFocus,
};

bool gfx_sdl_check_opengl_compatibility(void) { return true; }
bool gfx_sdl_hidpi_supported(void) { return false; }
void gfx_sdl_get_hidpi_scale(float *x, float *y) {
    if (x) { *x = 1.0f; }
    if (y) { *y = 1.0f; }
}

// The port only saves its settings as it exits, which it never does here.
void mario_save_settings(void) {
    if (gGameInited) { configfile_save(configfile_name()); }
}
