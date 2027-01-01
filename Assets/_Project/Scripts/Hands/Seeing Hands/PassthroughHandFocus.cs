using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Tells passthrough while a hand is in the image, so it isn't remembered as part of the room, and how quickly it moves. Brief
    // tracking gaps still count.
    public class PassthroughHandFocus : MonoBehaviour
    {
        [SerializeField] HandTracker m_Tracker;
        [SerializeField] PassthroughController m_Passthrough;
        [Tooltip("How long the hand can be lost and still count as in the image.")]
        [SerializeField] float m_HoldSeconds = 0.5f;

        float m_LastSeen = float.NegativeInfinity;

        // Before PassthroughController places the image in LateUpdate.
        void Update()
        {
            m_Passthrough.FollowHand(m_Tracker.IsTracking ? m_Tracker.Joints[9] : null);
            if (m_Tracker.IsTracking)
            {
                m_LastSeen = Time.unscaledTime;
                m_Passthrough.FocusDistance = m_Tracker.HandDistance;
            }
            else if (Time.unscaledTime - m_LastSeen > m_HoldSeconds)
            {
                m_Passthrough.FocusDistance = null;
            }
        }
    }
}
