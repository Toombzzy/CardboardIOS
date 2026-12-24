using System;

namespace CardboardXR.Tracking
{
    // Holds a position while the head is still, so AR's drift doesn't move the view. What AR says is added to
    // Offset, which takes up the drift while holding and stays as it is otherwise, so movement always shows at
    // full size.
    //   The sensors feel a movement start, not one that goes on steadily, so a lean slow enough to start
    // unfelt looks still. By its speed: slower than k_DriftSpeed is drift; up to k_FeltSpeed may be such a
    // lean, so it's let through, with what was held of it; and faster would have been felt, so it's AR
    // sliding.
    public sealed class StillHold
    {
        // In m/s.
        public const double k_DriftSpeed = 0.015;
        public const double k_FeltSpeed = 0.06;
        const double k_SlideSpeed = 0.01;
        // The speed is measured across this long, in seconds, and a lean must also have come this far, in
        // meters: a sway comes back.
        const double k_SpeedSeconds = 0.8;
        const double k_LeanMeters = 0.015;
        // What was held of a lean is given back over about this long, in seconds.
        const double k_GiveBackSeconds = 0.25;
        // After a lean, holding waits this long, in seconds, at drift's speed.
        const double k_AgainSeconds = 1;

        Vector3d m_Held;
        Vector3d m_OffsetBefore;
        Vector3d m_GiveBack;
        Vector3d m_From;
        long m_FromNs;
        long m_LastNs;
        long m_SlowSinceNs;
        double m_Speed;
        bool m_Leaning;

        // Added to AR's positions.
        public Vector3d Offset { get; private set; }

        public bool IsHolding { get; private set; }

        // Whether AR's position is on the move although the head is still, so it's wrong or about to be.
        public bool IsSliding => IsHolding && m_Speed > k_SlideSpeed;

        public void Reset()
        {
            Offset = m_GiveBack = Vector3d.Zero;
            IsHolding = m_Leaning = false;
            m_LastNs = m_FromNs = m_SlowSinceNs = 0;
            m_Speed = 0;
        }

        // Takes what's left to put right into the offset at once, and stops holding: AR's positions are about
        // to be moved to meet the view.
        public void Release()
        {
            IsHolding = false;
            m_GiveBack = Vector3d.Zero;
            m_FromNs = 0;
        }

        // position is AR's now, before Offset.
        public void Update(long timeNs, Vector3d position, bool still)
        {
            var seconds = m_LastNs == 0 ? 0 : Math.Max(0, (timeNs - m_LastNs) * 1e-9);
            m_LastNs = timeNs;
            MeasureSpeed(timeNs, position);
            GiveBack(seconds);

            if (!still)
            {
                IsHolding = m_Leaning = false;
                return;
            }
            if (m_Leaning)
            {
                if (m_Speed > k_DriftSpeed)
                    m_SlowSinceNs = timeNs;
                if ((timeNs - m_SlowSinceNs) * 1e-9 < k_AgainSeconds)
                    return;
                m_Leaning = false;
            }
            if (!IsHolding)
            {
                IsHolding = true;
                m_Held = position + Offset;
                m_OffsetBefore = Offset;
                m_FromNs = 0;
                m_Speed = 0;
                return;
            }
            Offset = m_Held - position;
            if (m_Speed <= k_DriftSpeed || m_Speed >= k_FeltSpeed || (Offset - m_OffsetBefore).Length < k_LeanMeters)
                return;
            IsHolding = false;
            m_Leaning = true;
            m_SlowSinceNs = timeNs;
            m_GiveBack = m_OffsetBefore - Offset;
        }

        void MeasureSpeed(long timeNs, Vector3d position)
        {
            if (m_FromNs == 0)
            {
                m_From = position;
                m_FromNs = timeNs;
                return;
            }
            var seconds = (timeNs - m_FromNs) * 1e-9;
            if (seconds < k_SpeedSeconds)
                return;
            m_Speed = (position - m_From).Length / seconds;
            m_From = position;
            m_FromNs = timeNs;
        }

        void GiveBack(double seconds)
        {
            var step = m_GiveBack * (1 - Math.Exp(-seconds / k_GiveBackSeconds));
            Offset += step;
            m_GiveBack -= step;
        }
    }
}
