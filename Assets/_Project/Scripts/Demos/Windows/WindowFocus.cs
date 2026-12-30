using UnityEngine;

namespace CardboardXR.Demos
{
    // Which app's window is in use. Looking at another one for k_DwellSeconds, or a game for less, moves on to it; looking past it for a
    // moment, or slipping off it for less than k_SlipSeconds, doesn't count.
    public sealed class WindowFocus
    {
        public const float k_DwellSeconds = 1.5f;
        // A game goes on sooner.
        public const float k_GameDwellSeconds = 0.8f;
        public const float k_SlipSeconds = 0.25f;

        float m_Dwell = k_DwellSeconds;
        float m_LookedFor;
        float m_AwayFor;

        // The window being looked at that isn't in use yet, or null.
        public object On { get; private set; }

        // How much of the time it has been looked at, from 0 to 1.
        public float Progress => On == null ? 0f : Mathf.Clamp01(m_LookedFor / m_Dwell);

        public void Reset()
        {
            On = null;
            m_LookedFor = m_AwayFor = 0f;
        }

        // Each frame, with the window looked at (null for none) and the one in use, and how long that one has to be looked at. Returns the one to move on to, or null.
        public object Update(object lookedAt, object inUse, float seconds, float dwell = k_DwellSeconds)
        {
            m_Dwell = dwell;
            if (On != null && (On == inUse || lookedAt == inUse && lookedAt != null))
                Reset();
            if (lookedAt == null || lookedAt == inUse)
            {
                m_AwayFor += seconds;
                if (m_AwayFor > k_SlipSeconds)
                    Reset();
                return null;
            }
            if (lookedAt != On)
            {
                Reset();
                On = lookedAt;
            }
            m_AwayFor = 0f;
            m_LookedFor += seconds;
            if (m_LookedFor < dwell)
                return null;
            Reset();
            return lookedAt;
        }
    }
}
