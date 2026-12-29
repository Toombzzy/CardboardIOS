using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CardboardXR.Demos.Mario
{
    public enum MarioState
    {
        Off,
        Running,
        // For good, until the app is opened again.
        Ended,
    }

    // The game itself (CardboardXRMario.mm). Only on an iPhone, and only in an app built with it (Native/Mario64/build.py).
    public static class MarioNative
    {
        // As in Native/Mario64/cardboard_mario.h.
        public const int k_Width = 1408;
        public const int k_Height = 960;

#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;

        public static bool IsBuilt => CardboardXR_MarioIsBuilt() != 0;
        public static bool Start(string folder) => CardboardXR_MarioStart(folder) != 0;
        public static MarioState State => (MarioState)CardboardXR_MarioState();
        public static string Problem => CardboardXR_MarioProblem();
        public static void Pause(bool paused) => CardboardXR_MarioPause(paused ? 1 : 0);
        public static bool TakeQuit() => CardboardXR_MarioTakeQuit() != 0;
        public static void Pad(int buttons, float leftX, float leftY, float rightX, float rightY) =>
            CardboardXR_MarioPad(buttons, leftX, leftY, rightX, rightY);
        public static int Frame() => CardboardXR_MarioFrame();
        public static IntPtr Texture(int index) => CardboardXR_MarioTexture(index, k_Width, k_Height);
        public static void Sound(float[] samples, int frames, int channels, int rate) => CardboardXR_MarioSound(samples, frames, channels, rate);

        [DllImport("__Internal")] static extern int CardboardXR_MarioIsBuilt();
        [DllImport("__Internal")] static extern int CardboardXR_MarioStart(string folder);
        [DllImport("__Internal")] static extern int CardboardXR_MarioState();
        [DllImport("__Internal")] static extern string CardboardXR_MarioProblem();
        [DllImport("__Internal")] static extern void CardboardXR_MarioPause(int paused);
        [DllImport("__Internal")] static extern int CardboardXR_MarioTakeQuit();
        [DllImport("__Internal")] static extern void CardboardXR_MarioPad(int buttons, float leftX, float leftY, float rightX, float rightY);
        [DllImport("__Internal")] static extern int CardboardXR_MarioFrame();
        [DllImport("__Internal")] static extern IntPtr CardboardXR_MarioTexture(int index, int width, int height);
        [DllImport("__Internal")] static extern void CardboardXR_MarioSound([In, Out] float[] samples, int frames, int channels, int rate);
#else
        public const bool k_Available = false;

        public static bool IsBuilt => false;
        public static bool Start(string folder) => false;
        public static MarioState State => MarioState.Off;
        public static string Problem => "";
        public static void Pause(bool paused) { }
        public static bool TakeQuit() => false;
        public static void Pad(int buttons, float leftX, float leftY, float rightX, float rightY) { }
        public static int Frame() => -1;
        public static IntPtr Texture(int index) => IntPtr.Zero;
        public static void Sound(float[] samples, int frames, int channels, int rate) { }
#endif
    }
}
