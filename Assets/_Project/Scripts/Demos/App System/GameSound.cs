using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos
{
    // What the games' sounds (ConsoleSound, MarioSound) share: a source that Unity keeps asking for sound, and somebody to hear it. Unity is silent
    // without an AudioListener, and the app has no other use for one, as YouTube and Crunchyroll play outside of Unity.
    [RequireComponent(typeof(AudioSource))]
    public abstract class GameSound : MonoBehaviour
    {
        static AudioListener s_Listener;

        AudioSource m_Source;
        // Both are set on the main thread, and read on the sound thread.
        volatile bool m_On;
        volatile int m_Rate;

        protected int Rate => m_Rate;

        public bool On
        {
            get => m_On;
            set
            {
                if (value && !m_On)
                    PhoneVolume.PlayAloud();
                m_On = value;
            }
        }

        protected virtual void Awake()
        {
            Listen();
            m_Source = GetComponent<AudioSource>();
            m_Source.loop = true;
            m_Source.spatialBlend = 0f;
            Begin();
            AudioSettings.OnAudioConfigurationChanged += OnConfigurationChanged;
        }

        protected virtual void OnDestroy()
        {
            m_On = false;
            AudioSettings.OnAudioConfigurationChanged -= OnConfigurationChanged;
            if (m_Source != null)
                Destroy(m_Source.clip);
        }

        // Headphones that come or go stop every source, and may play at another rate.
        void OnConfigurationChanged(bool deviceChanged) => Begin();

        // Unity goes back to its own way of playing when the app comes back.
        void OnApplicationPause(bool paused)
        {
            if (!paused && m_On)
                PhoneVolume.PlayAloud();
        }

        // A source has to be playing something to be asked for sound: silence, which the game's then fills.
        void Begin()
        {
            var rate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            if (m_Source.clip == null || rate != m_Rate)
            {
                var old = m_Source.clip;
                m_Source.clip = AudioClip.Create("Game", rate, 2, rate, false);
                if (old != null)
                    Destroy(old);
                m_Rate = rate;
            }
            m_Source.Play();
            Debug.Log($"[Sound] Games play at {rate} Hz");
        }

        // One for the whole app: Unity hears with no more than one.
        public static AudioListener Listen()
        {
            if (s_Listener != null)
                return s_Listener;
            s_Listener = FindAnyObjectByType<AudioListener>();
            if (s_Listener != null)
                return s_Listener;
            s_Listener = new GameObject("Ears").AddComponent<AudioListener>();
            if (Application.isPlaying)
                DontDestroyOnLoad(s_Listener.gameObject);
            return s_Listener;
        }
    }
}
