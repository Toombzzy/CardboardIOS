using CardboardXR.Hands;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Shows the tracked hand as a simple skeleton, colored by finger: its 21 joints as small spheres and
    // the bones between them as thin rods. It follows only the joints' positions, so it can't twist the
    // way a skinned hand mesh posed from the joints' noisy rotations did.
    // In 6DoF only, which is where the joints' places are known. In passthrough it's over the real hand, so it shows how well
    // that's tracked; the camera's picture never hides it. The Show hand joints setting turns it off.
    public class HandJointsView : MonoBehaviour
    {
        // Whether something that covers Unity's picture draws the hand itself, as YouTube's player does over all of the view.
        public static bool DrawnElsewhere { get; set; }

        // URP's main color property.
        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        // After the transparent queue, which holds the room boundary's grid, so the grid, which
        // ignores depth, never covers the hand.
        const int k_RenderQueue = 3150;
        // MediaPipe's hand connections: each finger from its base, and across the knuckles.
        public static readonly (int from, int to)[] k_Bones =
        {
            (0, 1), (1, 2), (2, 3), (3, 4),
            (0, 5), (5, 6), (6, 7), (7, 8),
            (9, 10), (10, 11), (11, 12),
            (13, 14), (14, 15), (15, 16),
            (0, 17), (17, 18), (18, 19), (19, 20),
            (5, 9), (9, 13), (13, 17),
        };

        [SerializeField] HandTracker m_Tracker;
        [Tooltip("Optional: the thumb and index fingertips grow while it sees a pinch.")]
        [SerializeField] HandSubsystemFeed m_Feed;
        [SerializeField] Material m_Material;
        [SerializeField] float m_JointSize = 0.012f;
        [SerializeField] float m_BoneWidth = 0.006f;
        [SerializeField] float m_PinchedTipScale = 2f;

        Transform[] m_Joints;
        Transform[] m_Bones;
        bool m_Shown = true;

        void Start()
        {
            // Set here rather than on the saved material, where URP resets the queue.
            var material = new Material(m_Material) { renderQueue = k_RenderQueue };
            var block = new MaterialPropertyBlock();
            m_Joints = new Transform[HandGeometry.JointCount];
            for (var i = 0; i < m_Joints.Length; i++)
            {
                m_Joints[i] = CreatePart(PrimitiveType.Sphere, $"Joint {i}", material, block, FingerColor(i));
                m_Joints[i].localScale = Vector3.one * m_JointSize;
            }
            m_Bones = new Transform[k_Bones.Length];
            for (var i = 0; i < m_Bones.Length; i++)
            {
                var (from, to) = k_Bones[i];
                // A finger's bones take its color; the ones across the knuckles are white.
                var color = to - from == 1 || from == 0 ? FingerColor(to) : Color.white;
                m_Bones[i] = CreatePart(PrimitiveType.Cylinder, $"Bone {from}-{to}", material, block, color);
            }
            SetShown(false);
        }

        Transform CreatePart(PrimitiveType type, string partName, Material material, MaterialPropertyBlock block, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = partName;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            block.SetColor(k_BaseColor, color);
            renderer.SetPropertyBlock(block);
            return part.transform;
        }

        void LateUpdate()
        {
            SetShown(VisionSettings.HandJoints.On && !DrawnElsewhere && m_Tracker.isActiveAndEnabled && m_Tracker.IsTracking);
            if (!m_Shown)
                return;
            var joints = m_Tracker.Joints;
            for (var i = 0; i < m_Joints.Length; i++)
                m_Joints[i].position = joints[i];
            var tipSize = m_JointSize * (m_Feed != null && m_Feed.IsPinching ? m_PinchedTipScale : 1f);
            m_Joints[HandGeometry.ThumbTip].localScale = m_Joints[HandGeometry.IndexTip].localScale = Vector3.one * tipSize;

            // A cylinder is two units long along its y axis.
            for (var i = 0; i < m_Bones.Length; i++)
            {
                var (from, to) = k_Bones[i];
                var along = joints[to] - joints[from];
                var bone = m_Bones[i];
                bone.position = (joints[from] + joints[to]) / 2f;
                bone.rotation = along.sqrMagnitude > 1e-10f ? Quaternion.FromToRotation(Vector3.up, along) : Quaternion.identity;
                bone.localScale = new Vector3(m_BoneWidth, along.magnitude / 2f, m_BoneWidth);
            }
        }

        void SetShown(bool shown)
        {
            if (shown == m_Shown)
                return;
            m_Shown = shown;
            foreach (var joint in m_Joints)
                joint.gameObject.SetActive(shown);
            foreach (var bone in m_Bones)
                bone.gameObject.SetActive(shown);
        }

        // White wrist, then thumb, index, middle, ring and little finger in red, orange, yellow,
        // green and blue.
        static Color FingerColor(int joint) => joint == 0
            ? Color.white
            : ((joint - 1) / 4) switch
            {
                0 => Color.red,
                1 => new Color(1f, 0.5f, 0f),
                2 => Color.yellow,
                3 => Color.green,
                _ => new Color(0.2f, 0.4f, 1f),
            };
    }
}
