// In screen.m's place where there's no Xcode (build.py --check), so that linking shows whether anything else is missing.
#include <stdlib.h>
#include "cardboard_mario.h"

void mario_screen_init(void) {}
void mario_screen_show(void) {}
void mario_wait_while_paused(void) {}
void mario_note_problem(const char *problem) { (void) problem; }
void mario_end(const char *problem) { (void) problem; abort(); }
void mario_exit(int code) { exit(code); }
void mario_quit(void) {}
void mario_save_settings(void);
MARIO_EXPORT void CardboardMario_Start(const char *folder) {
    char *arguments[] = { "mario", "--savepath", (char *) folder, NULL };
    mario_main(3, arguments);
    mario_save_settings();
}
unsigned int platform_ios_get_refresh_rate(void) { return 60; }
const char *platform_ios_get_user_path(void) { return ""; }
float platform_ios_get_keyboard_height(void) { return 0; }
float platform_ios_get_safe_area_left(void) { return 0; }
void platform_ios_init_keyboard_observer(void) {}
void platform_ios_open_folder(const char *path) { (void) path; }
void platform_ios_open_rom_picker(void) {}
bool platform_ios_is_picker_active(void) { return false; }
int mario_program_path(char *path, uint32_t *size) { (void) path; (void) size; return -1; }
