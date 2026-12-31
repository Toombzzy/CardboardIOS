using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // Draws the camera's picture of the user's hand over the windows behind it (CardboardXR/HandCover). Only the part of the picture that the tracked hand is in is drawn again,
    // and nothing at all while no hand is over a window (HandOverWindows says when). The tracked hand is a little late, so it only says roughly where to look; the depth
    // that was measured with the very picture that's shown says what's hand.
    public sealed class HandCover
    {
        // As the windows have (WorldUi), so menus, which come after, stay in front.
        const int k_SortingOrder = -1;
        // Around the joints, as a share of the hand's size and of the picture, for the flesh around them and how far the hand has moved since.
        const float k_Around = 0.3f;
        const float k_AroundLeast = 0.03f;
        // How far the arm goes on behind the wrist, over the length of the palm.
        const float k_Arm = 2f;
        // How far behind its farthest joint the hand still is, in meters.
        const float k_Behind = 0.07f;
        // Nearer to the camera than this, in meters, a joint's place in the picture means nothing.
        const float k_Nearest = 0.08f;
        static readonly int k_BoxId = Shader.PropertyToID("_HandBox");
        static readonly int k_FarthestId = Shader.PropertyToID("_HandFarthest");
        static readonly int k_ShownId = Shader.PropertyToID("_HandShown");

        readonly GameObject m_Object;
        readonly MeshRenderer m_Renderer;
        readonly MeshFilter m_Filter;

        public Material Material { get; }

        // screen: what the picture is drawn by. material: of the shader CardboardXR/HandCover.
        public HandCover(Transform screen, Material material)
        {
            Material = new Material(material) { hideFlags = HideFlags.HideAndDontSave };
            m_Object = new GameObject("Hand Cover") { layer = screen.gameObject.layer };
            m_Object.transform.SetParent(screen, false);
            m_Filter = m_Object.AddComponent<MeshFilter>();
            m_Renderer = m_Object.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = Material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.sortingOrder = k_SortingOrder;
            m_Renderer.enabled = false;
        }

        public void Show(Mesh grid, Vector4 box, float farthest, float shown)
        {
            if (m_Filter.sharedMesh != grid)
                m_Filter.sharedMesh = grid;
            Set(box, farthest, shown);
            m_Renderer.enabled = true;
        }

        // Public, for testing.
        public static void Set(Vector4 box, float farthest, float shown)
        {
            Shader.SetGlobalVector(k_BoxId, box);
            Shader.SetGlobalFloat(k_FarthestId, farthest);
            Shader.SetGlobalFloat(k_ShownId, shown);
        }

        public void Hide() => m_Renderer.enabled = false;

        // The part of the picture that a hand is in, along the lines of a grid this fine, and how far it goes away from the camera. False if it isn't in the picture. The joints are in the
        // world, as HandGeometry has them: the wrist first, and the middle knuckle tenth. Public, for testing.
        public static bool TryFind(IReadOnlyList<Vector3> joints, Matrix4x4 worldToCamera, Vector4 frustum, Vector2Int grid, out Vector4 box, out float farthest)
        {
            box = default;
            farthest = 0f;
            if (joints == null || joints.Count < 10)
                return false;
            var low = Vector2.positiveInfinity;
            var high = Vector2.negativeInfinity;
            for (var i = 0; i < joints.Count; i++)
            {
                var at = worldToCamera.MultiplyPoint3x4(joints[i]);
                if (!(at.z > k_Nearest))
                    return false;
                farthest = Mathf.Max(farthest, at.z);
                Add(at);
            }
            var size = high - low;
            var around = Vector2.Max(size * k_Around, Vector2.one * k_AroundLeast);
            low -= around;
            high += around;
            // The arm, as far as it's in front of the camera.
            var wrist = worldToCamera.MultiplyPoint3x4(joints[0]);
            var arm = wrist + (wrist - worldToCamera.MultiplyPoint3x4(joints[9])) * k_Arm;
            if (arm.z > k_Nearest)
            {
                farthest = Mathf.Max(farthest, arm.z);
                Add(arm);
            }
            farthest += k_Behind;
            box = new Vector4(Mathf.Floor(Mathf.Clamp01(low.x) * grid.x) / grid.x, Mathf.Floor(Mathf.Clamp01(low.y) * grid.y) / grid.y,
                Mathf.Ceil(Mathf.Clamp01(high.x) * grid.x) / grid.x, Mathf.Ceil(Mathf.Clamp01(high.y) * grid.y) / grid.y);
            return box.z > box.x && box.w > box.y;

            void Add(Vector3 at)
            {
                var uv = new Vector2((at.x / at.z - frustum.x) / frustum.z, (at.y / at.z - frustum.y) / frustum.w) + 0.5f * Vector2.one;
                low = Vector2.Min(low, uv);
                high = Vector2.Max(high, uv);
            }
        }

        public void Dispose()
        {
            if (Application.isPlaying)
            {
                Object.Destroy(m_Object);
                Object.Destroy(Material);
                return;
            }
            Object.DestroyImmediate(m_Object);
            Object.DestroyImmediate(Material);
        }
    }
}
