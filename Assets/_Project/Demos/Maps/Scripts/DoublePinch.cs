using UnityEngine;

namespace CardboardXR.Demos.Maps
{
    // Two pinches soon after each other at about the same place. Places are shares of the page.
    public class DoublePinch
    {
        public const float k_Seconds = 0.8f;
        public const float k_Near = 0.08f;

        float m_LastAt = float.NegativeInfinity;
        Vector2 m_Last;

        // Whether this one is the second. A third starts over.
        public bool Add(float time, Vector2 at)
        {
            var second = time - m_LastAt <= k_Seconds && Vector2.Distance(at, m_Last) <= k_Near;
            m_LastAt = second ? float.NegativeInfinity : time;
            m_Last = at;
            return second;
        }

        public void Forget() => m_LastAt = float.NegativeInfinity;
    }
}
