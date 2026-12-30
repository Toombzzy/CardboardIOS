using UnityEngine;

namespace CardboardXR.Hands
{
    // How fast the hand moves across the camera image, so the landmarker looks where the hand will be
    // rather than where it was in the last image: a quick hand could leave the region between two
    // images. The speed includes the head's turning, since it's measured in the image. Pure, for testing.
    public class HandMotion
    {
        // Images further apart than this don't give a speed, and it isn't carried on for longer.
        public const long k_MaxGapNs = 200_000_000;
        // The region moves by at most this share of its size, so the hand is still inside it if it stopped
        // instead: the region is twice the palm's size, which leaves about a quarter to spare each side.
        public const float k_MaxShift = 0.2f;
        // How much of each new speed goes into the smoothed one.
        const float k_Blend = 0.6f;

        Vector2 m_Palm;
        Vector2 m_Speed;
        long m_TimeNs;
        bool m_HasPalm;
        bool m_HasSpeed;

        // A result: the palm's middle in the image, in pixels, and the image's time.
        public void Add(Vector2 palm, long timeNs)
        {
            var gap = timeNs - m_TimeNs;
            if (m_HasPalm && gap > 0 && gap <= k_MaxGapNs)
            {
                var speed = (palm - m_Palm) / (gap * 1e-9f);
                m_Speed = m_HasSpeed ? Vector2.Lerp(m_Speed, speed, k_Blend) : speed;
                m_HasSpeed = true;
            }
            else
            {
                m_HasSpeed = false;
            }
            m_Palm = palm;
            m_TimeNs = timeNs;
            m_HasPalm = true;
        }

        // The last result's region, moved to where the hand should be in the image taken at a time.
        public HandRegion Predict(HandRegion region, long timeNs)
        {
            var gap = timeNs - m_TimeNs;
            if (m_HasSpeed && gap > 0 && gap <= k_MaxGapNs)
                region.center += Vector2.ClampMagnitude(m_Speed * (gap * 1e-9f), region.size * k_MaxShift);
            return region;
        }

        public void Reset()
        {
            m_HasPalm = false;
            m_HasSpeed = false;
        }
    }
}
