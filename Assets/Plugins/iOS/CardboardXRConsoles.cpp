// Plays console games, for ConsoleNative.cs: loads an emulator that speaks libretro (libretro.h), the plug-in interface
// that RetroArch's emulators share, and runs one game in it on a thread of its own. One console is much like another
// from here: it's given buttons, and gives pictures and sound.
//   The emulators aren't part of this. They're frameworks put in the app after it's built (Native/Consoles/build.py).
//   Nothing here is the iPhone's own, so that Native/Consoles/test can run it on a computer.
#include "libretro.h"
// Its functions are found while running.
#define VK_NO_PROTOTYPES
#include "libretro_vulkan.h"
#include <math.h>
#include <pthread.h>
#ifdef __APPLE__
#include <mach/mach.h>
#include <pthread/qos.h>
#endif
#include <stdarg.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>
#include <atomic>
#include <deque>
#include <map>
#include <set>
#include <string>
#include <vector>
#ifdef _WIN32
#include <windows.h>
#define sleep(seconds) Sleep((seconds) * 1000)
#define dlopen(path, how) ((void*)LoadLibraryA(path))
#define dlsym(library, name) ((void*)GetProcAddress((HMODULE)(library), name))
#define dlclose(library) FreeLibrary((HMODULE)(library))
#define dlerror() "it can't be loaded"
#else
#include <dlfcn.h>
#include <fcntl.h>
#include <sys/mman.h>
#include <unistd.h>
#endif

namespace
{
    // In seconds, from any moment.
    double Now();

#include "CardboardXRConsolesVulkan.h"

    enum { Off, Loading, Running, Failed };

    // An emulator expects a main thread's room.
    const size_t k_StackBytes = 16 * 1024 * 1024;
    // The rate at which Unity asks for pictures.
    const double k_AppRate = 60.0;
    // How much sound is kept ready, in seconds, on top of twice what Unity takes at a time, so that a late frame isn't heard. With less than
    // the second of these the game doesn't wait for the next picture to be asked for.
    const double k_SoundAhead = 0.035;
    const double k_SoundShort = 0.03;
    // Each time that wasn't enough, more is kept from then on, by this much up to this much, and less again after this long without trouble, in seconds. A hot phone is
    // late more often, and its music crackled: a little later is never noticed, and a gap always is.
    const double k_SoundMore = 0.02, k_SoundMost = 0.1, k_SoundCalm = 30;
    // A game that runs slower than it should has its sound played as much slower, down to this, rather than drawn out again and again, which crackles.
    const double k_SlowestSound = 0.8;
    // Pictures made early for their sound, one after another, before one waits its turn.
    const int k_MostEarly = 3;
    // Without anything new for this long, in seconds, it goes quiet. Until then what was just heard is drawn out.
    const double k_SoundGone = 0.15;
    const double k_SaveSeconds = 3.0;
    // Pictures no wider than this are doubled, so that their pixels stay crisp when Unity smooths them.
    const unsigned k_Doubled = 400;

    struct Core
    {
        void* library;
        void (*set_environment)(retro_environment_t);
        void (*set_video_refresh)(retro_video_refresh_t);
        void (*set_audio_sample)(retro_audio_sample_t);
        void (*set_audio_sample_batch)(retro_audio_sample_batch_t);
        void (*set_input_poll)(retro_input_poll_t);
        void (*set_input_state)(retro_input_state_t);
        void (*init)(void);
        void (*deinit)(void);
        void (*get_system_info)(retro_system_info*);
        void (*get_system_av_info)(retro_system_av_info*);
        void (*set_controller_port_device)(unsigned, unsigned);
        void (*run)(void);
        bool (*load_game)(const retro_game_info*);
        void (*unload_game)(void);
        void* (*get_memory_data)(unsigned);
        size_t (*get_memory_size)(unsigned);
    };

    Core s_Core;
    std::atomic<int> s_State{Off};
    std::string s_CorePath, s_GamePath, s_SaveFolder, s_SystemFolder;
    // For an emulator that draws with the graphics chip: how it's told that the chip is ready, and how it wants it.
    retro_hw_render_callback s_Hardware;
    const retro_hw_render_context_negotiation_interface_vulkan* s_Negotiation;
    // The last thing the emulator said, which is why if it then doesn't go on.
    std::string s_Message;
    // It has no game to play after all.
    bool s_IsEmpty;
    // An emulator that stopped for good in the middle of a game. It can't be ended, nor started again before the app is.
    std::string s_Stuck;
    std::map<std::string, std::string> s_Options;
    // One of them was changed while the game runs (Ease). Only on the game's thread, as they are then.
    bool s_HasNewOptions;

    // Guards what follows, up to the pictures.
    pthread_mutex_t s_Lock = PTHREAD_MUTEX_INITIALIZER;
    pthread_cond_t s_Changed = PTHREAD_COND_INITIALIZER;
    bool s_Paused, s_Stop;
    // Pictures Unity has asked for since the last one was made.
    int s_Asked;
    std::string s_Problem;

    pthread_mutex_t s_PictureLock = PTHREAD_MUTEX_INITIALIZER;
    std::vector<uint32_t> s_Picture;
    unsigned s_Width, s_Height;
    bool s_IsNew;
    std::atomic<float> s_Aspect{0};
    retro_pixel_format s_Format;

    std::atomic<int> s_Buttons{0};
    std::atomic<float> s_Sticks[4];
    std::atomic<int> s_TouchX{0}, s_TouchY{0}, s_Touching{0};

    double Now()
    {
        timespec now;
        clock_gettime(CLOCK_MONOTONIC, &now);
        return now.tv_sec + now.tv_nsec * 1e-9;
    }

    void Log(const char* words) { fprintf(stderr, "[Consoles] %s\n", words); }

    void Fail(const std::string& problem)
    {
        Log(problem.c_str());
        pthread_mutex_lock(&s_Lock);
        s_Problem = problem;
        pthread_mutex_unlock(&s_Lock);
    }

