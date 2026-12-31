namespace CardboardXR.Demos
{
    // For an app whose web page plays something: the phone goes on with it when the app wakes (Demo.OnSleep), but a page may have paused it by itself
    // meanwhile. Then Play has to be pressed once, and only if it was playing before.
    public struct PlaysOn
    {
        // Long enough for the page to go on by itself and say so.
        public const float k_Seconds = 1.5f;

        bool m_WasPlaying;
        float m_CheckAt;

        public void Sleep(bool playing)
        {
            m_WasPlaying = playing;
            m_CheckAt = 0f;
        }

        // Something else has been started: it stays paused.
        public void Cancel()
        {
            m_WasPlaying = false;
            m_CheckAt = 0f;
        }

        public void Wake(float now) => m_CheckAt = m_WasPlaying ? now + k_Seconds : 0f;

        // Each frame, once awake: whether to press Play now.
        public bool Needs(bool playing, float now)
        {
            if (m_CheckAt <= 0f || now < m_CheckAt)
                return false;
            m_CheckAt = 0f;
            return !playing;
        }
    }
}
