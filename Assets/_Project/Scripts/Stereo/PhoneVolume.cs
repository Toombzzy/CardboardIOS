using System.Runtime.InteropServices;

namespace CardboardXR.Stereo
{
    // The phone's own volume, from 0 to 1, as its side buttons change it (Plugins/iOS/CardboardXRVolume.mm). Only in iOS players.
    public static class PhoneVolume
    {
#if UNITY_IOS && !UNITY_EDITOR
        public static bool Supported => true;
        public static float Level
        {
            get => CardboardXR_Volume();
            set => CardboardXR_SetVolume(value);
        }

        [DllImport("__Internal")] static extern float CardboardXR_Volume();
        [DllImport("__Internal")] static extern void CardboardXR_SetVolume(float level);
#else
        public static bool Supported => false;
        public static float Level { get; set; } = 0.5f;
#endif
    }
}