    // Waits for something to change, at most this long. With s_Lock held.
    void Wait(double seconds)
    {
        timespec until;
        clock_gettime(CLOCK_REALTIME, &until);
        double whole = floor(seconds);
        until.tv_sec += (time_t)whole;
        until.tv_nsec += (long)((seconds - whole) * 1e9);
        if (until.tv_nsec >= 1000000000L)
        {
            until.tv_sec++;
            until.tv_nsec -= 1000000000L;
        }
        pthread_cond_timedwait(&s_Changed, &s_Lock, &until);
    }

    // ---- Sound ----

    // Written by the game's thread and read by Unity's sound thread, left and right in turn.
    const uint32_t k_Ring = 1 << 15;
    // What was heard last stays this long in it, to be drawn out from.
    const uint32_t k_Past = 1 << 13;
    int16_t s_Ring[k_Ring][2];
    int16_t s_Fade[1024][2];
    std::atomic<uint32_t> s_Written{0}, s_Read{0};
    std::atomic<double> s_Rate{0};
    // Between two of the game's samples, and what was last heard, to fade from.
    double s_Between;
    bool s_Filling = true;
    float s_Heard[2];
    // How much Unity takes at a time, in the game's samples, and when it last did.
    std::atomic<double> s_Block{0}, s_TakenAt{0};
    // What had been written when it last looked, and how much has been taken since that grew.
    uint32_t s_LastWritten;
    double s_SinceNew;
    // How often it was drawn out, and went quiet, for the test and the log.
    std::atomic<int> s_Drawn{0}, s_Quiet{0};
    // How much more is kept ready than at first, in seconds, and for how long that has been enough.
    std::atomic<double> s_More{0};
    double s_Calm;
    // How fast the game makes its sound, of how fast it should, and since when and from where that's being measured.
    std::atomic<double> s_Speed{1};
    double s_MeasuredAt;
    uint32_t s_MeasuredFrom;

    double SoundWanted() { return s_Rate * (k_SoundAhead + s_More) + 2 * s_Block; }

    // Twice a second. Once enough is ready again it's played faster, whatever was measured: the game goes by how much is ready, and would stay slow with it.
    void MeasureSpeed(uint32_t written, double from, bool isEnough)
    {
        double now = Now(), took = now - s_MeasuredAt;
        if (took < 0.5)
            return;
        // After a pause there's nothing to go by.
        if (took < 1 && from > 0)
        {
            double made = (written - s_MeasuredFrom) / (took * from), speed = s_Speed;
            if (isEnough || made > 0.97)
                speed = fmin(1, speed + 0.03);
            else
                speed += 0.3 * (fmax(k_SlowestSound, made) - speed);
            s_Speed = speed;
        }
        else
        {
            s_Speed = 1;
        }
        s_MeasuredAt = now;
        s_MeasuredFrom = written;
    }

    // What the log says of how the game runs: pictures, how long they took altogether and the longest, in seconds, and how many were early.
    std::atomic<int> s_Runs{0}, s_Early{0}, s_Helpers{0};
    std::atomic<double> s_Took{0}, s_Longest{0};

    // Whether the game should go on at once, or its sound would run out.
    bool IsSoundShort()
    {
        if (s_Rate <= 0 || Now() - s_TakenAt > 0.2)
            return false;
        uint32_t ready = s_Written.load(std::memory_order_acquire) - s_Read.load(std::memory_order_acquire);
        return ready < s_Block + s_Rate * (k_SoundShort + s_More);
    }

    float Sample(uint32_t at, int side) { return s_Ring[at % k_Ring][side] / 32768.0f; }

    // Makes what's there last longer, by going back to where it sounded the most like now, so that neither its pitch changes nor anything clicks:
    // the end of what was heard goes over into it. Returns how far back that is, or 0 without enough to go by.
    uint32_t DrawOut(uint32_t read, uint32_t ready, double from)
    {
        const uint32_t least = (uint32_t)(from * 0.005), most = (uint32_t)(from * 0.02), window = (uint32_t)(from * 0.004);
        if (read < most + window + 1 || window < 8)
            return 0;
        uint32_t best = 0;
        float closest = 0;
        for (uint32_t back = least; back <= most; back++)
        {
            float off = 0, loud = 1e-6f;
            for (uint32_t i = 0; i < window; i += 2)
            {
                float a = Sample(read - window + i, 0) + Sample(read - window + i, 1), b = Sample(read - window + i - back, 0) + Sample(read - window + i - back, 1);
                off += (a - b) * (a - b);
                loud += a * a + b * b;
            }
            if (best == 0 || off / loud < closest)
            {
                best = back;
                closest = off / loud;
            }
        }
        // What's still ready fades over into what's there. Only this thread reads it, and the game writes past it.
        const uint32_t over = ready < window ? ready : window;
        for (uint32_t i = 0; i < over; i++)
        {
            float share = (i + 1.0f) / (over + 1);
            for (int side = 0; side < 2; side++)
            {
                int16_t* into = &s_Ring[(read + i) % k_Ring][side];
                s_Fade[i][side] = (int16_t)(*into * (1 - share) + s_Ring[(read + i - best) % k_Ring][side] * share);
            }
        }
        for (uint32_t i = 0; i < over; i++)
            for (int side = 0; side < 2; side++)
                s_Ring[(read + i - best) % k_Ring][side] = s_Fade[i][side];
        return best;
    }

    size_t OnSoundBatch(const int16_t* data, size_t frames)
    {
        uint32_t written = s_Written.load(std::memory_order_relaxed);
        uint32_t room = k_Ring - 1 - k_Past - (written - s_Read.load(std::memory_order_acquire));
        // Any more would only be heard late.
        uint32_t count = frames < room ? (uint32_t)frames : room;
        for (uint32_t i = 0; i < count; i++)
        {
            s_Ring[(written + i) % k_Ring][0] = data[i * 2];
            s_Ring[(written + i) % k_Ring][1] = data[i * 2 + 1];
        }
        s_Written.store(written + count, std::memory_order_release);
        return frames;
    }

    void OnSound(int16_t left, int16_t right)
    {
        int16_t both[2] = { left, right };
        OnSoundBatch(both, 1);
    }

    // ---- Pictures ----

