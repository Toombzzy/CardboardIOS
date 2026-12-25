using System;

namespace CardboardXR.Tracking
{
    // Takes the last millimeters of tremble out of a position. AR's fixes each land a millimeter or two off, which nobody
    // notices while moving, but which has everything near bounce a little while the head is as good as still.
    //   What's shown follows slowly, and is never more than k_Leash behind, so a movement of any speed trails by that and no
    // more.
    public sealed class SteadyPoint
    {
        // In meters.
        public const double k_Leash = 0.004;
        const double k_Seconds = 0.2;

        long m_LastNs;
        Vector3d m_Shown;

        public void Reset() => m_LastNs = 0;

        // Times are in nanoseconds; one no newer than the last changes nothing but the leash.
        public Vector3d Update(long timeNs, Vector3d position)
        {
            if (m_LastNs == 0)
            {
                m_LastNs = timeNs;
                return m_Shown = position;
            }
            var seconds = Math.Max(0, (timeNs - m_LastNs) * 1e-9);
            m_LastNs = Math.Max(m_LastNs, timeNs);
            m_Shown += (position - m_Shown) * (1 - Math.Exp(-seconds / k_Seconds));
            var behind = m_Shown - position;
            var length = behind.Length;
            if (length > k_Leash)
                m_Shown = position + behind * (k_Leash / length);
            return m_Shown;
        }
    }
}
