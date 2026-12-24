namespace CardboardXR.Hands
{
    // Keeps following a hand through a few poor camera images. One reading below the presence limit
    // used to drop the hand, ending its pinch and starting the search and the wait for a steady hand
    // over, and a pinch hides fingertips behind each other, which is just when readings are poor. The
    // first miss tries the same place in the image again, later ones look for the palm afresh, and
    // only k_Seconds of misses lose the hand, or k_BackedSeconds while Apple's model still sees it
    // (HandVision). Pure, for testing.
    public class HandGrace
    {
        public const float k_Seconds = 0.3f;
        public const float k_BackedSeconds = 1.5f;
        // How sure the landmarker must be that it sees a hand: to take a new one, and to keep one.
        public const float k_TakePresence = 0.5f;
        public const float k_KeepPresence = 0.3f;

        public enum Next
        {
            Retry,
            Search,
            Lost,
        }

        int m_Misses;
        float m_Since;

        // Whether a hand is being followed, including through misses.
        public bool Following { get; private set; }

        public float MinPresence => Following ? k_KeepPresence : k_TakePresence;

        public void Hit()
        {
            Following = true;
            m_Misses = 0;
        }

        // An image without a usable hand, at a time in seconds: what to do for the next one. backed: whether
        // another model still sees the hand.
        public Next Miss(float now, bool backed = false)
        {
            if (!Following)
                return Next.Lost;
            if (m_Misses++ == 0)
            {
                m_Since = now;
                return Next.Retry;
            }
            if (now - m_Since < (backed ? k_BackedSeconds : k_Seconds))
                return Next.Search;
            Reset();
            return Next.Lost;
        }

        public void Reset()
        {
            Following = false;
            m_Misses = 0;
        }
    }
}
