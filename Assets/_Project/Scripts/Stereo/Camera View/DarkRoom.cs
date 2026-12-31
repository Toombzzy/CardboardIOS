using UnityEngine;

namespace CardboardXR.Stereo
{
    // Whether the room is too dark for the camera to follow well, from what the camera needs for its picture (CameraShutter), and whether the phone's
    // own light should be on for it (the Night light setting). In the dark the camera gets all the time it wants for an image (CameraShutter), the hand models
    // brighter and softer pictures (HandTracker), and the room is looked for by LiDAR, which needs no light, more often (RoomFinder).
    public static class DarkRoom
    {
        static readonly LightLevel s_Level = new();

        public static bool IsDark => s_Level.IsDark;
        public static bool WantsLight => s_Level.WantsLight;

        // needed: how long the camera takes over an image, in seconds, times its gain (ISO). under: how far the picture still falls short of
        // as bright as it should be, in stops.
        public static void Measure(float needed, float under, bool lightAllowed, float seconds) => s_Level.Update(needed, under, lightAllowed, seconds);

        public static void Reset() => s_Level.Reset();
    }

    // Pure, for testing.
    public sealed class LightLevel
    {
        // By the usual exposure formula for the iPhone's f/1.8 lens, 800 divided by this is about how many lux there are: 20, a
        // living room by one small lamp, and 40 for it to be light again.
        public const float k_Dark = 40f;
        public const float k_Light = 20f;
        const float k_Under = 0.7f;
        // How long it has to be so, in seconds.
        public const float k_DarkSeconds = 1.5f;
        public const float k_LightSeconds = 3f;
        // The phone's light makes the room look lit. Only a lot less than was needed in the dark says somebody turned a lamp on, and not at once,
        // or it would blink at every wall that comes near.
        public const float k_LitByLamps = 4f;
        public const float k_LeastLitSeconds = 30f;

        float m_ChangingFor;
        float m_LitFor;

        public bool IsDark { get; private set; }
        public bool WantsLight { get; private set; }

        public void Update(float needed, float under, bool lightAllowed, float seconds)
        {
            if (WantsLight)
            {
                m_LitFor += seconds;
                m_ChangingFor = needed < k_LitByLamps ? m_ChangingFor + seconds : 0f;
                if (!lightAllowed)
                    Reset();
                else if (m_LitFor >= k_LeastLitSeconds && m_ChangingFor >= k_LightSeconds)
                    Reset();
                return;
            }
            var other = IsDark ? needed < k_Light && under < k_Under : needed > k_Dark || under > k_Under;
            m_ChangingFor = other ? m_ChangingFor + seconds : 0f;
            if (m_ChangingFor >= (IsDark ? k_LightSeconds : k_DarkSeconds))
            {
                IsDark = !IsDark;
                m_ChangingFor = 0f;
            }
            if (!IsDark || !lightAllowed)
                return;
            WantsLight = true;
            m_LitFor = m_ChangingFor = 0f;
        }

        public void Reset()
        {
            IsDark = WantsLight = false;
            m_ChangingFor = m_LitFor = 0f;
        }
    }
}