    void OnPicture(const void* data, unsigned width, unsigned height, size_t pitch)
    {
        if (data == RETRO_HW_FRAME_BUFFER_VALID)
        {
            if (Gpu::s_IsOn)
                Gpu::OnPicture(width, height);
            return;
        }
        // Those that draw with the chip only find out whether the game opens once it's ready, and then have this to say so.
        if (data == NULL && width == 0 && Gpu::s_IsOn)
            s_IsEmpty = true;
        // Nothing new to show.
        if (data == NULL || width == 0 || height == 0)
            return;
        unsigned scale = width <= k_Doubled ? 2 : 1;
        pthread_mutex_lock(&s_PictureLock);
        s_Width = width * scale;
        s_Height = height * scale;
        s_Picture.resize((size_t)s_Width * s_Height);
        for (unsigned y = 0; y < height; y++)
        {
            const uint8_t* from = (const uint8_t*)data + y * pitch;
            // Unity's first row is the bottom one. Its bytes are red, green, blue and alpha.
            uint32_t* to = &s_Picture[(size_t)(s_Height - scale * (y + 1)) * s_Width];
            for (unsigned x = 0; x < width; x++)
            {
                uint32_t r, g, b;
                if (s_Format == RETRO_PIXEL_FORMAT_XRGB8888)
                {
                    uint32_t c = ((const uint32_t*)from)[x];
                    r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255;
                }
                else
                {
                    uint32_t c = ((const uint16_t*)from)[x];
                    bool is565 = s_Format == RETRO_PIXEL_FORMAT_RGB565;
                    r = is565 ? c >> 11 & 31 : c >> 10 & 31;
                    g = is565 ? c >> 5 & 63 : c >> 5 & 31;
                    b = c & 31;
                    r = r << 3 | r >> 2, b = b << 3 | b >> 2;
                    g = is565 ? g << 2 | g >> 4 : g << 3 | g >> 2;
                }
                uint32_t color = r | g << 8 | b << 16 | 0xFF000000u;
                for (unsigned i = 0; i < scale; i++)
                    to[x * scale + i] = color;
            }
            for (unsigned i = 1; i < scale; i++)
                memcpy(to + (size_t)i * s_Width, to, s_Width * sizeof(uint32_t));
        }
        s_IsNew = true;
        pthread_mutex_unlock(&s_PictureLock);
    }

    void SetShape(const retro_game_geometry& shape)
    {
        s_Aspect = shape.aspect_ratio > 0 ? shape.aspect_ratio : shape.base_height > 0 ? (float)shape.base_width / shape.base_height : 0;
    }

    // ---- Buttons ----

    // By libretro's numbers, the place of each in PadButtons.
    const int k_Buttons[] = { /*B*/ 1, /*Y*/ 3, /*Select*/ 9, /*Start*/ 8, /*Up*/ 13, /*Down*/ 14, /*Left*/ 15, /*Right*/ 16,
        /*A*/ 0, /*X*/ 2, /*L*/ 4, /*R*/ 5, /*L2*/ 6, /*R2*/ 7, /*L3*/ 11, /*R3*/ 12 };

    void OnPoll() {}

    int16_t OnButtons(unsigned port, unsigned device, unsigned index, unsigned id)
    {
        if (port != 0)
            return 0;
        switch (device & RETRO_DEVICE_MASK)
        {
            case RETRO_DEVICE_JOYPAD:
            {
                int held = 0, buttons = s_Buttons;
                for (int i = 0; i < 16; i++)
                    held |= (buttons >> k_Buttons[i] & 1) << i;
                return id == RETRO_DEVICE_ID_JOYPAD_MASK ? (int16_t)held : id < 16 ? held >> id & 1 : 0;
            }
            case RETRO_DEVICE_ANALOG:
            {
                if (index > RETRO_DEVICE_INDEX_ANALOG_RIGHT || id > RETRO_DEVICE_ID_ANALOG_Y)
                    return 0;
                float at = s_Sticks[index * 2 + id];
                return (int16_t)((id == RETRO_DEVICE_ID_ANALOG_Y ? -at : at) * 32767);
            }
            case RETRO_DEVICE_POINTER:
                if (index != 0)
                    return 0;
                return id == RETRO_DEVICE_ID_POINTER_X ? (int16_t)s_TouchX : id == RETRO_DEVICE_ID_POINTER_Y ? (int16_t)s_TouchY :
                    id == RETRO_DEVICE_ID_POINTER_PRESSED || id == RETRO_DEVICE_ID_POINTER_COUNT ? (int16_t)s_Touching : 0;
        }
        return 0;
    }

    // ---- What the emulator asks for ----

    void OnLog(retro_log_level level, const char* format, ...)
    {
        if (level < RETRO_LOG_WARN)
            return;
        char words[512];
        va_list rest;
        va_start(rest, format);
        vsnprintf(words, sizeof(words), format, rest);
        va_end(rest);
        words[strcspn(words, "\r\n")] = 0;
        Log(words);
    }

    // Its settings start at its own defaults, but for those asked for in CardboardXR_ConsoleStart.
    void AddOption(const char* key, const char* value)
    {
        if (key != NULL && value != NULL)
            s_Options.emplace(key, value);
    }

    template <typename T> void AddOptions(const T* option)
    {
        for (; option != NULL && option->key != NULL; option++)
            AddOption(option->key, option->default_value != NULL ? option->default_value : option->values[0].value);
    }

    void OnMessage(const char* words)
    {
        Log(words);
        s_Message = words;
        // The 3DS's emulator says this over and over, and never comes back. So the game's thread rests here for good, and the rest of the app goes on.
        if (Gpu::s_IsOn && s_State == Running && strncmp(words, "Fatal Error", 11) == 0)
        {
            Fail("The game stopped working. Close the app and open it again to play it. What the emulator said: " + s_Message);
            s_Stuck = s_CorePath;
            s_State = Failed;
            while (true)
                sleep(3600);
        }
    }

    // Why a game didn't open, for its window.
    std::string WhyNot()
    {
        if (s_Message.find("crypted") != std::string::npos)
            return "This game file is still encrypted, as it is on the cartridge. The emulator needs a decrypted copy of your game.";
        std::string why = "This game file couldn't be opened. It may be damaged, or for another console.";
        return s_Message.empty() ? why : why + " What the emulator said: " + s_Message;
    }

