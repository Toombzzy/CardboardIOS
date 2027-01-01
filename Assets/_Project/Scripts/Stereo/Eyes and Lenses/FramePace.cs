namespace CardboardXR.Stereo
{
    // Keeps the app at 60 frames a second. With one frame at a time each has 16.7 ms from start to screen, which is the least delay there is. A frame that needs
    // a little more misses its turn, and then every frame takes two: 30 a second, at which the iPhone slows its graphics chip down until the work just fits,
    // so it never came back by itself (2026-12-31: 7 ms of graphics became 24 at the very same picture). So as soon as frames come late, two are worked on
    // at once, and if the graphics still can't keep up the eyes are drawn a little smaller, a step at a time. Both are undone when there's room again, and less
    // and less eagerly each time that turns out wrong, since every change shows for a moment. Used by StereoRig. Pure, for testing.
    public sealed class FramePace
    {
        // Of the size the user has set, a step at a time.
        static readonly float[] k_Shares = { 1f, 0.9f, 0.8f, 0.7f };
        // Never smaller than one pixel for each of the screen's.
        const float k_LeastScale = 1f;
        const float k_WindowSeconds = 1f;
        // A stop this long is something being loaded, and says nothing about the rest.
        const float k_Hitch = 0.25f;
        const float k_SlowRate = 54f;
        const int k_SlowWindows = 2;
        // Only when the graphics take at least this much of a frame does drawing less help, in milliseconds.
        const float k_Heavy = 13f;
        // Under this there's room for one frame at a time again.
        const float k_Light = 8.5f;
        // The eyes are drawn larger again if that would still take less than this, with two at once. The iPhone slows its graphics chip down until the work
        // just fits, so there's often more room than it looks; whether that's so only shows by trying.
        const float k_Fits = 16f;
        public const float k_FirstHold = 20f;
        const float k_MostHold = 640f;
        // Slow again this soon after it was undone: that was too early.
        const float k_TooEarly = 15f;

        float m_Seconds;
        int m_Frames;
        double m_Graphics;
        int m_Slow;
        float m_LightFor;
        float m_SinceEased = float.PositiveInfinity;
        float m_Hold = k_FirstHold;

        // How long two frames are worked on at once after a Bluetooth device came or went, in seconds: iOS shows its own message over the app meanwhile, and with one the picture stopped for
        // a second, twice (2026-12-31).
        public const float k_SpareSeconds = 4f;

        int m_Queue = 1;
        float m_SpareFor;

        // How many frames are worked on at once, 1 or 2.
        public int Queue => m_SpareFor > 0f ? 2 : m_Queue;
        public int Step { get; private set; }

        // What to ask of Unity: one only when that can be taken (DeviceState.TakesOneFrame), or if it's one already.
        public static int Allowed(int wanted, int now, bool takesOne) => wanted > 1 || takesOne || now == 1 ? wanted : 2;

        // How large to draw the eyes, from the scale the user has set.
        public float Scale(float scale) => ScaleAt(scale, Step);

        public static float ScaleAt(float scale, int step)
        {
            var smaller = scale * k_Shares[step];
            return scale < k_LeastScale ? scale : smaller < k_LeastScale ? k_LeastScale : smaller;
        }

        // A device came or went, or the screen stopped asking. Nothing else is learned from it.
        public void Spare() => m_SpareFor = k_SpareSeconds;

        // Every frame: how long it took, in seconds, how long the graphics took, in milliseconds, and whether the phone is about to overheat (DeviceState.IsHot). scale is the user's. True if something changed.
        public bool Update(float deltaTime, float graphics, bool hot, float scale)
        {
            m_SinceEased += deltaTime;
            if (m_SpareFor > 0f)
            {
                // A long stop doesn't count, since right after it is when it's needed.
                m_SpareFor -= deltaTime > k_Hitch ? 0f : deltaTime;
                Restart();
                return m_SpareFor <= 0f && m_Queue < 2;
            }
            if (deltaTime > k_Hitch)
            {
                Restart();
                return false;
            }
            m_Seconds += deltaTime;
            m_Graphics += graphics;
            m_Frames++;
            if (m_Seconds < k_WindowSeconds)
                return false;
            var rate = m_Frames / m_Seconds;
            var typical = (float)(m_Graphics / m_Frames);
            var seconds = m_Seconds;
            Restart();
            if (rate < k_SlowRate)
            {
                m_LightFor = 0f;
                if (++m_Slow < k_SlowWindows)
                    return false;
                m_Slow = 0;
                return Relieve(typical, scale);
            }
            m_Slow = 0;
            // On the point of overheating nothing is added.
            m_LightFor = HasRoom(typical, scale) && !hot ? m_LightFor + seconds : 0f;
            return m_LightFor >= m_Hold && Ease();
        }

        // What drawing takes goes by how many pixels there are.
        bool HasRoom(float graphics, float scale)
        {
            if (Step == 0)
                return graphics < k_Light;
            var larger = ScaleAt(scale, Step - 1) / ScaleAt(scale, Step);
            return graphics * larger * larger < k_Fits;
        }

        bool Relieve(float graphics, float scale)
        {
            if (m_SinceEased < k_TooEarly)
                m_Hold = System.Math.Min(k_MostHold, m_Hold * 2f);
            m_SinceEased = float.PositiveInfinity;
            if (m_Queue < 2)
            {
                m_Queue = 2;
                return true;
            }
            if (graphics < k_Heavy || Step + 1 >= k_Shares.Length || ScaleAt(scale, Step + 1) >= ScaleAt(scale, Step))
                return false;
            Step++;
            return true;
        }

        bool Ease()
        {
            m_LightFor = 0f;
            if (Step > 0)
                Step--;
            else if (m_Queue > 1)
                m_Queue--;
            else
                return false;
            m_SinceEased = 0f;
            return true;
        }

        void Restart()
        {
            m_Seconds = 0f;
            m_Graphics = 0;
            m_Frames = 0;
        }
    }
}
