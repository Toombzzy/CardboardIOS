// Plays a game file in an emulator on a computer, with the code the phone runs, and writes its last picture (.ppm), to see
// that they work together. Windows' emulators are at https://buildbot.libretro.com/nightly/windows/x86_64/latest/.
//   play <emulator> <game> <folder for saves> <picture> [seconds] [name=value ...]
#include "../../../Assets/Plugins/iOS/CardboardXRConsoles.cpp"

static bool s_Failed;

static void Check(bool passed, const char* what)
{
    printf("%s %s\n", passed ? "ok  " : "FAIL", what);
    s_Failed |= !passed;
}

// To the next sixtieth of a second, exactly.
static void Sleep60th()
{
    double until = (floor(Now() * 60) + 1) / 60;
    while (Now() < until)
    {
        timespec time = { 0, 500000 };
        if (until - Now() > 0.003)
            nanosleep(&time, NULL);
    }
}

#ifdef _WIN32
extern "C" __declspec(dllimport) unsigned __stdcall timeBeginPeriod(unsigned);
#endif

int main(int count, char** arguments)
{
#ifdef _WIN32
    // Or it sleeps 1/64 of a second at a time.
    timeBeginPeriod(1);
#endif
    if (count < 5)
        return 2;
    double seconds = count > 5 ? atof(arguments[5]) : 5;
    std::string options;
    for (int i = 6; i < count; i++)
        options += std::string(arguments[i]) + "\n";
    // Twice, since the app plays one game after another.
    for (int round = 0; round < 2; round++)
    {
        Check(CardboardXR_ConsoleStart(arguments[1], arguments[2], arguments[3], arguments[3], options.c_str()), "starts");
        Check(!CardboardXR_ConsoleStart(arguments[1], arguments[2], arguments[3], arguments[3], ""), "won't start another meanwhile");
        for (int i = 0; i < 600 && CardboardXR_ConsoleState() == Loading; i++)
            Sleep60th();
        if (CardboardXR_ConsoleState() != Running)
        {
            printf("FAIL %s\n", CardboardXR_ConsoleProblem());
            return 1;
        }
        std::vector<uint8_t> pixels(2048 * 1024 * 4);
        std::vector<float> sound(800 * 2);
        int size[2], pictures = 0;
        float aspect, loudest = 0;
        double from = Now();
        while (Now() - from < seconds)
        {
            // Start, now and then, and a touch in the middle of the lower half.
            bool press = (int)((Now() - from) * 2) % 4 == 3;
            CardboardXR_ConsolePad(press ? 1 << 8 : 0, 0, 0, 0, 0);
            CardboardXR_ConsoleTouch(0.5f, 0.75f, press);
            pictures += CardboardXR_ConsoleFrame(pixels.data(), (int)pixels.size(), size, &aspect);
            CardboardXR_ConsoleSound(sound.data(), 800, 2, 48000);
            for (float each : sound)
                loudest = fmaxf(loudest, fabsf(each));
            Sleep60th();
        }
        double took = Now() - from;
        printf("     %d by %d, shape %.3f, %.1f pictures a second, loudest %.3f, %g sound samples a second, %d settings\n", size[0], size[1], aspect,
            pictures / took, loudest, s_Rate.load(), (int)s_Options.size());
        Check(pictures / took > 25, "makes pictures");
        if (round == 0)
        {
            FILE* file = fopen(arguments[4], "wb");
            fprintf(file, "P6 %d %d 255\n", size[0], size[1]);
            for (int y = size[1] - 1; y >= 0; y--)
                for (int x = 0; x < size[0]; x++)
                    fwrite(&pixels[(size_t)(y * size[0] + x) * 4], 1, 3, file);
            fclose(file);
            for (auto& each : s_Options)
                if (each.first.find("melonds") == 0)
                    printf("     %s=%s\n", each.first.c_str(), each.second.c_str());
        }
        CardboardXR_ConsolePause(1);
        for (int i = 0; i < 10; i++)
            Sleep60th();
        CardboardXR_ConsoleFrame(pixels.data(), (int)pixels.size(), size, &aspect);
        for (int i = 0; i < 10; i++)
            Sleep60th();
        Check(!CardboardXR_ConsoleFrame(pixels.data(), (int)pixels.size(), size, &aspect), "stands still while paused");
        // As the game writing to its cartridge's battery would.
        uint8_t* battery = (uint8_t*)s_Core.get_memory_data(RETRO_MEMORY_SAVE_RAM);
        size_t saves = s_Core.get_memory_size(RETRO_MEMORY_SAVE_RAM);
        printf("     %d bytes to save\n", (int)saves);
        if (saves > 0 && round == 0)
            memcpy(battery, "saved", 5);
        else if (saves > 0)
            Check(memcmp(battery, "saved", 5) == 0, "has what was saved before");
        CardboardXR_ConsoleStop();
        for (int i = 0; i < 300 && CardboardXR_ConsoleState() != Off; i++)
            Sleep60th();
        Check(CardboardXR_ConsoleState() == Off, "ends");
    }
    return s_Failed;
}
