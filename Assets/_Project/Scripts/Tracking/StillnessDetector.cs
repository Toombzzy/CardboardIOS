using System;

namespace CardboardXR.Tracking
{
    // Says when the head is still, from the motion sensors alone: it turns slowly and nothing pushes it. A
    // head at rest still sways a little, so neither has to be nothing. It takes a moment of stillness to
    // count, and one push to stop.
    public sealed class StillnessDetector
    {
        // In radians a second and m/s^2.
        const double k_MaxTurn = 3 * Math.PI / 180;
        const double k_MaxPush = 0.12;
        const double k_SecondsToStart = 0.5;
        // The push is what differs from the last second or so, which leaves out the accelerometer's bias and
        // gravity leaking in through a tilt error, smoothed over a few samples against their noise.
        const double k_RestSeconds = 1;
        const double k_SmoothSeconds = 0.04;
        const double k_TurnSmoothSeconds = 0.1;
        // Samples further apart than this say nothing about what happened between them.
        const double k_MaxGapSeconds = 0.2;

        Vector3d m_Rest;
        Vector3d m_Smooth;
        double m_Turn;
        long m_LastPushNs;
        long m_LastTurnNs;
        long m_StillSinceNs;
        long m_NowNs;
        bool m_HasPush;

        public bool IsStill => m_HasPush && m_StillSinceNs != 0 && (m_NowNs - m_StillSinceNs) * 1e-9 >= k_SecondsToStart;

        public void Reset()
        {
            m_HasPush = false;
            m_LastPushNs = m_LastTurnNs = m_StillSinceNs = m_NowNs = 0;
            m_Turn = 0;
        }

        // Linear acceleration, gravity removed, in a level frame.
        public void AddAcceleration(long timeNs, Vector3d acceleration)
        {
            var seconds = (timeNs - m_LastPushNs) * 1e-9;
            if (m_HasPush && seconds <= 0)
                return;
            m_LastPushNs = timeNs;
            if (!m_HasPush || seconds > k_MaxGapSeconds)
            {
                m_HasPush = true;
                m_Rest = m_Smooth = acceleration;
                m_StillSinceNs = 0;
                return;
            }
            m_Smooth += (acceleration - m_Smooth) * (1 - Math.Exp(-seconds / k_SmoothSeconds));
            m_Rest += (acceleration - m_Rest) * (1 - Math.Exp(-seconds / k_RestSeconds));
            Judge(timeNs);
        }

        // How fast the head turns, in radians a second.
        public void AddTurn(long timeNs, double radiansPerSecond)
        {
            var seconds = (timeNs - m_LastTurnNs) * 1e-9;
            if (seconds <= 0)
                return;
            m_Turn = seconds > k_MaxGapSeconds
                ? radiansPerSecond
                : m_Turn + (radiansPerSecond - m_Turn) * (1 - Math.Exp(-seconds / k_TurnSmoothSeconds));
            m_LastTurnNs = timeNs;
            Judge(timeNs);
        }

        void Judge(long timeNs)
        {
            m_NowNs = Math.Max(m_NowNs, timeNs);
            if (m_Turn > k_MaxTurn || (m_Smooth - m_Rest).Length > k_MaxPush)
                m_StillSinceNs = 0;
            else if (m_StillSinceNs == 0)
                m_StillSinceNs = m_NowNs;
        }
    }
}
