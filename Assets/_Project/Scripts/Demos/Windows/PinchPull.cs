using UnityEngine;

namespace CardboardXR.Demos
{
    // Tells a pinch that pulls something along, as a list or a page, from one that presses it, and how far it has pulled. Everything that scrolls uses it, so it feels the same
    // everywhere. A hand that moves quickly is blurred in the camera's picture, and its fingers may seem to open for a moment: a pinch right after one that pulled goes on
    // pulling, and never presses anything. Nor does the hand's place jumping, when it's found again, pull anything.
    public sealed class PinchPull
    {
        // How far the hand goes up or down before it's pulling, in meters.
        public const float k_Meters = 0.022f;
        // A hand that's lost while it pinches was only pressing if it had gone no farther than this, in meters.
        const float k_StillMeters = 0.01f;
        // A pinch this soon after a pull is the same one, in seconds.
        public const float k_AgainSeconds = 0.4f;
        // Farther between two frames, in meters, is tracking that jumped.
        const float k_Jump = 0.1f;
        const float k_SmoothSeconds = 0.03f;

        Vector3 m_Last;
        float m_Smooth;
        float m_Raw;
        float m_EndedAt = float.NegativeInfinity;

        public bool IsHeld { get; private set; }

        // Whether this pinch pulls, so it presses nothing.
        public bool IsPulling { get; private set; }

        public void Begin(Vector3 hand, float now)
        {
            IsHeld = true;
            IsPulling = now - m_EndedAt < k_AgainSeconds;
            m_Last = hand;
            m_Raw = m_Smooth = 0f;
        }

        // Each frame of the pinch: how far it pulled up since the last, in meters.
        public float Move(Vector3 hand, Vector3 up, float deltaTime)
        {
            if (!IsHeld)
                return 0f;
            var by = hand - m_Last;
            m_Last = hand;
            if (by.sqrMagnitude < k_Jump * k_Jump)
                m_Raw += Vector3.Dot(by, up);
            if (!IsPulling)
            {
                if (Mathf.Abs(m_Raw) < k_Meters)
                    return 0f;
                IsPulling = true;
                // From here, so it doesn't jump by what it took to tell.
                m_Raw = m_Smooth = 0f;
                return 0f;
            }
            var before = m_Smooth;
            m_Smooth = Mathf.Lerp(m_Smooth, m_Raw, 1f - Mathf.Exp(-deltaTime / k_SmoothSeconds));
            return m_Smooth - before;
        }

        // The pinch is over, or its hand was lost: whether it pulled, or seemed about to, and so presses nothing.
        public bool End(float now, bool lost = false)
        {
            if (IsHeld && IsPulling)
                m_EndedAt = now;
            IsHeld = false;
            return IsPulling || lost && Mathf.Abs(m_Raw) > k_StillMeters;
        }

        public void Reset()
        {
            IsHeld = IsPulling = false;
            m_EndedAt = float.NegativeInfinity;
        }
    }
}
