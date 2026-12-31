using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Interaction
{
    // Cardboard's gaze reticle: a dot straight ahead that grows into a ring over something clickable.
    // It sits at the distance of whatever the gaze hits, so both eyes converge on the target, and its
    // size is set in degrees, so it looks the same at any distance. The sizes and growth speed follow
    // the Google VR SDK's GvrReticlePointer. Put it on a unit quad using the CardboardXR/Reticle
    // shader, as a child of the GazePointer.
    [RequireComponent(typeof(MeshRenderer))]
    public class GazeReticle : MonoBehaviour
    {
        static readonly int k_Inner = Shader.PropertyToID("_Inner");
        static readonly int k_Outer = Shader.PropertyToID("_Outer");
        static readonly int k_Outline = Shader.PropertyToID("_Outline");
        static readonly int k_Color = Shader.PropertyToID("_Color");

        [Tooltip("Diameter of the dot, in degrees.")]
        [SerializeField] float m_DotDegrees = 0.5f;
        [Tooltip("How much the inner and outer diameters grow over something clickable, in degrees.")]
        [SerializeField] float m_GrowthDegrees = 1.5f;
        [SerializeField] float m_GrowthSpeed = 8f;
        [Tooltip("Width of the dark edge that keeps the reticle visible on light surfaces, in degrees.")]
        [SerializeField] float m_OutlineDegrees = 0.1f;
        [Tooltip("Closer than this, the eyes can't comfortably converge on the reticle.")]
        [SerializeField] float m_MinDistance = 0.3f;
        [SerializeField] Color m_Color = new(1f, 1f, 1f, 0.9f);
        [Tooltip("While the camera sees a hand, so a pinch will click.")]
        [SerializeField] Color m_HandColor = new(0.45f, 0.85f, 1f, 0.95f);

        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Block;
        // One over how far away it is and is going: what each eye sees goes by that.
        float m_Near = 0.5f;
        float m_ToNear = 0.5f;
        const float k_MoveSeconds = 0.08f;
        bool m_Interactive;
        // 0 is the dot, 1 the full ring.
        float m_Growth;

        // Whether a hand is in the camera's view, ready to pinch: the reticle turns light blue, since
        // otherwise nothing says whether a pinch will register.
        public bool HandSeen { get; set; }

        // distance: 0 to leave it as far away as it was.
        public void SetTarget(float distance, bool interactive)
        {
            if (distance > 0f)
                m_ToNear = 1f / Mathf.Max(distance, m_MinDistance);
            m_Interactive = interactive;
        }

        void Awake()
        {
            m_Renderer = GetComponent<MeshRenderer>();
            m_Block = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            m_Growth = Mathf.Lerp(m_Growth, m_Interactive ? 1f : 0f, Mathf.Clamp01(Time.unscaledDeltaTime * m_GrowthSpeed));

            // Gliding there: the depth of a real surface is never still.
            m_Near = Mathf.Lerp(m_Near, m_ToNear, 1f - Mathf.Exp(-Time.unscaledDeltaTime / k_MoveSeconds));
            var distance = 1f / m_Near;

            // Radii per meter of distance.
            var scale = VisionSettings.PointerSize.Value / 100f;
            var inner = RadiusForDiameter(scale * m_GrowthDegrees * m_Growth);
            var outer = RadiusForDiameter(scale * (m_DotDegrees + m_GrowthDegrees * m_Growth));
            var outline = Mathf.Tan(m_OutlineDegrees * Mathf.Deg2Rad);
            var quadRadius = outer + outline;

            transform.localPosition = new Vector3(0f, 0f, distance);
            var size = 2f * quadRadius * distance;
            transform.localScale = new Vector3(size, size, 1f);
            m_Block.SetFloat(k_Inner, inner / quadRadius);
            m_Block.SetFloat(k_Outer, outer / quadRadius);
            m_Block.SetFloat(k_Outline, outline / quadRadius);
            m_Block.SetColor(k_Color, HandSeen ? m_HandColor : m_Color);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        static float RadiusForDiameter(float degrees) => Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad);
    }
}
