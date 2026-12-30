using UnityEngine;

namespace CardboardXR.Hands
{
    // The palm's speed from its last few places: the straight line that fits them best, which wavers far
    // less than the step between the last two. Pure, for testing.
    public class PalmSpeed
    {
        public const float k_WindowSeconds = 0.085f;
        public const int k_MinPlaces = 3;

        int m_Count;
        double m_SumT;
        double m_SumTT;
        Vector3 m_SumP;
        Vector3 m_SumTP;

        public void Begin()
        {
            m_Count = 0;
            m_SumT = m_SumTT = 0;
            m_SumP = m_SumTP = Vector3.zero;
        }

        // A place, and its time in seconds from the latest one's (0 or less).
        public void Add(Vector3 place, float time)
        {
            m_Count++;
            m_SumT += time;
            m_SumTT += time * time;
            m_SumP += place;
            m_SumTP += place * time;
        }

        // In meters a second. False with too few places to tell.
        public bool TryGet(out Vector3 speed)
        {
            speed = Vector3.zero;
            var spread = m_SumTT - m_SumT * m_SumT / Mathf.Max(1, m_Count);
            if (m_Count < k_MinPlaces || spread < 1e-6)
                return false;
            speed = (m_SumTP - m_SumP * (float)(m_SumT / m_Count)) / (float)spread;
            return true;
        }
    }
}