    bool OnAsked(unsigned what, void* data)
    {
        switch (what)
        {
            case RETRO_ENVIRONMENT_GET_CAN_DUPE:
                *(bool*)data = true;
                return true;
            case RETRO_ENVIRONMENT_GET_SYSTEM_DIRECTORY:
                *(const char**)data = s_SystemFolder.c_str();
                return true;
            case RETRO_ENVIRONMENT_GET_SAVE_DIRECTORY:
                *(const char**)data = s_SaveFolder.c_str();
                return true;
            case RETRO_ENVIRONMENT_SET_PIXEL_FORMAT:
                s_Format = *(const retro_pixel_format*)data;
                return s_Format <= RETRO_PIXEL_FORMAT_RGB565;
            case RETRO_ENVIRONMENT_GET_LOG_INTERFACE:
                ((retro_log_callback*)data)->log = OnLog;
                return true;
            case RETRO_ENVIRONMENT_SET_MESSAGE:
                OnMessage(((const retro_message*)data)->msg);
                return true;
            case RETRO_ENVIRONMENT_SET_HW_RENDER:
                if (((const retro_hw_render_callback*)data)->context_type != RETRO_HW_CONTEXT_VULKAN)
                    return false;
                s_Hardware = *(const retro_hw_render_callback*)data;
                return true;
            case RETRO_ENVIRONMENT_SET_HW_RENDER_CONTEXT_NEGOTIATION_INTERFACE:
                if (((const retro_hw_render_context_negotiation_interface*)data)->interface_type != RETRO_HW_RENDER_CONTEXT_NEGOTIATION_INTERFACE_VULKAN)
                    return false;
                s_Negotiation = (const retro_hw_render_context_negotiation_interface_vulkan*)data;
                return true;
            case RETRO_ENVIRONMENT_GET_HW_RENDER_INTERFACE:
                *(const void**)data = Gpu::s_IsOn ? &Gpu::s_Interface : NULL;
                return Gpu::s_IsOn;
            case RETRO_ENVIRONMENT_SET_SYSTEM_AV_INFO:
                SetShape(((const retro_system_av_info*)data)->geometry);
                s_Rate = ((const retro_system_av_info*)data)->timing.sample_rate;
                return true;
            case RETRO_ENVIRONMENT_SET_GEOMETRY:
                SetShape(*(const retro_game_geometry*)data);
                return true;
            case RETRO_ENVIRONMENT_GET_INPUT_BITMASKS:
            case RETRO_ENVIRONMENT_SET_SUPPORT_NO_GAME:
            case RETRO_ENVIRONMENT_SET_INPUT_DESCRIPTORS:
            case RETRO_ENVIRONMENT_SET_CONTROLLER_INFO:
                return true;
            case RETRO_ENVIRONMENT_GET_INPUT_DEVICE_CAPABILITIES:
                *(uint64_t*)data = 1 << RETRO_DEVICE_JOYPAD | 1 << RETRO_DEVICE_ANALOG | 1 << RETRO_DEVICE_POINTER;
                return true;
            case RETRO_ENVIRONMENT_GET_CORE_OPTIONS_VERSION:
                *(unsigned*)data = 2;
                return true;
            case RETRO_ENVIRONMENT_SET_VARIABLES:
                for (const retro_variable* each = (const retro_variable*)data; each != NULL && each->key != NULL; each++)
                {
                    // "What it's called; default|another|another"
                    const char* values = each->value != NULL ? strchr(each->value, ';') : NULL;
                    if (values != NULL)
                    {
                        values += 1 + strspn(values + 1, " ");
                        AddOption(each->key, std::string(values, strcspn(values, "|")).c_str());
                    }
                }
                return true;
            case RETRO_ENVIRONMENT_SET_CORE_OPTIONS:
                AddOptions((const retro_core_option_definition*)data);
                return true;
            case RETRO_ENVIRONMENT_SET_CORE_OPTIONS_INTL:
                AddOptions(((const retro_core_options_intl*)data)->us);
                return true;
            case RETRO_ENVIRONMENT_SET_CORE_OPTIONS_V2:
                AddOptions(((const retro_core_options_v2*)data)->definitions);
                return true;
            case RETRO_ENVIRONMENT_SET_CORE_OPTIONS_V2_INTL:
                AddOptions(((const retro_core_options_v2_intl*)data)->us->definitions);
                return true;
            case RETRO_ENVIRONMENT_GET_VARIABLE:
            {
                retro_variable* asked = (retro_variable*)data;
                auto found = s_Options.find(asked->key != NULL ? asked->key : "");
                asked->value = found == s_Options.end() ? NULL : found->second.c_str();
                return asked->value != NULL;
            }
            case RETRO_ENVIRONMENT_GET_VARIABLE_UPDATE:
                *(bool*)data = s_HasNewOptions;
                s_HasNewOptions = false;
                return true;
            case RETRO_ENVIRONMENT_SHUTDOWN:
                pthread_mutex_lock(&s_Lock);
                s_Stop = true;
                pthread_mutex_unlock(&s_Lock);
                return true;
        }
        return false;
    }

    // ---- Saves ----

    // What's in the cartridge's battery, as last read from or written to its file.
    std::vector<uint8_t> s_Saved;

    std::string SavePath(const char* ending = ".srm")
    {
        size_t from = s_GamePath.find_last_of("/\\");
        std::string name = s_GamePath.substr(from == std::string::npos ? 0 : from + 1);
        return s_SaveFolder + "/" + name.substr(0, name.find_last_of('.')) + ending;
    }

    void ReadSave()
    {
        s_Saved.clear();
        uint8_t* memory = (uint8_t*)s_Core.get_memory_data(RETRO_MEMORY_SAVE_RAM);
        size_t size = s_Core.get_memory_size(RETRO_MEMORY_SAVE_RAM);
        if (memory == NULL || size == 0)
            return;
        if (FILE* file = fopen(SavePath().c_str(), "rb"))
        {
            std::vector<uint8_t> saved(size);
            size_t count = fread(saved.data(), 1, size, file);
            fclose(file);
            memcpy(memory, saved.data(), count);
        }
        s_Saved.assign(memory, memory + size);
    }

