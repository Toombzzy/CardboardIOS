using UnityEngine;

namespace CardboardXR.Hands
{
    // Apple's model's say in 6DoF pinches, beside MediaPipe's (HandSubsystemFeed). Where the two agree, a
    // pinch starts or ends at once, without waiting for a second image to be sure. Where they plainly
    // disagree, it waits a little longer than usual. Where Apple's model can't tell, as when one
    // fingertip hides the other, everything goes as it does without it. Gaps are the fingertips'
    // distance over the palm's size in the image. Pure, for testing.
    public class PinchVote
    {
        // Plainly open, and how long that can hold back a pinch that MediaPipe's shape reads.
        public const float k_PlainlyOpen = 1.2f;
        public const float k_MaxHoldOffSeconds = 0.12f;
        // How long a plain pinch holds on against MediaPipe reading the fingers open.
        public const float k_MaxHoldOnSeconds = 0.2f;
        // Images in a row that Apple's model needs to end a pinch by itself, while MediaPipe has lost the
        // hand.
        public const int k_AloneResults = 3;

        float m_Gap = float.NaN;
        float m_Until = float.NegativeInfinity;
        float m_DisagreedSince = float.NaN;
        int m_Opens;

        // A new image's gap, NaN if the fingertips aren't both seen, and until when it counts, in seconds.
        public void Add(float gap, float openRatio, float until)
        {
            m_Gap = gap;
            m_Until = until;
            m_Opens = gap > openRatio ? m_Opens + 1 : 0;
        }

        public bool Knows(float now) => now <= m_Until && !float.IsNaN(m_Gap);

        public bool Closed(float now, float closeRatio) => Knows(now) && m_Gap < closeRatio;

        public bool Open(float now, float openRatio) => Knows(now) && m_Gap > openRatio;

        // MediaPipe's shape reads a pinch: whether to wait, because Apple's model plainly sees open fingers.
        public bool HoldsOff(float now) => Disagrees(now, Open(now, k_PlainlyOpen), k_MaxHoldOffSeconds);

        // MediaPipe reads open fingers: whether the pinch stays, because Apple's model plainly sees it.
        public bool HoldsOn(float now, float closeRatio) => Disagrees(now, Closed(now, closeRatio), k_MaxHoldOnSeconds);

        // While MediaPipe has no hand: whether Apple's model has seen the fingers open for long enough.
        public bool EndsAlone(float now) => Knows(now) && m_Opens >= k_AloneResults;

        // The two agree again, or there's nothing to agree on.
        public void Settle() => m_DisagreedSince = float.NaN;

        public void Reset()
        {
            m_Gap = float.NaN;
            m_Until = float.NegativeInfinity;
            m_Opens = 0;
            Settle();
        }

        bool Disagrees(float now, bool disagrees, float seconds)
        {
            if (!disagrees)
            {
                Settle();
                return false;
            }
            if (float.IsNaN(m_DisagreedSince))
                m_DisagreedSince = now;
            return now - m_DisagreedSince <= seconds;
        }
    }
}
