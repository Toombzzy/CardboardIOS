using UnityEngine;

namespace CardboardXR.Demos.Games
{
    // The game's sound, through Unity's, so that it goes where the rest of the app's does. As MarioSound.
    [RequireComponent(typeof(AudioSource))]
    public class ConsoleSound : MonoBehaviour
    {
        int m_Rate;
        // Set on the main thread, and read on the sound thread.
        volatile bool m_On;

        public bool On { set => m_On = value; }

        void Awake()
        {
            m_Rate = AudioSettings.outputSampleRate;
            // A source has to be playing something to be asked for sound: silence, which this then fills.
            var source = GetComponent<AudioSource>();
            source.clip = AudioClip.Create("Console", m_Rate, 2, m_Rate, false);
            source.loop = true;
            source.spatialBlend = 0f;
            source.Play();
        }

        void OnDestroy()
        {
            m_On = false;
            if (TryGetComponent<AudioSource>(out var source))
                Destroy(source.clip);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_On)
                ConsoleNative.Sound(data, data.Length / channels, channels, m_Rate);
        }
    }
}
