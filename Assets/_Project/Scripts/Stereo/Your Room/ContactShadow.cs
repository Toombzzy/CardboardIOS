using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // The soft dark patch on whatever is under a thing. It says how high over the table the thing is, which two flat pictures barely do, and makes it stand there
    // rather than float. One look down for a frame in which the thing moved, and one small quad. RoomObject has one.
    public sealed class ContactShadow
    {
        // Higher than this over a surface, in meters, it has none.
        public const float k_Highest = 0.6f;
        const float k_Darkest = 0.55f;
        // Around the thing's own outline.
        const float k_Margin = 1.35f;
        // AR finds and moves surfaces, so it looks again now and then even if the thing is still, in seconds.
        const float k_AgainSeconds = 0.25f;
        const int k_SortingOrder = -150;
        static readonly int k_StrengthId = Shader.PropertyToID("_Strength");
        static Material s_Material;
        static Mesh s_Quad;

        readonly MaterialPropertyBlock m_Block = new();
        GameObject m_Object;
        MeshRenderer m_Renderer;
        Vector3 m_LastAt = Vector3.positiveInfinity;
        Quaternion m_LastTurn;
        float m_Next;

        public bool IsShown => m_Renderer != null && m_Renderer.enabled;
        public Transform Patch => m_Object != null ? m_Object.transform : null;

        // How dark it is this high over the surface, and how much wider than the thing. Public, for testing.
        public static (float dark, float wide) At(float height)
        {
            var share = Mathf.Clamp01(height / k_Highest);
            return (k_Darkest * (1f - share) * (1f - share), k_Margin + 0.8f * share);
        }

        public void Update(Transform thing, Collider collider, float time)
        {
            if ((thing.position - m_LastAt).sqrMagnitude < 1e-7f && Quaternion.Dot(thing.rotation, m_LastTurn) is > 0.99999f or < -0.99999f && time < m_Next)
                return;
            m_LastAt = thing.position;
            m_LastTurn = thing.rotation;
            m_Next = time + k_AgainSeconds;
            var bounds = collider.bounds;
            if (!RoomSurfaces.TryHit(bounds.center, Vector3.down, bounds.extents.y + k_Highest, out var under, thing, things: true) || under.normal.y < 0.5f)
            {
                if (m_Renderer != null)
                    m_Renderer.enabled = false;
                return;
            }
            if (m_Object == null)
                Make();
            m_Renderer.enabled = true;
            var (dark, wide) = At(Mathf.Max(0f, under.distance - bounds.extents.y));
            var at = m_Object.transform;
            // A scanned table is a little bumpy: only a real slope turns it.
            var up = under.normal.y > 0.95f ? Vector3.up : under.normal;
            at.SetPositionAndRotation(under.point + up * 0.002f, Quaternion.FromToRotation(Vector3.up, up));
            at.localScale = new Vector3(2f * bounds.extents.x * wide, 1f, 2f * bounds.extents.z * wide);
            m_Block.SetFloat(k_StrengthId, dark);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        public void Hide()
        {
            if (m_Renderer != null)
                m_Renderer.enabled = false;
            m_Next = 0f;
        }

        void Make()
        {
            if (s_Material == null)
                s_Material = new Material(Resources.Load<Shader>("ContactShadow")) { name = "Contact Shadow", hideFlags = HideFlags.HideAndDontSave };
            if (s_Quad == null)
            {
                s_Quad = new Mesh { name = "Contact Shadow", hideFlags = HideFlags.HideAndDontSave };
                s_Quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
                s_Quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                s_Quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                s_Quad.RecalculateBounds();
            }
            m_Object = new GameObject("Contact Shadow") { layer = RoomSurfaces.k_RoomLayer };
            m_Object.AddComponent<MeshFilter>().sharedMesh = s_Quad;
            m_Renderer = m_Object.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = s_Material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            // Under every window.
            m_Renderer.sortingOrder = k_SortingOrder;
        }

        public void Dispose()
        {
            if (m_Object == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(m_Object);
            else
                Object.DestroyImmediate(m_Object);
            m_Object = null;
            m_Renderer = null;
        }
    }
}
