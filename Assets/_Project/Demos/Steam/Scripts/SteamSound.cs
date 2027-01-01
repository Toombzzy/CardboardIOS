using UnityEngine;

namespace CardboardXR.Demos.Steam
{
    // The PC's sound, through Unity's, so that it goes where the rest of the app's does.
    public class SteamSound : GameSound
    {
        // On Unity's sound thread.
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!On)
                return;
            SteamNative.Sound(data, data.Length / channels, channels, Rate);
            Level(data, channels);
        }
    }
}
