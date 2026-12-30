using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo
{
    // Keeps one AR anchor in the room, made where the head was once 6DoF was tracking well, for HeadPoseFusion
    // to go back by after AR jumps (RoomReturn). AnchorPlacer turns the ARAnchorManager on and off with 6DoF, and
    // only the manager destroys anchors (see there).
    //   In the user's scanned room, once it's recognized, the scan itself is the anchor: RoomFinder keeps comparing the depth
    // sensor's view with it, so where it is in AR's space is known, and going back by it keeps menus, screens and the
    // room's shape together on the real room. An AR anchor is only as good as what AR has seen since the app started. Put it on the XR Origin.
    public class RoomAnchor : MonoBehaviour
    {
        // How long AR tracks before the anchor's made, and before trying again, in seconds.
        const float k_TrackedSeconds = 2f;
        const float k_RetrySeconds = 5f;

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] ARAnchorManager m_Anchors;

        SavedRoom m_Room;
        RoomFinder m_Finder;
        bool m_ByScan;
        // A spot in the scanned room near the user, in its axes, and which room and space that was in.
        Vector3 m_Spot;
        string m_SpotRoom;
        int m_SpotSpace;
        ARAnchor m_Anchor;
        bool m_Adding;
        float m_TrackedFor;
        float m_NextTry;

        void Awake()
        {
            TryGetComponent(out m_Room);
            TryGetComponent(out m_Finder);
        }

        void Update()
        {
            m_TrackedFor = m_Fusion.IsArTracking && Stability.IsTracking ? m_TrackedFor + Time.unscaledDeltaTime : 0f;
            // Through a moment's lost tracking it stays the anchor, but isn't gone by.
            var byScan = m_Room != null && !m_Room.IsScanning && m_Room.State == RoomState.Recognized && (m_ByScan && m_SpotRoom == m_Room.Id && m_SpotSpace == m_Room.Space || m_Room.IsKnown);
            if (byScan != m_ByScan || byScan && (m_SpotRoom != m_Room.Id || m_SpotSpace != m_Room.Space))
            {
                // Another spot, which is right where it is now.
                m_ByScan = byScan;
                m_Fusion.ForgetRoomAnchor();
                if (byScan)
                {
                    m_Spot = SavedRoom.InRoom(new Pose(m_Fusion.EyesInSession, Quaternion.identity), m_Room.InSession).position;
                    m_SpotRoom = m_Room.Id;
                    m_SpotSpace = m_Room.Space;
                }
                Debug.Log(byScan ? "[Pose] The scanned room is the anchor now" : "[Pose] The scanned room is no longer the anchor");
            }
            if (byScan)
            {
                m_Fusion.SetRoomAnchor(m_Room.InSession, m_Spot, Stability.IsTracking);
                if (m_Finder != null && m_Finder.IsLiningUp)
                    m_Fusion.AcceptRoomAnchor();
                return;
            }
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
