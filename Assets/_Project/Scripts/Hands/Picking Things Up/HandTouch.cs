using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Lets the tracked hand bat things about: small bodies at its fingertips and palm, which physics has push whatever they meet. Only a hand that moves quickly has them.
    // One that reaches for something comes slowly, and would otherwise knock it away before it could take it, and one that pinches holds things (HandInteractorRig).
    // They're there only while there's something in the room to push (RoomObject).
    [DefaultExecutionOrder(-90)]
    public class HandTouch : MonoBehaviour
    {
        // How fast the palm goes when it starts to push, and when it no longer does, in meters a second.
        public const float k_PushSpeed = 0.45f;
        public const float k_StillSpeed = 0.2f;
        // After letting go, so that what was just thrown isn't hit by the hand that threw it, in seconds.
        const float k_AfterPinchSeconds = 0.4f;
        // Farther than this between two steps, in meters, is tracking that jumped.
        const float k_Jump = 0.15f;
        const float k_SpeedSeconds = 0.05f;
        const float k_TipRadius = 0.01f;
        const float k_PalmRadius = 0.035f;
        const int k_Bodies = 6;

        HandTracker m_Tracker;
        HandInteractorRig m_Rig;
        GameObject m_Hand;
        readonly Rigidbody[] m_Bodies = new Rigidbody[k_Bodies];
        readonly Vector3[] m_At = new Vector3[k_Bodies];
        Vector3 m_LastPalm;
        bool m_HasLast;
        float m_Speed;
        bool m_Pushes;
        float m_LastPinch = float.NegativeInfinity;

        public void Initialize(HandTracker tracker, HandInteractorRig rig)
        {
            m_Tracker = tracker;
            m_Rig = rig;
        }

        // Whether a hand this fast pushes, by whether it did. Public, for testing.
        public static bool Pushes(bool did, float speed) => speed > (did ? k_StillSpeed : k_PushSpeed);

        void FixedUpdate()
        {
            if (RoomObject.Count == 0 || !VisionSettings.HandPush.On || m_Tracker == null || !m_Tracker.isActiveAndEnabled || !m_Tracker.IsTracking || !m_Rig.IsUsersHand)
            {
                m_HasLast = false;
                m_Speed = 0f;
                Show(false);
                return;
            }
            var joints = m_Tracker.Joints;
            for (var i = 0; i < 5; i++)
                m_At[i] = joints[4 * (i + 1)];
            var palm = m_At[5] = (joints[0] + joints[5] + joints[17]) / 3f;
            var moved = m_HasLast ? Vector3.Distance(palm, m_LastPalm) : 0f;
            var jumped = !m_HasLast || moved > k_Jump;
            m_LastPalm = palm;
            m_HasLast = true;
            m_Speed = jumped ? 0f : Mathf.Lerp(m_Speed, moved / Time.fixedDeltaTime, 1f - Mathf.Exp(-Time.fixedDeltaTime / k_SpeedSeconds));
            if (m_Rig.IsPinching)
                m_LastPinch = Time.time;
            var pushes = !jumped && Time.time - m_LastPinch > k_AfterPinchSeconds && Pushes(m_Pushes, m_Speed);
            Show(pushes);
        }

        void Show(bool pushes)
        {
            var starts = pushes && !m_Pushes;
            m_Pushes = pushes;
            if (!pushes)
            {
                if (m_Hand != null && m_Hand.activeSelf)
                    m_Hand.SetActive(false);
                return;
            }
            if (m_Hand == null)
                Make();
            if (starts)
            {
                // Where it is now, without having come from where it was last.
                for (var i = 0; i < k_Bodies; i++)
                    m_Bodies[i].transform.position = m_At[i];
                m_Hand.SetActive(true);
                return;
            }
            for (var i = 0; i < k_Bodies; i++)
                m_Bodies[i].MovePosition(m_At[i]);
        }

        void Make()
        {
            m_Hand = new GameObject("Hand Touch");
            m_Hand.SetActive(false);
            for (var i = 0; i < k_Bodies; i++)
            {
                // Neither the gaze nor the hand's own ray sees them there.
                var made = new GameObject(i < 5 ? $"Fingertip {i}" : "Palm") { layer = RoomSurfaces.k_RoomLayer };
                made.transform.SetParent(m_Hand.transform, false);
                made.AddComponent<SphereCollider>().radius = i < 5 ? k_TipRadius : k_PalmRadius;
                var body = m_Bodies[i] = made.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
        }

        void OnDisable() => Show(false);

        void OnDestroy()
        {
            if (m_Hand != null)
                Destroy(m_Hand);
        }
    }
}
