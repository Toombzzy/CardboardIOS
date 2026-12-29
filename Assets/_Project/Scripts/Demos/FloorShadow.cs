using System;
using System.Collections.Generic;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CardboardXR.Demos
{
    // The soft shadow of a window or a menu, straight down on whatever is under it, so it looks like it hangs in one place in the room.
    //   Over the camera's picture, where the phone measures depth, it's drawn on the picture itself (CardboardXR/Passthrough): each place in it is
    // known, so the shadow lies on the desk, the bed or the floor, whichever comes first, without any of them having been scanned. Elsewhere it's a
    // strip of cells, each lying as high as what's under it: the surfaces AR has found, the scanned room, or else the floor.
    [DefaultExecutionOrder(80)]
    public class FloorShadow : MonoBehaviour
    {
        // The surfaces AR found, and the scanned room (RoomMeshView).
        const int k_Surfaces = 1 << 30 | 1 << 2;
        const int k_Cells = 12;
        const float k_LookSeconds = 0.3f;
        const float k_Farthest = 4f;
        // How dark it is right under a window that's almost down on it, and how much fainter for each meter up. These and the next three are the
        // same as in Passthrough.shader.
        public const float k_Darkest = 0.55f;
        const float k_Fainter = 0.3f;
        // Half of a window's thickness, as shadows go, and how much the edges are blurred: at least, and for each meter up.
        const float k_Half = 0.14f;
        const float k_Blur = 0.05f;
        const float k_BlurPerMeter = 0.07f;
        // Above the surface, in meters.
        const float k_Lift = 0.004f;
        // Steeper than this isn't under a window but beside it: a wall, or a cupboard's side.
        const float k_Flattest = 0.6f;
        // As many as the camera's picture shows.
        public const int k_Most = 8;
        static readonly int k_AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int k_PlacesId = Shader.PropertyToID("_ShadowPlaces");
        static readonly int k_ShapesId = Shader.PropertyToID("_ShadowShapes");
        static readonly int k_CountId = Shader.PropertyToID("_ShadowCount");
        static readonly List<(FloorShadow owner, Vector4 place, Vector4 shape)> s_OnPicture = new();
        static readonly Vector4[] s_Places = new Vector4[k_Most];
        static readonly Vector4[] s_Shapes = new Vector4[k_Most];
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

        // What's over this and part of it, if anything: the menu over the toolbar, which is wider.
        public Func<RectTransform> Over { get; set; }

        readonly Vector3[] m_Corners = new Vector3[4];
        readonly List<CanvasGroup> m_Groups = new();
        GameObject m_Object;
        MeshRenderer m_Renderer;
        Mesh m_Mesh;
        MaterialPropertyBlock m_Block;
        Window m_Last;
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
            OnPicture(this, null, 0f);
            HideStrip();
        }

        void HideStrip()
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
            ((RectTransform)transform).GetWorldCorners(m_Corners);
            var window = From(m_Corners);
            if (Over?.Invoke() is { } over)
            {
                var low = window.Low;
                over.GetWorldCorners(m_Corners);
                window = From(m_Corners);
                window.Low = Mathf.Min(low, window.Low);
            }
            if (core.Passthrough.ShowsDepth)
            {
                HideStrip();
                OnPicture(this, window, alpha);
                return;
            }
            OnPicture(this, null, 0f);
            if (m_Object == null)
                Make();
            if (Time.unscaledTime >= m_NextLook || Moved(window, m_Last))
            {
                m_NextLook = Time.unscaledTime + k_LookSeconds;
                m_Last = window;
                // Before AR has found the real floor it's taken to be as far down as usual.
                m_IsEmpty = !Build(window, from => Under(from, core.Fusion.VirtualFloorHeight), m_Mesh);
            }
            m_Renderer.enabled = !m_IsEmpty;
            if (Mathf.Approximately(alpha, m_Alpha))
                return;
            m_Alpha = alpha;
            m_Block.SetFloat(k_AlphaId, alpha);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        // Has the camera's picture show the shadow of a window, or not any more.
        static void OnPicture(FloorShadow owner, Window? window, float alpha)
        {
            var at = s_OnPicture.FindIndex(each => each.owner == owner);
            if (window is { } w)
            {
                ForPicture(w, alpha, out var place, out var shape);
                if (at < 0)
                    s_OnPicture.Add((owner, place, shape));
                else if (s_OnPicture[at].place == place && s_OnPicture[at].shape == shape)
                    return;
                else
                    s_OnPicture[at] = (owner, place, shape);
            }
            else if (at < 0)
                return;
            else
                s_OnPicture.RemoveAt(at);
            var count = Mathf.Min(k_Most, s_OnPicture.Count);
            for (var i = 0; i < count; i++)
                (_, s_Places[i], s_Shapes[i]) = s_OnPicture[i];
            SetOnPicture(s_Places, s_Shapes, count);
        }

        // As Passthrough.shader takes them. Public, for previews.
        public static void SetOnPicture(Vector4[] places, Vector4[] shapes, int count)
        {
            Shader.SetGlobalVectorArray(k_PlacesId, places);
            Shader.SetGlobalVectorArray(k_ShapesId, shapes);
            Shader.SetGlobalFloat(k_CountId, count);
        }

        public static void ForPicture(in Window window, float alpha, out Vector4 place, out Vector4 shape)
        {
            place = new Vector4(window.Middle.x, window.Middle.z, window.Right.x, window.Right.z);
            shape = new Vector4(window.Half, k_Half, window.Low, alpha);
        }

        // How high what's straight under there is, or null.
        static float? Under(Vector3 from, float floor)
        {
            if (Physics.Raycast(from, Vector3.down, out var hit, k_Farthest, k_Surfaces, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) > k_Flattest)
                return hit.point.y;
            return floor < from.y && from.y - floor < k_Farthest ? floor : null;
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

        // The shadow of a window on what under finds straight below a place in it. False if there's nothing under any of it. Public, for testing
        // and previews.
        public static bool Build(in Window window, Func<Vector3, float?> under, Mesh mesh)
        {
            var vertices = new List<Vector3>();
            var at = new List<Vector2>();
            var shapes = new List<Vector4>();
            var triangles = new List<int>();
            var ahead = Vector3.Cross(window.Right, Vector3.up);
            // As wide as the blur can get.
            var reach = window.Half + k_Blur + k_BlurPerMeter * k_Farthest;
            var cell = 2f * reach / k_Cells;
            for (var i = 0; i < k_Cells; i++)
            {
                var u = -reach + (i + 0.5f) * cell;
                // From the window itself, so that nothing over it is found.
                var from = window.Middle + window.Right * u;
                if (under(from) is not { } height)
                    continue;
                var above = Mathf.Max(0f, window.Low - height);
                var blur = k_Blur + k_BlurPerMeter * above;
                var dark = k_Darkest / (1f + k_Fainter * above);
                var middle = from;
                middle.y = height + k_Lift;
                var first = vertices.Count;
                foreach (var (x, z) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    var v = z * (k_Half + blur);
                    vertices.Add(middle + window.Right * (x * cell / 2f) + ahead * v);
                    at.Add(new Vector2(u + x * cell / 2f, v));
                    shapes.Add(new Vector4(window.Half, k_Half, blur, dark));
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