    // To another file first, so that the phone dying meanwhile can't spoil the last save.
    void WriteSave()
    {
        const uint8_t* memory = (const uint8_t*)s_Core.get_memory_data(RETRO_MEMORY_SAVE_RAM);
        size_t size = s_Core.get_memory_size(RETRO_MEMORY_SAVE_RAM);
        if (memory == NULL || size == 0 || (size == s_Saved.size() && memcmp(memory, s_Saved.data(), size) == 0))
            return;
        std::string path = SavePath(), fresh = path + ".new";
        FILE* file = fopen(fresh.c_str(), "wb");
        bool written = file != NULL && fwrite(memory, 1, size, file) == size;
        if (file != NULL)
            written = fclose(file) == 0 && written;
#ifdef _WIN32
        written = written && MoveFileExA(fresh.c_str(), path.c_str(), MOVEFILE_REPLACE_EXISTING);
#else
        written = written && rename(fresh.c_str(), path.c_str()) == 0;
#endif
        // Tried again next time if not.
        if (written)
            s_Saved.assign(memory, memory + size);
        else
            Log("The game couldn't be saved");
    }

    // ---- Running ----

    template <typename T> bool Find(const char* name, T& function)
    {
        function = (T)dlsym(s_Core.library, (std::string("retro_") + name).c_str());
        return function != NULL;
    }

    bool LoadCore()
    {
        s_Core = Core();
        s_Core.library = dlopen(s_CorePath.c_str(), RTLD_NOW | RTLD_LOCAL);
        if (s_Core.library == NULL)
        {
            Fail(std::string("This console's emulator couldn't be opened: ") + dlerror());
            return false;
        }
#define FIND(name) Find(#name, s_Core.name)
        if (FIND(set_environment) && FIND(set_video_refresh) && FIND(set_audio_sample) && FIND(set_audio_sample_batch) &&
            FIND(set_input_poll) && FIND(set_input_state) && FIND(init) && FIND(deinit) && FIND(get_system_info) &&
            FIND(get_system_av_info) && FIND(set_controller_port_device) && FIND(run) && FIND(load_game) && FIND(unload_game) &&
            FIND(get_memory_data) && FIND(get_memory_size))
            return true;
#undef FIND
        Fail("This console's emulator isn't one the app can use.");
        return false;
    }

    // The game file in memory. On the phone it's read as it's needed, since a DS game can be half a gigabyte.
    struct File
    {
        void* data = NULL;
        size_t size = 0;

        bool Open(const char* path)
        {
#ifdef _WIN32
            FILE* file = fopen(path, "rb");
            if (file == NULL)
                return false;
            fseek(file, 0, SEEK_END);
            size = ftell(file);
            rewind(file);
            data = malloc(size + 1);
            bool read = fread(data, 1, size, file) == size;
            fclose(file);
            return read && size > 0;
#else
            int file = open(path, O_RDONLY);
            struct stat about;
            if (file < 0)
                return false;
            if (fstat(file, &about) == 0 && about.st_size > 0)
            {
                size = (size_t)about.st_size;
                // Its own copy of anything the emulator changes, never the file.
                data = mmap(NULL, size, PROT_READ | PROT_WRITE, MAP_PRIVATE, file, 0);
                if (data == MAP_FAILED)
                    data = NULL;
            }
            close(file);
            return data != NULL;
#endif
        }

        ~File()
        {
#ifdef _WIN32
            free(data);
#else
            if (data != NULL)
                munmap(data, size);
#endif
        }
    };

#ifdef __APPLE__
    // An emulator's own threads, such as the one that draws a DS's 3D, aren't marked as anything the user waits for, so a busy phone puts them on its slow cores, and the
    // game's thread then waits for them. These are the threads there were before it, and what it has been asked for since.
    std::vector<pthread_t> s_Before;
    std::vector<pthread_override_t> s_Hurried;

    // Each is used the moment it's found: iOS ends threads of its own at any time, and one that's gone can't be asked anything.
    template <typename T> void ForThreads(T use)
    {
        thread_act_array_t ports = NULL;
        mach_msg_type_number_t count = 0;
        if (task_threads(mach_task_self(), &ports, &count) != KERN_SUCCESS)
            return;
        for (mach_msg_type_number_t i = 0; i < count; i++)
        {
            pthread_t each = pthread_from_mach_thread_np(ports[i]);
            if (each != NULL)
                use(each);
            mach_port_deallocate(mach_task_self(), ports[i]);
        }
        vm_deallocate(mach_task_self(), (vm_address_t)ports, count * sizeof(thread_act_t));
    }

    void HurryHelpers()
    {
        ForThreads([](pthread_t each) {
            for (pthread_t before : s_Before)
            {
                if (before == each)
                    return;
            }
            qos_class_t kind = QOS_CLASS_UNSPECIFIED;
            if (pthread_get_qos_class_np(each, &kind, NULL) != 0 || (kind != QOS_CLASS_UNSPECIFIED && kind != QOS_CLASS_DEFAULT))
                return;
            pthread_override_t hurried = pthread_override_qos_class_start_np(each, QOS_CLASS_USER_INTERACTIVE, 0);
            if (hurried != NULL)
                s_Hurried.push_back(hurried);
        });
        s_Helpers = (int)s_Hurried.size();
        s_Before.clear();
    }

    void NoteThreads()
    {
        s_Before.clear();
        ForThreads([](pthread_t each) { s_Before.push_back(each); });
    }

    void LetHelpersBe()
    {
        for (pthread_override_t each : s_Hurried)
            pthread_override_qos_class_end_np(each);
        s_Hurried.clear();
        s_Helpers = 0;
    }
#else
    void NoteThreads() {}
    void HurryHelpers() {}
    void LetHelpersBe() {}
#endif

    // ---- A game that's too heavy ----

