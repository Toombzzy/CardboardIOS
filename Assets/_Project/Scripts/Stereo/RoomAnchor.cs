using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo
{
    // Keeps one AR anchor in the room, made where the head was once 6DoF was tracking well, for HeadPoseFusion
    // to go back by after AR jumps (RoomReturn). AnchorPlacer turns the ARAnchorManager on and off with 6DoF, and
    // only the manager destroys anchors (see there). Put it on the XR Origin.
    public class RoomAnchor : MonoBehaviour
    {
        // How long AR tracks before the anchor's made, and before trying again, in seconds.
        const float k_TrackedSeconds = 2f;
        const float k_RetrySeconds = 5f;

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] ARAnchorManager m_Anchors;

        ARAnchor m_Anchor;
        bool m_Adding;
        float m_TrackedFor;
        float m_NextTry;

        void Update()
        {
            m_TrackedFor = m_Fusion.IsArTracking && Stability.IsTracking ? m_TrackedFor + Time.unscaledDeltaTime : 0f;
            if (m_Anchor == null)
            {
                m_Fusion.ForgetRoomAnchor();
                if (!m_Adding && m_TrackedFor >= k_TrackedSeconds && Time.unscaledTime >= m_NextTry && m_Anchors.enabled && m_Anchors.subsystem != null)
                    Add();
                return;
            }
            // This is on the XR Origin, which stands for the session's space.
            var at = m_Anchor.transform;
            m_Fusion.SetRoomAnchor(new Pose(transform.InverseTransformPoint(at.position), Quaternion.Inverse(transform.rotation) * at.rotation),
                m_Anchor.trackingState == TrackingState.Tracking && Stability.IsTracking);
        }

        async void Add()
        {
            m_Adding = true;
            m_NextTry = Time.unscaledTime + k_RetrySeconds;
            try
            {
                var result = await m_Anchors.TryAddAnchorAsync(new Pose(m_Fusion.transform.position, Quaternion.identity));
                if (this == null)
                    return;
                if (result.status.IsSuccess() && result.value != null)
                {
                    m_Anchor = result.value;
                    Debug.Log("[Pose] Anchored the room, to go back by after a jump");
                }
                else
                {
                    Debug.LogWarning($"[Pose] AR didn't anchor the room: {result.status}");
                }
            }
            finally
            {
                m_Adding = false;
            }
        }
    }
}
