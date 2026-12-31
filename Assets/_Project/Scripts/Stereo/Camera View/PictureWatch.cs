namespace CardboardXR.Stereo
{
    // What to do when the camera's picture stops while it's wanted: iOS may take the camera away for a moment, and it doesn't always come back by itself.
    // First the picture is begun anew, which nothing else notices. If that doesn't help AR itself is, which keeps its place in the room if it can. Pure, for testing.
    public sealed class PictureWatch
    {
        public enum Step { None, Picture, Session }

        // Without one for this long, in seconds; for this much longer; and then again each time after this.
        public const float k_PictureSeconds = 2f;
        public const float k_SessionSeconds = 3f;
        public const float k_AgainSeconds = 10f;
        // What one frame counts at most, so that time in the background isn't time without a picture.
        const float k_MostStep = 0.1f;

        float m_Without;
        int m_Tries;

        // Each frame. canCome: whether there should be one, which takes the user's permission and AR running.
        public Step Update(bool hasNew, bool canCome, float deltaTime)
        {
            if (hasNew || !canCome)
            {
                m_Without = 0f;
                if (hasNew)
                    m_Tries = 0;
                return Step.None;
            }
            m_Without += deltaTime < k_MostStep ? deltaTime : k_MostStep;
            if (m_Without < (m_Tries == 0 ? k_PictureSeconds : m_Tries == 1 ? k_SessionSeconds : k_AgainSeconds))
                return Step.None;
            m_Without = 0f;
            return m_Tries++ == 0 ? Step.Picture : Step.Session;
        }
    }
}