    // Only the 3DS's has these: how many times finer than the console it draws, and how fast the console's processor is, in percent. A game that's too slow for the phone
    // is made lighter while it's played, by whichever of the two it's waiting for, rather than left to stutter. Less sharp is hardly seen in a window. A slower processor
    // leaves less to work out for each picture; a game that needs all of it then moves slower, so it's only kept if it helped.
    const char* const k_Sharpness = "citra_resolution_factor";
    const char* const k_Clock = "citra_cpu_clock_percentage";
    const int k_ClockStep = 25, k_LeastClock = 50;
    // It's judged by this many seconds at a time, and has to be too slow twice in a row: most of its pictures, since a few slow ones are only something being loaded.
    const double k_EaseSeconds = 3;
    // The processor is only slowed after this many of those, since a loading screen can be slow for that long and would leave the whole game with it.
    const int k_LongSlow = 4;
    // This much of its time spent waiting for the graphics chip is what holds it up.
    const double k_ChipShare = 0.25;
    // This much of the time there is, taken on average, is too slow as well: a log had it there for three minutes, with a little less than half of its pictures late.
    const double k_NoRoom = 0.95;
    // A slower processor has to save at least this much.
    const double k_Saves = 0.07;
    // If it didn't, it's tried again after this long, in seconds: it may have been loading then.
    const double k_TryAgain = 60;

    // Unity has asked for a lighter game, since the app itself is late with it.
    std::atomic<bool> s_EaseAsked{false};
    // For the log.
    std::atomic<int> s_SharpnessNow{0}, s_ClockNow{0};
    std::atomic<double> s_WaitedAll{0};

    struct Ease
    {
        double since = 0, took = 0, waited = 0, before = 0, notUntil = 0;
        int pictures = 0, slow = 0, slowInARow = 0;
        bool isTrying = false;
        int sharpness = Option(k_Sharpness), clock = Option(k_Clock);

        static int Option(const char* key)
        {
            auto found = s_Options.find(key);
            return found == s_Options.end() ? 0 : atoi(found->second.c_str());
        }

        void Set(const char* key, int& now, int value)
        {
            now = value;
            s_Options[key] = std::to_string(value);
            s_HasNewOptions = true;
            Tell();
        }

        void Tell()
        {
            s_SharpnessNow = sharpness;
            s_ClockNow = clock;
        }

        void Restart(double now)
        {
            since = now;
            took = waited = 0;
            pictures = slow = 0;
        }

        // After each picture: how long it took and how much of that it waited for the chip, in seconds. rate: how many a second there should be.
        void Add(double now, double each, double wait, double rate)
        {
            if (sharpness == 0)
                return;
            took += each;
            waited += wait;
            pictures++;
            slow += each > 1 / rate;
            if (now - since < k_EaseSeconds)
                return;
            double typical = took / pictures, share = took > 0 ? waited / took : 0;
            // Or they're as long as there's time for on the whole: then it's late with every one that's a little slower.
            bool isSlow = slow * 2 > pictures || typical > k_NoRoom / rate;
            Restart(now);
            // The app is late, and the game's drawing is the first thing to take less of. Not below twice as sharp for that.
            if (s_EaseAsked.exchange(false) && sharpness > 2)
            {
                Set(k_Sharpness, sharpness, sharpness - 1);
                slowInARow = 0;
                isTrying = false;
                return;
            }
            if (isTrying)
            {
                isTrying = false;
                if (isSlow && typical > before * (1 - k_Saves))
                {
                    Set(k_Clock, clock, clock + k_ClockStep);
                    notUntil = now + k_TryAgain;
                    slowInARow = 0;
                    return;
                }
            }
            slowInARow = isSlow ? slowInARow + 1 : 0;
            if (slowInARow < 2)
                return;
            if (share > k_ChipShare)
            {
                slowInARow = 0;
                if (sharpness > 1)
                    Set(k_Sharpness, sharpness, sharpness - 1);
            }
            else if (slowInARow >= k_LongSlow && now >= notUntil && clock - k_ClockStep >= k_LeastClock)
            {
                slowInARow = 0;
                before = typical;
                isTrying = true;
                Set(k_Clock, clock, clock - k_ClockStep);
            }
        }
    };

    // Until it's stopped, a picture at a time.
    void Play(double rate)
    {
        Ease ease;
        ease.Restart(Now());
        ease.Tell();
        // Nearly as many a second as the app shows: one each, so that movement is even. Otherwise by the clock.
        bool together = fabs(rate - k_AppRate) < 1.0;
        double next = Now(), saved = next;
        // How many pictures in a row were made early for their sound. After a few one waits its turn.
        int inARow = 0;
        // Its threads are all there after the first few pictures.
        int first = 3;
        while (true)
        {
            pthread_mutex_lock(&s_Lock);
            if (s_Paused && !s_Stop)
            {
                pthread_mutex_unlock(&s_Lock);
                WriteSave();
                if (Gpu::s_IsOn)
                    Gpu::KeepBuilds();
                pthread_mutex_lock(&s_Lock);
                while (s_Paused && !s_Stop)
                    pthread_cond_wait(&s_Changed, &s_Lock);
                next = Now();
                ease.Restart(next);
            }
            // With the app, it still goes on by itself when a picture isn't asked for in time.
            double due = next + (together ? 0.5 / rate : 0);
            bool early = false;
            while (!s_Stop && !s_Paused && !(together && s_Asked > 0))
            {
                early = inARow < k_MostEarly && IsSoundShort();
                if (early)
                    break;
                double left = due - Now();
                if (left <= 0)
                    break;
                Wait(left);
            }
            bool stop = s_Stop, paused = s_Paused;
            if (!early)
                s_Asked = 0;
            pthread_mutex_unlock(&s_Lock);
            if (stop)
                return;
            if (paused)
                continue;
            double now = Now();
            // Not to catch up after the phone was busy.
            if (!early)
                next = together || now > next + 0.1 ? now + 1 / rate : next + 1 / rate;
            inARow = early ? inARow + 1 : 0;
            double waited = Gpu::s_Waited;
            s_Core.run();
            if (s_IsEmpty)
                return;
            double took = Now() - now;
            waited = Gpu::s_Waited - waited;
            s_WaitedAll = s_WaitedAll + waited;
            ease.Add(Now(), took, waited, rate);
            s_Runs++;
            s_Early += early;
            s_Took = s_Took + took;
            s_Longest = fmax(s_Longest.load(), took);
            if (first > 0 && --first == 0)
                HurryHelpers();
            if (now - saved > k_SaveSeconds)
            {
                WriteSave();
                saved = now;
            }
        }
    }

