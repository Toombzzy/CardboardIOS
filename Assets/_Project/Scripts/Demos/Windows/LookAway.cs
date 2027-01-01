using UnityEngine;

namespace CardboardXR.Demos
{
    // Whether a game goes on: as long as it's looked at, and for k_Seconds after. Then it waits until it's looked at again. A glance across it doesn't count.
    public sealed class LookAway
    {
        public const float k_Seconds = 3f;
        public const float k_BackSeconds = 0.15f;
        // An app that waits isn't asked in every frame (Demo.BackgroundSeconds), and one that slept wasn't for long: no more than this counts.
        const float k_MostAtOnce = 0.25f;

        float m_AwayFor;
        float m_BackFor;
        float m_Last = float.NaN;

        public bool GoesOn { get; private set; } = true;

        // now: in seconds.
        public bool Update(bool lookedAt, float now)
        {
            var seconds = float.IsNaN(m_Last) ? 0f : Mathf.Clamp(now - m_Last, 0f, k_MostAtOnce);
            m_Last = now;
            m_AwayFor = lookedAt ? 0f : m_AwayFor + seconds;
            m_BackFor = lookedAt ? m_BackFor + seconds : 0f;
            if (m_AwayFor >= k_Seconds)
                GoesOn = false;
            else if (m_BackFor >= k_BackSeconds)
                GoesOn = true;
            return GoesOn;
        }

        // It was just opened or picked.
        public void Reset()
        {
            m_AwayFor = m_BackFor = 0f;
            m_Last = float.NaN;
            GoesOn = true;
        }
    }
}
