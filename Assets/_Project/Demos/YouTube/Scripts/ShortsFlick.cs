using UnityEngine;

namespace CardboardXR.Demos.YouTube
{
    // Goes through Shorts with the hand, as with a finger on a phone: pinch on the video and move the hand up for the next one or down for the one before. One video for each
    // pinch, however far it goes, and one that follows right after, as when the fingers seem to open for a moment, is still the same.
    public sealed class ShortsFlick
    {
        // How far the pinching hand goes, in meters, and how much more up or down than aside.
        public const float k_Meters = 0.035f;
        const float k_Upright = 1.2f;
        // Farther between two frames is tracking that jumped.
        const float k_Jump = 0.1f;

        Vector3 m_Last;
        Vector2 m_Moved;
        bool m_IsHeld;
        float m_FlickedAt = float.NegativeInfinity;

        public void Begin(Vector3 hand, float now)
        {
            m_IsHeld = now - m_FlickedAt > PinchPull.k_AgainSeconds;
            m_Last = hand;
            m_Moved = Vector2.zero;
        }

        public void End() => m_IsHeld = false;

        // While the hand pinches: 1 for the next video, -1 for the one before, or 0.
        public int Move(Vector3 hand, Transform head, float now)
        {
            if (!m_IsHeld)
                return 0;
            var by = hand - m_Last;
            m_Last = hand;
            if (by.sqrMagnitude < k_Jump * k_Jump)
                m_Moved += new Vector2(Vector3.Dot(by, head.right), Vector3.Dot(by, head.up));
            if (Mathf.Abs(m_Moved.y) < k_Meters || Mathf.Abs(m_Moved.y) < k_Upright * Mathf.Abs(m_Moved.x))
                return 0;
            m_IsHeld = false;
            m_FlickedAt = now;
            return m_Moved.y > 0f ? 1 : -1;
        }
    }
}