    // MoltenVK is a framework beside the emulator's: Frameworks/<emulator>.framework/<emulator>.
    std::string MoltenPath()
    {
        size_t end = s_CorePath.find_last_of("/\\");
        end = end == std::string::npos || end == 0 ? std::string::npos : s_CorePath.find_last_of("/\\", end - 1);
        return (end == std::string::npos ? std::string(".") : s_CorePath.substr(0, end)) + "/MoltenVK.framework/MoltenVK";
    }

    bool PlayGame()
    {
        s_Core.set_environment(OnAsked);
        s_Core.set_video_refresh(OnPicture);
        s_Core.set_audio_sample(OnSound);
        s_Core.set_audio_sample_batch(OnSoundBatch);
        s_Core.set_input_poll(OnPoll);
        s_Core.set_input_state(OnButtons);
        NoteThreads();
        s_Core.init();
        retro_system_info about = {};
        s_Core.get_system_info(&about);
        File file;
        retro_game_info game = {};
        game.path = s_GamePath.c_str();
        bool loaded = about.need_fullpath || file.Open(s_GamePath.c_str());
        game.data = file.data;
        game.size = file.size;
        loaded = loaded && s_Core.load_game(&game);
        // One that draws with the graphics chip opens the game once that's ready, in context_reset.
        const bool draws = loaded && s_Hardware.context_reset != NULL;
        if (draws && !Gpu::Begin(MoltenPath(), SavePath(".pipelines"), s_Negotiation))
        {
            Fail("The phone's graphics couldn't be made ready for this console.");
            s_Core.deinit();
            return false;
        }
        if (draws)
            s_Hardware.context_reset();
        if (loaded)
        {
            retro_system_av_info shape = {};
            s_Core.get_system_av_info(&shape);
            SetShape(shape.geometry);
            s_Rate = shape.timing.sample_rate;
            s_Core.set_controller_port_device(0, RETRO_DEVICE_JOYPAD);
            ReadSave();
            s_State = Running;
            Play(shape.timing.fps > 1 ? shape.timing.fps : k_AppRate);
            WriteSave();
            LetHelpersBe();
            if (draws && s_Hardware.context_destroy != NULL)
                s_Hardware.context_destroy();
            if (!s_IsEmpty)
                s_Core.unload_game();
        }
        loaded = loaded && !s_IsEmpty;
        if (!loaded)
            Fail(WhyNot());
        s_Core.deinit();
        if (draws)
            Gpu::End();
        return loaded;
    }

    void* Run(void*)
    {
        bool played = LoadCore() && PlayGame();
        if (s_Core.library != NULL)
            dlclose(s_Core.library);
        s_State = played ? Off : Failed;
        return NULL;
    }
}

