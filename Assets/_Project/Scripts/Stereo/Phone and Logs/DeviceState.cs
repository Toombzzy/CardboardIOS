using System.Runtime.InteropServices;

namespace CardboardXR.Stereo
{
    // What iOS says about the device (Plugins/iOS/CardboardXRDeviceState.mm). Unity's iOS player
    // lowers the frame rate by itself when the thermal state gets serious, and tells scripts nothing:
    // on the iPhone 15 Pro the frame rate once fell from 120 to exactly 30 with the main thread idle,
    // and only Unity's console showed why. Only in iOS players; elsewhere it reports nothing.
    public static class DeviceState
    {
        // What FrameBegan tells of.
        [System.Flags]
        public enum News
        {
            None = 0,
            Controller = 1,
            Headphones = 2,
            // The screen asked for no picture although the app was waiting to draw one, and was asked again.
            Restarted = 4,
        }

#if UNITY_IOS && !UNITY_EDITOR
        public static bool Supported => true;
        public static string ThermalState => CardboardXR_ThermalState() switch
        {
            0 => "nominal",
            1 => "fair",
            2 => "serious",
            3 => "critical",
            var other => other.ToString(),
        };
        public static int ScreenMaximumFramesPerSecond => CardboardXR_ScreenMaximumFramesPerSecond();

        // Too hot for iOS to run it at full speed.
        public static bool IsHot => CardboardXR_ThermalState() >= 3;

        // How many frames ahead of the screen to work, 1 or 2 (FramePace). Gives what it is, or 0 with Unity's older display link, which it uses on a hot phone.
        public static int SetFrameLatency(int frames) => CardboardXR_FrameLatency(frames);

        // Whether QualitySettings.maxQueuedFrames may be 1 right now. iOS ends the app if it's set to that at the wrong time (CardboardXRDeviceState.mm).
        public static bool TakesOneFrame => CardboardXR_TakesOneFrame() != 0;

        // To be called every frame. freeFor is how long the app had been waiting for the screen, in seconds.
        public static News FrameBegan(out float freeFor) => (News)CardboardXR_FrameBegan(out freeFor);

        [DllImport("__Internal")] static extern int CardboardXR_FrameBegan(out float freeFor);
        [DllImport("__Internal")] static extern int CardboardXR_TakesOneFrame();
        [DllImport("__Internal")] static extern int CardboardXR_FrameLatency(int frames);
        [DllImport("__Internal")] static extern int CardboardXR_ThermalState();
        [DllImport("__Internal")] static extern int CardboardXR_ScreenMaximumFramesPerSecond();
#else
        public static bool Supported => false;
        public static string ThermalState => "";
        public static int ScreenMaximumFramesPerSecond => 0;
        public static bool IsHot => false;
        public static int SetFrameLatency(int frames) => 0;
        public static bool TakesOneFrame => true;
        public static News FrameBegan(out float freeFor)
        {
            freeFor = 0f;
            return News.None;
        }
#endif
    }
}
