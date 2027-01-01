using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CardboardXR.Demos.Games
{
    public enum ConsoleState
    {
        Off,
        Loading,
        Running,
        Failed,
    }

    // Runs one game in one emulator (Plugins/iOS/CardboardXRConsoles.cpp, which says what each does). Only on an iPhone.
    public static class ConsoleNative
    {
#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;

        public static ConsoleState State => (ConsoleState)CardboardXR_ConsoleState();
        public static string Problem => CardboardXR_ConsoleProblem();
        public static bool Start(string core, string game, string saves, string system, string options) =>
            CardboardXR_ConsoleStart(core, game, saves, system, options) != 0;
        public static void Stop() => CardboardXR_ConsoleStop();
        public static void Pause(bool paused) => CardboardXR_ConsolePause(paused ? 1 : 0);
        public static void Pad(int buttons, float leftX, float leftY, float rightX, float rightY) =>
            CardboardXR_ConsolePad(buttons, leftX, leftY, rightX, rightY);
        public static void Touch(float x, float y, bool touching) => CardboardXR_ConsoleTouch(x, y, touching ? 1 : 0);
        public static bool Frame(IntPtr pixels, int[] size, out float aspect) => CardboardXR_ConsoleFrame(pixels, size, out aspect) != 0;
        public static void Sound(float[] samples, int frames, int channels, int rate) => CardboardXR_ConsoleSound(samples, frames, channels, rate);

        public static void Stats(float[] into) => CardboardXR_ConsoleStats(into);
        // The app is late with the game beside it: draw it less sharp, if this console can.
        public static void Ease() => CardboardXR_ConsoleEase();

        [DllImport("__Internal")] static extern void CardboardXR_ConsoleStats([Out] float[] into);
        [DllImport("__Internal")] static extern void CardboardXR_ConsoleEase();
        [DllImport("__Internal")] static extern int CardboardXR_ConsoleState();
        [DllImport("__Internal")] static extern string CardboardXR_ConsoleProblem();
        [DllImport("__Internal")] static extern int CardboardXR_ConsoleStart(string core, string game, string saves, string system, string options);
        [DllImport("__Internal")] static extern void CardboardXR_ConsoleStop();
        [DllImport("__Internal")] static extern void CardboardXR_ConsolePause(int paused);
        [DllImport("__Internal")] static extern void CardboardXR_ConsolePad(int buttons, float leftX, float leftY, float rightX, float rightY);
        [DllImport("__Internal")] static extern void CardboardXR_ConsoleTouch(float x, float y, int touching);
        [DllImport("__Internal")] static extern int CardboardXR_ConsoleFrame(IntPtr pixels, [In, Out] int[] size, out float aspect);
        [DllImport("__Internal")] static extern void CardboardXR_ConsoleSound([In, Out] float[] samples, int frames, int channels, int rate);
#else
        public const bool k_Available = false;

        public static ConsoleState State => ConsoleState.Off;
        public static string Problem => "";
        public static bool Start(string core, string game, string saves, string system, string options) => false;
        public static void Stop() { }
        public static void Pause(bool paused) { }
        public static void Pad(int buttons, float leftX, float leftY, float rightX, float rightY) { }
        public static void Touch(float x, float y, bool touching) { }
        public static bool Frame(IntPtr pixels, int[] size, out float aspect)
        {
            aspect = 0f;
            return false;
        }
        public static void Sound(float[] samples, int frames, int channels, int rate) { }
        public static void Stats(float[] into) { }
        public static void Ease() { }
#endif
    }
}
