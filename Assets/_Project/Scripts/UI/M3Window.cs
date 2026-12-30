using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.UI
{
    // Makes a menu's surface look like a window floating in the room: a soft shadow below and behind it, a lit edge, and a
    // little thickness (CardboardXR/Window). M3.Canvas adds one to every canvas with a surface; any other surface that's a
    // menu of its own can have one added. It follows the surface's size, and fades with it (M3Fade).
    //   It's a mesh beside the canvas, not part of it: the canvas stays as it was, its text as sharp, and nothing
    // about it is laid out again. One draw call, only around the edge.
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class M3Window : MonoBehaviour
    {
        static readonly int k_HalfId = Shader.PropertyToID("_Half");
        static readonly int k_RadiusId = Shader.PropertyToID("_Radius");
        static readonly int k_AlphaId = Shader.PropertyToID("_Alpha");
        // Each layer's depth behind the surface, how far it reaches out from its edge and in from it, in dp. The
        // shadow first, so it's under the others.
        static readonly (float behind, float outward, float inward)[] k_Layers = { (28f, 62f, 28f), (7f, 2f, 10f), (0.5f, 4f, 2f) };

        // With corners rounded less than this it's an app's window, with a thinner edge and line than the main menu's (Window.shader too).
        const float k_Slim = 16f;
        const float k_SlimBehind = 2f;

        [SerializeField] float m_Radius = M3Theme.k_ShapePanel;

        readonly List<CanvasGroup> m_Groups = new();
        GameObject m_Object;
        MeshRenderer m_Renderer;
        Canvas m_Canvas;
        Mesh m_Mesh;
        MaterialPropertyBlock m_Block;
        Vector2 m_Size;
        float m_Alpha = -1f;

        public void SetRadius(float radius)
        {
            m_Radius = radius;
            m_Size = Vector2.zero;
        }

        void OnEnable()
        {
            var assets = M3Assets.Instance;
            if (assets == null || assets.Window == null)
                return;
            // Never saved with the scene; made again wherever this wakes.
            m_Object = new GameObject("Window", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            m_Object.transform.SetParent(transform, false);
            m_Mesh = new Mesh { name = "Window", hideFlags = HideFlags.HideAndDontSave };
            m_Object.GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = m_Object.GetComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = assets.Window;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Block = new MaterialPropertyBlock();
            m_Size = Vector2.zero;
            m_Alpha = -1f;
            GetComponentsInParent(true, m_Groups);
            m_Canvas = GetComponentInParent<Canvas>(true);
            Refresh();
        }

        void OnDisable()
        {
            if (m_Object == null)
                return;
            if (Application.isPlaying)
            {
                Destroy(m_Object);
                Destroy(m_Mesh);
            }
            else
            {
                DestroyImmediate(m_Object);
                DestroyImmediate(m_Mesh);
            }
            m_Object = null;
        }

        void LateUpdate() => Refresh();

        // Matches the surface as it is now. Public, for pictures taken outside play mode.
        public void Refresh()
        {
            if (m_Object == null)
                return;
            var size = ((RectTransform)transform).rect.size;
            var alpha = 1f;
            foreach (var group in m_Groups)
            {
                if (group != null)
                    alpha *= group.alpha;
            }
            if (m_Canvas != null && m_Renderer.sortingOrder != m_Canvas.sortingOrder)
                m_Renderer.sortingOrder = m_Canvas.sortingOrder;
            if (size == m_Size && Mathf.Approximately(alpha, m_Alpha))
                return;
            if (size != m_Size)
            {
                m_Size = size;
                Build(size, Radius(size), m_Mesh);
                m_Object.transform.localPosition = ((RectTransform)transform).rect.center;
            }
            m_Alpha = alpha;
            m_Renderer.enabled = alpha > 0f && size.x > 0f && size.y > 0f;
            m_Block.SetVector(k_HalfId, size / 2f);
            m_Block.SetFloat(k_RadiusId, Radius(size));
            m_Block.SetFloat(k_AlphaId, alpha);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        // At most a pill's, as M3Shapes.Apply.
        float Radius(Vector2 size) => Mathf.Clamp(m_Radius, 0.01f, Mathf.Min(size.x, size.y) / 2f);

        // A ring for each layer, in dp around the middle, the farthest first. Public, for testing.
        public static void Build(Vector2 size, float radius, Mesh mesh)
        {
            var vertices = new List<Vector3>();
            var layers = new List<Vector2>();
            var triangles = new List<int>();
            for (var layer = 0; layer < k_Layers.Length; layer++)
            {
                var (behind, outward, inward) = k_Layers[layer];
                if (layer == 1 && radius < k_Slim)
                    behind = k_SlimBehind;
                var outer = size / 2f + Vector2.one * outward;
                // A round corner's curve comes in by up to 0.3 of its radius, so the hole stays that much further in.
                var inner = Vector2.Max(Vector2.zero, size / 2f - Vector2.one * (inward + radius * 0.3f));
                var first = vertices.Count;
                foreach (var half in new[] { outer, inner })
                {
                    vertices.Add(new Vector3(-half.x, -half.y, behind));
                    vertices.Add(new Vector3(half.x, -half.y, behind));
                    vertices.Add(new Vector3(half.x, half.y, behind));
                    vertices.Add(new Vector3(-half.x, half.y, behind));
                }
                for (var i = 0; i < 8; i++)
                    layers.Add(new Vector2(layer, 0f));
                for (var i = 0; i < 4; i++)
                {
                    var next = (i + 1) % 4;
                    triangles.AddRange(new[] { first + i, first + 4 + i, first + next, first + next, first + 4 + i, first + 4 + next });
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, layers);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
