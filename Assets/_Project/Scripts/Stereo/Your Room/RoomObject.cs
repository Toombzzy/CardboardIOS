using UnityEngine;

namespace CardboardXR.Stereo
{
    // Marks a virtual thing as standing in the real room, whatever it is: a cube, or an animated figure. With the shader CardboardXR/RoomObject real things and the
    // user's hands cover it (RealThings), it has a soft shadow right under it (ContactShadow), and a hand can push it if it has a Rigidbody (HandTouch). Physics runs in
    // step with the view while there's one, so nothing that moves stutters. Without any, none of that runs. Goes with the thing's collider.
    public class RoomObject : MonoBehaviour
    {
        // One step for each frame.
        const float k_Step = 1f / 60f;
        // In meters a second. Tracking that jumps can look like a very fast hand.
        const float k_MaxSpeed = 6f;
        // How fast it comes out of what it's stuck in: gently, rather than being shot out.
        const float k_MaxOut = 1.5f;

        [Tooltip("Whether it has a soft shadow on the surface under it.")]
        [SerializeField] bool m_HasShadow = true;

        static int s_Count;
        static float s_UsualStep;

        ContactShadow m_Shadow;
        Collider m_Collider;

        // How many there are now.
        public static int Count => s_Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => s_Count = 0;

        void Awake()
        {
            m_Collider = GetComponentInChildren<Collider>();
            if (TryGetComponent<Rigidbody>(out var body))
            {
                body.maxLinearVelocity = k_MaxSpeed;
                body.maxDepenetrationVelocity = k_MaxOut;
            }
        }

        void OnEnable()
        {
            m_WantsReal = false;
            FollowSetting();
            if (s_Count++ > 0)
                return;
            s_UsualStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = k_Step;
        }

        void OnDisable()
        {
            if (m_WantsReal)
                RealThings.LetGo();
            m_WantsReal = false;
            m_Shadow?.Dispose();
            m_Shadow = null;
            if (--s_Count == 0)
                Time.fixedDeltaTime = s_UsualStep;
        }

        bool m_WantsReal;

        void FollowSetting()
        {
            if (VisionSettings.RealInFront.On == m_WantsReal)
                return;
            m_WantsReal = !m_WantsReal;
            if (m_WantsReal)
                RealThings.Want();
            else
                RealThings.LetGo();
        }

        void LateUpdate()
        {
            FollowSetting();
            if (!m_HasShadow || m_Collider == null)
                return;
            if (!VisionSettings.ThingShadows.On)
            {
                m_Shadow?.Hide();
                return;
            }
            m_Shadow ??= new ContactShadow();
            m_Shadow.Update(transform, m_Collider, Time.unscaledTime);
        }
    }
}
