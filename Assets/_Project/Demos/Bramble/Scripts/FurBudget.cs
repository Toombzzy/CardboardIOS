using UnityEngine;

namespace CardboardXR.Demos.Bramble
{
    // How many layers of fur the phone has time for. From close by the animal fills the view and each layer is drawn over all of it: on the iPhone that took 130 ms for one picture of 16.7, and the
    // view stuttered and flashed (2027-01-01). So layers go as soon as pictures come late, two at a time, and come back one by one while none do. What the graphics take says little
    // below that: the iPhone slows its graphics chip down until the work just fits. Pure, for testing.
    public sealed class FurBudget
    {
        public const int k_Fewest = 2;
        // It starts with few, as the phone has enough to do while it comes in.
        public const int k_First = 4;
        // In milliseconds and in seconds.
        const float k_LateGraphics = 17f;
        const float k_LateFrame = 0.022f;
        // A stop this long is something being loaded.
        const float k_Hitch = 0.25f;
        const float k_SecondsToFewer = 0.1f;
        const float k_SecondsToMore = 1.5f;
        const float k_MostToMore = 60f;
        // Late again this soon after one came back: that one was too many.
        const float k_TooEarly = 3f;

        readonly int m_Most;
        float m_LateFor;
        float m_FineFor;
        float m_Wait = k_SecondsToMore;
        float m_SinceMore = float.PositiveInfinity;

        public int Layers { get; private set; }

        public FurBudget(int most)
        {
            m_Most = most;
            Layers = Mathf.Min(k_First, most);
        }

        // Every frame: how long it took, in seconds, and how long the graphics did for the last one that's known, in milliseconds, 0 if none is.
        public int Update(float deltaTime, float graphics)
        {
            if (deltaTime > k_Hitch)
                return Layers;
            m_SinceMore += deltaTime;
            var isLate = graphics > k_LateGraphics || deltaTime > k_LateFrame;
            // A single late one now and then isn't the fur's doing.
            m_LateFor = Mathf.Max(0f, m_LateFor + (isLate ? deltaTime : -0.5f * deltaTime));
            m_FineFor = m_LateFor > 0f ? 0f : m_FineFor + deltaTime;
            if (m_LateFor >= k_SecondsToFewer)
            {
                m_LateFor = 0f;
                if (m_SinceMore < k_TooEarly)
                    m_Wait = Mathf.Min(k_MostToMore, 3f * m_Wait);
                m_SinceMore = float.PositiveInfinity;
                Layers = Mathf.Max(k_Fewest, Layers - 2);
            }
            else if (m_FineFor >= m_Wait && Layers < m_Most)
            {
                Layers++;
                m_FineFor = m_SinceMore = 0f;
            }
            return Layers;
        }
    }
}
