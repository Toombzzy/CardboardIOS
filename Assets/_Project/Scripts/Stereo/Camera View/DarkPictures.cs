namespace CardboardXR.Stereo
{
    // Counts the camera's pictures that come out far darker than the ones right before and after: black flashes, if they come from the camera. For the log (CameraShutter), to tell those
    // from ones the app makes itself by being late. Pure, for testing.
    public sealed class DarkPictures
    {
        const float k_Dark = 0.4f;
        // In a picture as dark as this there's nothing to go by, from 0 to 1.
        const float k_Least = 0.03f;

        float m_Before = -1f;
        float m_Last = -1f;

        public int Count { get; private set; }
        public int All { get; private set; }

        // brightness: of the picture as a whole, from 0 to 1.
        public void Add(float brightness)
        {
            All++;
            if (m_Before > k_Least && brightness > k_Least && m_Last < k_Dark * m_Before && m_Last < k_Dark * brightness)
                Count++;
            m_Before = m_Last;
            m_Last = brightness;
        }

        // For pictures that don't follow on from the last ones.
        public void Restart()
        {
            Count = All = 0;
            m_Before = m_Last = -1f;
        }
    }
}
