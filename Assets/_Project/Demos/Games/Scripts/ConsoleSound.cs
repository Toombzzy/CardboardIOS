using UnityEngine;

namespace CardboardXR.Demos.Games
{
    // The game's sound, through Unity's, so that it goes where the rest of the app's does.
    public class ConsoleSound : GameSound
    {
        // On Unity's sound thread.
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!On)
                return;
            ConsoleNative.Sound(data, data.Length / channels, channels, Rate);
            Level(data, channels);
        }
    }
}
