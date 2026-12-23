using UnityEngine;

namespace CardboardXR.Hands
{
    // Where to look for a hand that was just lost. For k_Seconds after it was last seen, every other
    // search looks closely at the part of the image it was last in, or went out through, where the palm
    // detector sees it larger than in the whole image; the ones between look everywhere, in case it came
    // back somewhere else. Pure, for testing.
    public class HandRecovery
    {
        public const float k_Seconds = 1.5f;
        // The part looked at, in sizes of the hand's region, and as shares of the image's shorter side.
        const float k_RegionSizes = 1.8f;
        const float k_MinShare = 0.5f;
        const float k_MaxShare = 0.85f;

        float m_SeenAt;
        bool m_LookedClosely;

        // Where the hand was last seen, if it has been.
        public HandRegion? LastRegion { get; private set; }

        public void Seen(HandRegion region, float now)
        {
            LastRegion = region;
            m_SeenAt = now;
            m_LookedClosely = false;
        }

        // Whether a hand was seen recently enough to look for it without waiting between searches.
        public bool IsActive(float now) => LastRegion.HasValue && now - m_SeenAt <= k_Seconds;

        // The part of the image the next search looks at.
        public Letterbox NextSearch(float now, int width, int height, int inputSize)
        {
            if (!IsActive(now) || m_LookedClosely)
            {
                m_LookedClosely = false;
                return Letterbox.Fit(width, height, inputSize);
            }
            m_LookedClosely = true;
            var region = LastRegion.Value;
            var shorter = Mathf.Min(width, height);
            var side = Mathf.Clamp(region.size * k_RegionSizes, shorter * k_MinShare, shorter * k_MaxShare);
            // Kept inside the image: past its edge there's nothing to see.
            var corner = new Vector2(
                Mathf.Clamp(region.center.x - side / 2f, 0f, width - side),
                Mathf.Clamp(region.center.y - side / 2f, 0f, height - side));
            return Letterbox.Part(corner, side, inputSize);
        }

        public void Reset()
        {
            LastRegion = null;
            m_LookedClosely = false;
        }
    }
}
