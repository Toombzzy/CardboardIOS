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
#endif
    }
}