extern "C"
{
    int CardboardXR_ConsoleState() { return s_State; }

    // Unity frees what it's given with free().
    char* CardboardXR_ConsoleProblem()
    {
        pthread_mutex_lock(&s_Lock);
        char* problem = strdup(s_Problem.c_str());
        pthread_mutex_unlock(&s_Lock);
        return problem;
    }

    // Starts a game, if none is still ending. options is "name=value" lines, for the emulator's own settings.
    int CardboardXR_ConsoleStart(const char* core, const char* game, const char* saveFolder, const char* systemFolder, const char* options)
    {
        int state = s_State;
        if (state == Loading || state == Running)
            return 0;
        if (!s_Stuck.empty() && s_Stuck == core)
        {
            Fail("Close the app and open it again to play this console's games: the last one stopped working.");
            s_State = Failed;
            return 1;
        }
        s_CorePath = core;
        s_GamePath = game;
        s_SaveFolder = saveFolder;
        s_SystemFolder = systemFolder;
        s_Options.clear();
        s_HasNewOptions = false;
        s_EaseAsked = false;
        s_SharpnessNow = s_ClockNow = 0;
        for (const char* line = options; *line != 0;)
        {
            size_t length = strcspn(line, "\n");
            std::string each(line, length);
            size_t equals = each.find('=');
            if (equals != std::string::npos)
                s_Options[each.substr(0, equals)] = each.substr(equals + 1);
            line += length + (line[length] != 0);
        }
        s_Problem.clear();
        s_Message.clear();
        s_Hardware = retro_hw_render_callback();
        s_Negotiation = NULL;
        s_IsEmpty = false;
        s_Paused = s_Stop = false;
        s_Asked = 0;
        s_Format = RETRO_PIXEL_FORMAT_0RGB1555;
        s_Buttons = s_Touching = 0;
        s_Speed = 1;
        s_More = 0;
        for (auto& stick : s_Sticks)
            stick = 0;
        s_IsNew = false;
        s_Rate = 0;
        s_State = Loading;

        pthread_attr_t attributes;
        pthread_attr_init(&attributes);
        pthread_attr_setstacksize(&attributes, k_StackBytes);
        pthread_attr_setdetachstate(&attributes, PTHREAD_CREATE_DETACHED);
#ifdef __APPLE__
        pthread_attr_set_qos_class_np(&attributes, QOS_CLASS_USER_INTERACTIVE, 0);
#endif
        pthread_t thread;
        bool started = pthread_create(&thread, &attributes, Run, NULL) == 0;
        pthread_attr_destroy(&attributes);
        if (!started)
        {
            Fail("The game couldn't be started.");
            s_State = Failed;
        }
        return started;
    }

    // It saves, then ends in its own time: its state is Off or Failed once it has.
    void CardboardXR_ConsoleStop()
    {
        pthread_mutex_lock(&s_Lock);
        s_Stop = true;
        pthread_cond_broadcast(&s_Changed);
        pthread_mutex_unlock(&s_Lock);
    }

    // Saves too.
    void CardboardXR_ConsolePause(int paused)
    {
        pthread_mutex_lock(&s_Lock);
        s_Paused = paused != 0;
        pthread_cond_broadcast(&s_Changed);
        pthread_mutex_unlock(&s_Lock);
    }

    // buttons is PadButtons. Right and up are 1.
    void CardboardXR_ConsolePad(int buttons, float leftX, float leftY, float rightX, float rightY)
    {
        s_Buttons = buttons;
        s_Sticks[0] = leftX;
        s_Sticks[1] = leftY;
        s_Sticks[2] = rightX;
        s_Sticks[3] = rightY;
    }

    // Where on the whole picture it's touched, from its top left, 0 to 1.
    void CardboardXR_ConsoleTouch(float x, float y, int touching)
    {
        s_TouchX = (int)((x * 2 - 1) * 0x7FFF);
        s_TouchY = (int)((y * 2 - 1) * 0x7FFF);
        s_Touching = touching != 0;
    }

    // Asks for the next picture, and copies the last one if it's new and there's room for one of its size. size is how wide and high the room
    // is, in pixels, and then the picture. Returns whether it was copied.
    int CardboardXR_ConsoleFrame(uint8_t* pixels, int* size, float* aspect)
    {
        pthread_mutex_lock(&s_Lock);
        s_Asked = 1;
        pthread_cond_broadcast(&s_Changed);
        pthread_mutex_unlock(&s_Lock);
        if (Gpu::s_IsOn)
        {
            *aspect = s_Aspect;
            return Gpu::Take(pixels, size);
        }
        pthread_mutex_lock(&s_PictureLock);
        bool fits = pixels != NULL && size[0] == (int)s_Width && size[1] == (int)s_Height;
        size[0] = (int)s_Width;
        size[1] = (int)s_Height;
        *aspect = s_Aspect;
        size_t bytes = s_Picture.size() * sizeof(uint32_t);
        bool copied = s_IsNew && fits;
        if (copied)
        {
            memcpy(pixels, s_Picture.data(), bytes);
            s_IsNew = false;
        }
        pthread_mutex_unlock(&s_PictureLock);
        return copied;
    }

    // Fills in the next sound, at Unity's rate, on its sound thread. It's played very slightly faster or slower to keep the
    // same amount ready, since the game's clock and the sound's are never quite alike.
    void CardboardXR_ConsoleSound(float* samples, int frames, int channels, int rate)
    {
        double from = s_Rate;
        uint32_t read = s_Read.load(std::memory_order_relaxed);
        uint32_t written = s_Written.load(std::memory_order_acquire);
        uint32_t ready = written - read;
        s_Block = frames * from / rate;
        s_TakenAt = Now();
        s_SinceNew = written != s_LastWritten ? 0 : s_SinceNew + (double)frames / rate;
        s_LastWritten = written;
        double wanted = SoundWanted();
        MeasureSpeed(written, from, ready > wanted);
        int trouble = s_Drawn + s_Quiet;
        // Ready for this and some more, before it starts again after running out.
        if (s_Filling && from > 0 && ready > wanted)
            s_Filling = false;
        double off = wanted > 0 ? (ready - wanted) / wanted : 0;
        double step = from / rate * (s_Speed + 0.005 * fmax(-1, fmin(1, off)));
        // Far too much, as after a pause: only the newest.
        if (from > 0 && ready > wanted * 6)
        {
            read += ready - (uint32_t)(wanted * 2);
            ready = (uint32_t)(wanted * 2);
        }
        // Not enough for now: the game is late, or slower than it should be.
        const double needed = s_Between + frames * step + 3;
        while (!s_Filling && from > 0 && ready < needed && s_SinceNew < k_SoundGone)
        {
            uint32_t back = DrawOut(read, ready, from);
            if (back == 0)
                break;
            read -= back;
            ready += back;
            s_Drawn++;
        }
        for (int i = 0; i < frames; i++)
        {
            float both[2];
            if (!s_Filling && ready < 2 + (uint32_t)step)
                s_Quiet++;
            if (!s_Filling && ready < 2 + (uint32_t)step)
                s_Filling = true;
            for (int side = 0; side < 2; side++)
            {
                if (s_Filling)
                {
                    // Down to silence, without a click.
                    both[side] = s_Heard[side] *= 0.995f;
                    continue;
                }
                float a = s_Ring[read % k_Ring][side], b = s_Ring[(read + 1) % k_Ring][side];
                both[side] = s_Heard[side] = (float)(a + (b - a) * s_Between) / 32768;
            }
            if (!s_Filling)
            {
                s_Between += step;
                uint32_t whole = (uint32_t)s_Between;
                s_Between -= whole;
                read += whole;
                ready -= whole;
            }
            for (int channel = 0; channel < channels; channel++)
                samples[i * channels + channel] = channels == 1 ? (both[0] + both[1]) / 2 : channel < 2 ? both[channel] : 0;
        }
        s_Read.store(read, std::memory_order_release);
        s_Calm += (double)frames / rate;
        if (s_Drawn + s_Quiet != trouble)
        {
            // Once for a gap, which is often several of these.
            if (s_Calm > 0.2)
                s_More = fmin(k_SoundMost, s_More + k_SoundMore);
            s_Calm = 0;
        }
        else if (s_Calm > k_SoundCalm)
        {
            s_More = fmax(0, s_More - k_SoundMore);
            s_Calm = 0.2;
        }
    }

    // How the game has run since this was last asked: pictures made, how long each took on average and the longest, in milliseconds, how many were early, how often its sound
    // was drawn out and went quiet, how fast that plays now, of 1, how much is kept ready, in milliseconds, how many of the emulator's own threads were hurried,
    // how long each picture waited for the graphics chip, in milliseconds, and, of a 3DS game, how many times finer than the console it's drawn and how fast its processor is, in percent.
    void CardboardXR_ConsoleStats(float* into)
    {
        int runs = s_Runs.exchange(0);
        into[0] = (float)runs;
        into[1] = runs > 0 ? (float)(s_Took.exchange(0) * 1000 / runs) : 0;
        into[2] = (float)(s_Longest.exchange(0) * 1000);
        into[3] = (float)s_Early.exchange(0);
        into[4] = (float)s_Drawn.exchange(0);
        into[5] = (float)s_Quiet.exchange(0);
        into[6] = (float)s_Speed;
        into[7] = s_Rate > 0 ? (float)(SoundWanted() / s_Rate * 1000) : 0;
        into[8] = (float)s_Helpers;
        double waited = s_WaitedAll.exchange(0);
        into[9] = runs > 0 ? (float)(waited * 1000 / runs) : 0;
        into[10] = (float)s_SharpnessNow;
        into[11] = (float)s_ClockNow;
    }

    // The app is late with this game beside it: draw it less sharp, if it can.
    void CardboardXR_ConsoleEase() { s_EaseAsked = true; }
}
