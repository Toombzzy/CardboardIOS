using System;
using System.Collections.Generic;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CardboardXR.Demos
{
    // A window's soft shadow on whatever is under it, so it looks like it hangs in one place in the room: the floor, or a table or a bed where
    // there is one, from the surfaces AR has found and the scanned room. It falls away from the room's light, if there's a clear one (RoomLight), and otherwise
    // straight down. The higher the window, the softer and fainter.
    //   It isn't a real shadow, which would mean drawing every window again for the light: it's a strip of cells, each lying as high as what's under
    // it, darkened by a blurred rectangle. What's under it is only looked for as the window moves, and a few times a second.
    [DefaultExecutionOrder(80)]
    public class FloorShadow : MonoBehaviour
    {
        // The surfaces AR found, and the scanned room (RoomMeshView).
        const int k_Surfaces = 1 << 30 | 1 << 2;
        const int k_Cells = 12;
        const float k_LookSeconds = 0.3f;
        const float k_Farthest = 4f;
        // How dark it is right under a window that's almost down on it.
        public const float k_Darkest = 0.42f;
        // Half of a window's thickness, as shadows go, and how much the edges are blurred: at least, and for each meter up.
        const float k_Half = 0.05f;
        const float k_Blur = 0.05f;
        const float k_BlurPerMeter = 0.13f;
        // Above the surface, in meters.
        const float k_Lift = 0.004f;
        // Steeper than this isn't under a window but beside it: a wall, or a cupboard's side.
        const float k_Flattest = 0.6f;
        static readonly int k_AlphaId = Shader.PropertyToID("_Alpha");
        static Material s_Material;

        // A window in the world: its middle, its right along the floor, half its width, and how high its lower and upper edges are.
        public struct Window
        {
            public Vector3 Middle;
            public Vector3 Right;
            public float Half;
            public float Low;
            public float High;
        }

        readonly Vector3[] m_Corners = new Vector3[4];
        readonly List<CanvasGroup> m_Groups = new();
        GameObject m_Object;
        MeshRenderer m_Renderer;
        Mesh m_Mesh;
        MaterialPropertyBlock m_Block;
        Window m_Last;
        Vector3 m_LastSlope;
        float m_NextLook;
        float m_Alpha = -1f;
        bool m_IsEmpty = true;

        void OnEnable()
        {
            m_NextLook = 0f;
            GetComponentsInParent(true, m_Groups);
        }

        void OnDisable()
        {
            if (m_Renderer != null)
                m_Renderer.enabled = false;
        }

        void OnDestroy()
        {
            if (m_Object != null)
                Destroy(m_Object);
            if (m_Mesh != null)
                Destroy(m_Mesh);
        }

        void LateUpdate()
        {
            var core = CoreServices.Instance;
            if (core == null)
                return;
            var alpha = 1f;
            foreach (var group in m_Groups)
            {
                if (group != null)
                    alpha *= group.alpha;
            }
            if (alpha <= 0.01f || !VisionSettings.WindowShadows.On)
            {
                OnDisable();
                return;
            }
            if (m_Object == null)
                Make();
            ((RectTransform)transform).GetWorldCorners(m_Corners);
            var window = From(m_Corners);
            var slope = RoomLight.Slope;
            if (Time.unscaledTime >= m_NextLook || Moved(window, m_Last) || (slope - m_LastSlope).sqrMagnitude > 1e-4f)
            {
                m_NextLook = Time.unscaledTime + k_LookSeconds;
                m_Last = window;
                m_LastSlope = slope;
                // A floor that nobody has seen yet is only known to be there in VR, where it's drawn.
                float? floor = !core.Passthrough.IsOn || core.Fusion.HasFloor ? core.Fusion.VirtualFloorHeight : null;
                m_IsEmpty = !Build(window, slope, (from, way) => Under(from, way, floor), m_Mesh);
            }
            m_Renderer.enabled = !m_IsEmpty;
            if (Mathf.Approximately(alpha, m_Alpha))
                return;
            m_Alpha = alpha;
            m_Block.SetFloat(k_AlphaId, alpha);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        // How high what's under there is, or null.
        static float? Under(Vector3 from, Vector3 way, float? floor)
        {
            if (Physics.Raycast(from, way, out var hit, k_Farthest, k_Surfaces, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) > k_Flattest)
                return hit.point.y;
            return floor is { } height && height < from.y && from.y - height < k_Farthest ? height : null;
        }

        static bool Moved(in Window a, in Window b) =>
            (a.Middle - b.Middle).sqrMagnitude > 1e-5f || (a.Right - b.Right).sqrMagnitude > 1e-5f || Mathf.Abs(a.Half - b.Half) > 0.003f ||
            Mathf.Abs(a.Low - b.Low) > 0.003f || Mathf.Abs(a.High - b.High) > 0.003f;

        // From a rectangle's corners: bottom left, top left, top right, bottom right.
        public static Window From(Vector3[] corners)
        {
            var right = corners[3] - corners[0];
            right.y = 0f;
            var width = right.magnitude;
            return new Window
            {
                Middle = (corners[0] + corners[2]) / 2f,
                Right = width > 1e-4f ? right / width : Vector3.right,
                Half = width / 2f,
                Low = Mathf.Min(corners[0].y, corners[1].y),
                High = Mathf.Max(corners[0].y, corners[1].y),
            };
        }

        // The shadow of a window, with light that moves it aside by slope for each meter down, on what under finds from a place in the window along a way.
        // False if there's nothing under any of it. Public, for testing and previews.
        public static bool Build(in Window window, Vector3 slope, Func<Vector3, Vector3, float?> under, Mesh mesh)
        {
            var vertices = new List<Vector3>();
            var at = new List<Vector2>();
            var shapes = new List<Vector4>();
            var triangles = new List<int>();
            var ahead = Vector3.Cross(window.Right, Vector3.up);
            var way = (slope + Vector3.down).normalized;
            var tall = (window.High - window.Low) / 2f;
            var half = window.Half + Mathf.Abs(Vector3.Dot(slope, window.Right)) * tall;
            var deep = k_Half + Mathf.Abs(Vector3.Dot(slope, ahead)) * tall;
            // As wide as the blur can get.
            var reach = half + k_Blur + k_BlurPerMeter * k_Farthest / 2f;
            var cell = 2f * reach / k_Cells;
            for (var i = 0; i < k_Cells; i++)
            {
                var u = -reach + (i + 0.5f) * cell;
                // From the window itself, so that nothing over it is found.
                var from = window.Middle + window.Right * u;
                if (under(from, way) is not { } height)
                    continue;
                var above = Mathf.Max(0f, window.Low - height);
                var blur = Mathf.Min(k_Blur + k_BlurPerMeter * above, reach - half);
                var dark = k_Darkest / (1f + 0.6f * above);
                var middle = from + slope * (window.Middle.y - height);
                middle.y = height + k_Lift;
                var first = vertices.Count;
                foreach (var (x, z) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    var v = z * (deep + blur);
                    vertices.Add(middle + window.Right * (x * cell / 2f) + ahead * v);
                    at.Add(new Vector2(u + x * cell / 2f, v));
                    shapes.Add(new Vector4(half, deep, blur, dark));
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            mesh.Clear();
            if (triangles.Count == 0)
                return false;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, at);
            mesh.SetUVs(1, shapes);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return true;
        }

        public static Material Material
        {
            get
            {
                if (s_Material == null)
                    s_Material = new Material(Resources.Load<Shader>("FloorShadow")) { name = "Floor Shadow", hideFlags = HideFlags.HideAndDontSave };
                return s_Material;
            }
        }

        // Not under the window, which grows and shrinks as it comes and goes.
        void Make()
        {
            m_Mesh = new Mesh { name = "Floor Shadow" };
            m_Mesh.MarkDynamic();
            m_Object = new GameObject($"{name} Shadow", typeof(MeshFilter), typeof(MeshRenderer)) { layer = gameObject.layer };
            if (gameObject.scene.isLoaded)
                SceneManager.MoveGameObjectToScene(m_Object, gameObject.scene);
            m_Object.GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = m_Object.GetComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = Material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            // Over the surfaces and their own shadows, under every window.
            m_Renderer.sortingOrder = -100;
            m_Block = new MaterialPropertyBlock();
            m_Alpha = -1f;
        }
    }
}
