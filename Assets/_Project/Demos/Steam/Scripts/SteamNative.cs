using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CardboardXR.Demos.Steam
{
    // How far it is with the PC, as in Native/Steam/cardboard_steam.h.
    public enum SteamState
    {
        Off,
        Looking,
        NotPaired,
        Pairing,
        Ready,
        Failed,
    }

    // What went wrong, as there.
    public enum SteamProblem
    {
        None,
        NoNetwork,
        NotAllowed,
        TailscaleOff,
        NotFound,
        NoAnswer,
        Refused,
        WrongPin,
        PinLate,
        Declined,
        Busy,
        OtherPc,
        Forgotten,
        Keys,
        OddAnswer,
    }

    // How far the picture is, as there.
    public enum SteamStream
    {
        Off,
        Starting,
        On,
        Ended,
    }

    public enum SteamStreamProblem
    {
        None,
        NoAnswer,
        Forgotten,
        NoScreen,
        Declined,
        Blocked,
        NoVideo,
        Lost,
        EndedThere,
        Protected,
    }

    // The controller the PC believes it has, as there.
    public enum SteamPad
    {
        None,
        Xbox,
        PlayStation,
    }

    // The gaming PC (CardboardXRSteam.mm). Only on an iPhone, and only in an app built with it (Native/Steam/build.py). Everything returns at once.
    public static class SteamNative
    {
#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;

        public static bool IsBuilt => CardboardXR_SteamIsBuilt() != 0;
        public static void Look(string host, int port) => CardboardXR_SteamLook(host, port);
        public static void Pair() => CardboardXR_SteamPair();
        public static void Cancel() => CardboardXR_SteamCancel();
        public static void Forget() => CardboardXR_SteamForget();
        public static SteamState State => (SteamState)CardboardXR_SteamState();
        public static SteamProblem Problem => (SteamProblem)CardboardXR_SteamProblem();
        public static int Detail => CardboardXR_SteamDetail();
        public static bool TailscaleIsOn => CardboardXR_SteamTailscaleIsOn() != 0;
        // How long the PC takes to answer, in milliseconds, as it usually is and at its worst. 0 until it's measured, which takes two seconds once it's ready.
        public static int Delay => CardboardXR_SteamNumber(0);
        public static int WorstDelay => CardboardXR_SteamNumber(1);
        // Whether the PC can send HEVC, which looks better for its size (Limelight.h's SCM_HEVC).
        public static bool HasHevc => (CardboardXR_SteamNumber(2) & 0x100) != 0;
        public static bool IsOnWifi => CardboardXR_SteamNumber(3) != 0;
        // To be shown, and never logged.
        public static string Pin => CardboardXR_SteamText(0);
        public static string PcName => CardboardXR_SteamText(1);
        public static string Apps => CardboardXR_SteamText(2);

        public static void Play(int app, int width, int height, int perSecond, int kilobits) => CardboardXR_SteamPlay(app, width, height, perSecond, kilobits);
        public static void Leave() => CardboardXR_SteamLeave();
        public static SteamStream Stream => (SteamStream)CardboardXR_SteamStream();
        public static SteamStreamProblem StreamProblem => (SteamStreamProblem)CardboardXR_SteamStreamProblem();
        public static int StreamDetail => CardboardXR_SteamStreamDetail();
        // Once for every frame: the picture that's due, a texture of the phone's graphics chip, or zero to go on with the last one.
        public static IntPtr Picture(out int width, out int height) => CardboardXR_SteamPicture(out width, out height);
        public static void DropPictures() => CardboardXR_SteamDropPictures();
        public static void Sound(float[] samples, int frames, int channels, int rate) => CardboardXR_SteamSound(samples, frames, channels, rate);
        public static void Plug(SteamPad kind) => CardboardXR_SteamPlug((int)kind);
        public static void Pad(XboxPad pad) => CardboardXR_SteamPad(pad.Buttons, pad.LeftTrigger, pad.RightTrigger, pad.Left.x, pad.Left.y, pad.Right.x, pad.Right.y);
        public static void Point(float x, float y) => CardboardXR_SteamPoint(x, y);
        public static void Press(bool down) => CardboardXR_SteamPress(down ? 1 : 0);
        public static void Stats(float[] into) => CardboardXR_SteamStats(into, into.Length);

        [DllImport("__Internal")] static extern int CardboardXR_SteamIsBuilt();
        [DllImport("__Internal")] static extern void CardboardXR_SteamLook(string host, int port);
        [DllImport("__Internal")] static extern void CardboardXR_SteamPair();
        [DllImport("__Internal")] static extern void CardboardXR_SteamCancel();
        [DllImport("__Internal")] static extern void CardboardXR_SteamForget();
        [DllImport("__Internal")] static extern int CardboardXR_SteamState();
        [DllImport("__Internal")] static extern int CardboardXR_SteamProblem();
        [DllImport("__Internal")] static extern int CardboardXR_SteamDetail();
        [DllImport("__Internal")] static extern int CardboardXR_SteamTailscaleIsOn();
        [DllImport("__Internal")] static extern int CardboardXR_SteamNumber(int what);
        [DllImport("__Internal")] static extern string CardboardXR_SteamText(int what);
        [DllImport("__Internal")] static extern void CardboardXR_SteamPlay(int app, int width, int height, int perSecond, int kilobits);
        [DllImport("__Internal")] static extern void CardboardXR_SteamLeave();
        [DllImport("__Internal")] static extern int CardboardXR_SteamStream();
        [DllImport("__Internal")] static extern int CardboardXR_SteamStreamProblem();
        [DllImport("__Internal")] static extern int CardboardXR_SteamStreamDetail();
        [DllImport("__Internal")] static extern IntPtr CardboardXR_SteamPicture(out int width, out int height);
        [DllImport("__Internal")] static extern void CardboardXR_SteamDropPictures();
        [DllImport("__Internal")] static extern void CardboardXR_SteamSound([In, Out] float[] samples, int frames, int channels, int rate);
        [DllImport("__Internal")] static extern void CardboardXR_SteamPlug(int kind);
        [DllImport("__Internal")] static extern void CardboardXR_SteamPad(int buttons, int leftTrigger, int rightTrigger, float leftX, float leftY, float rightX, float rightY);
        [DllImport("__Internal")] static extern void CardboardXR_SteamPoint(float x, float y);
        [DllImport("__Internal")] static extern void CardboardXR_SteamPress(int down);
        [DllImport("__Internal")] static extern void CardboardXR_SteamStats([In, Out] float[] into, int count);
#else
        public const bool k_Available = false;

        public static bool IsBuilt => false;
        public static void Look(string host, int port) { }
        public static void Pair() { }
        public static void Cancel() { }
        public static void Forget() { }
        public static SteamState State => SteamState.Off;
        public static SteamProblem Problem => SteamProblem.None;
        public static int Detail => 0;
        public static bool TailscaleIsOn => false;
        public static int Delay => 0;
        public static int WorstDelay => 0;
        public static bool HasHevc => false;
        public static bool IsOnWifi => false;
        public static string Pin => "";
        public static string PcName => "";
        public static string Apps => "";
        public static void Play(int app, int width, int height, int perSecond, int kilobits) { }
        public static void Leave() { }
        public static SteamStream Stream => SteamStream.Off;
        public static SteamStreamProblem StreamProblem => SteamStreamProblem.None;
        public static int StreamDetail => 0;
        public static IntPtr Picture(out int width, out int height)
        {
            width = height = 0;
            return IntPtr.Zero;
        }
        public static void DropPictures() { }
        public static void Sound(float[] samples, int frames, int channels, int rate) { }
        public static void Plug(SteamPad kind) { }
        public static void Pad(XboxPad pad) { }
        public static void Point(float x, float y) { }
        public static void Press(bool down) { }
        public static void Stats(float[] into) { }
#endif
    }
}
