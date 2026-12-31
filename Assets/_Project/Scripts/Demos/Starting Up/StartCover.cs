using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Demos
{
    // Black in front of both eyes while the app starts: until then the view has no position, the camera's picture comes up flat and then in depth,
    // and the eyes, the floor and the saved room move to their places, all of which looked broken. It goes as soon as that's over (StartWait), and shows a
    // winking face if it takes over two seconds. CoreServices makes it. Logs [Start].
    [DefaultExecutionOrder(200)]
    public class StartCover : MonoBehaviour
    {
        // In meters: where the face seems to be, and its radius. The quad around it hides the widest view there is.
        const float k_Distance = 2f;
        const float k_FaceRadius = 0.22f;
        const float k_Reach = 80f;
        static readonly int k_AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int k_FaceId = Shader.PropertyToID("_Face");
        static readonly int k_ReachId = Shader.PropertyToID("_Reach");

        readonly StartWait m_Wait = new();
        CoreServices m_Core;
        GameObject m_Quad;
        Material m_Material;
        Mesh m_Mesh;
        int m_RecenteredFrame;
        bool m_WasFlat;
        bool m_Moved;
        float m_Began;
        RoomFinder m_Finder;
        // How long only the floor has been missing: it isn't waited for as long as the rest, since nobody may be looking at it.
        float m_FloorFor;
        const float k_FloorSeconds = 2.5f;
        // What came when, for the log.
        string m_Came = "";
        // When the last thing got its place: being in place once isn't staying so.
        float m_PlacedAt;
        bool m_WasArranged;
        int m_CameCount;

        // Whether the view can't be seen yet.
        public bool IsOn => !m_Wait.IsOver;

        public void Initialize(CoreServices core)
        {
            m_Core = core;
            m_Began = Time.realtimeSinceStartup;
            core.Fusion.Shifted += OnShifted;
            if (core.Room != null)
                core.Room.HurryWhileCovered(true, StartWait.k_MostSeconds);
            // Before anything is placed, so that all of it goes straight there.
            core.Fusion.IsCovered = true;
            m_WasFlat = core.Rig.MonoEyes;
            var shader = Resources.Load<Shader>("StartCover");
            if (shader == null)
                return;
            (m_Quad, m_Material, m_Mesh) = Make(shader, core.Head);
            Show();
        }

        // Public, for a preview of it.
        public static (GameObject, Material, Mesh) Make(Shader shader, Transform head)
        {
            const float half = k_FaceRadius * k_Reach;
            var mesh = new Mesh { name = "Start Cover" };
            mesh.SetVertices(new[] { new Vector3(-half, -half), new Vector3(-half, half), new Vector3(half, half), new Vector3(half, -half) });
            mesh.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            var material = new Material(shader) { name = "Start Cover" };
            material.SetFloat(k_ReachId, k_Reach);
            var quad = new GameObject("Start Cover", typeof(MeshFilter), typeof(MeshRenderer));
            quad.transform.SetParent(head, false);
            quad.transform.localPosition = Vector3.forward * k_Distance;
            quad.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return (quad, material, mesh);
        }

        void OnShifted(Pose by) => m_Moved = true;

        void LateUpdate()
        {
            var fusion = m_Core.Fusion;
            var flat = m_Core.Rig.MonoEyes;
            var moved = m_Moved || fusion.RecenteredFrame != m_RecenteredFrame || flat != m_WasFlat;
            m_RecenteredFrame = fusion.RecenteredFrame;
            m_WasFlat = flat;
            m_Moved = false;
            var sixDof = fusion.CurrentMode == HeadPoseFusion.Mode.SixDof;
            var camera = m_Core.Passthrough.IsOn;
            var tracks = !sixDof || fusion.IsArTracking;
            var isLive = !camera || m_Core.Passthrough.IsLive;
            var isDeep = !(camera && sixDof && flat && VisionSettings.RealDepth.On);
            var isArranged = IsArranged(sixDof, camera);
            Note(tracks, "tracking", 1);
            Note(isLive, "picture", 2);
            Note(tracks && isLive && isDeep, "depth", 4);
            Note(fusion.HasFloor, "floor", 8);
            if (isArranged && !m_WasArranged)
                m_PlacedAt = Time.realtimeSinceStartup - m_Began;
            m_WasArranged = isArranged;
            m_Wait.Update(tracks, isLive, isDeep, isArranged, moved, Time.unscaledDeltaTime);
            if (fusion.IsCovered != IsOn)
            {
                fusion.IsCovered = IsOn;
                if (!IsOn && m_Core.Room != null)
                    m_Core.Room.HurryWhileCovered(false, 0f);
            }
            Show();
            if (!m_Wait.IsGone)
                return;
            Debug.Log($"[Start] The view was ready after {Time.realtimeSinceStartup - m_Began:F1} s, {Time.realtimeSinceStartup:F1} s since launch{(m_Wait.RanOut ? ", waiting no longer" : "")}: {m_Came}, everything in place {(m_WasArranged ? $"at {m_PlacedAt:F1} s" : "not yet")}");
            Destroy(this);
        }

        // The eyes, the floor, the camera's own size and the saved room are all in place.
        bool IsArranged(bool sixDof, bool camera)
        {
            if (!sixDof)
                return true;
            var fusion = m_Core.Fusion;
            m_FloorFor = fusion.IsArTracking && !fusion.IsArranged ? m_FloorFor + Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
            if (!fusion.IsArrangedButFloor || !fusion.IsArranged && m_FloorFor < k_FloorSeconds || camera && !m_Core.Passthrough.HasSettledFormat)
                return false;
            var room = m_Core.Room;
            if (room == null || !room.IsSupported || !room.HasRoom)
                return true;
            if (m_Finder == null)
                room.TryGetComponent(out m_Finder);
            return room.State != RoomState.Looking && (!room.HasShapes || room.IsKnown && (m_Finder == null || !m_Finder.IsLiningUp));
        }

        void Note(bool came, string what, int bit)
        {
            if (!came || (m_CameCount & bit) != 0)
                return;
            m_CameCount |= bit;
            m_Came += $"{(m_Came.Length > 0 ? ", " : "")}{what} at {Time.realtimeSinceStartup - m_Began:F1} s";
        }

        void Show()
        {
            if (m_Material == null)
                return;
            m_Material.SetFloat(k_AlphaId, m_Wait.Black);
            m_Material.SetFloat(k_FaceId, m_Wait.Face);
        }

        void OnDestroy()
        {
            if (m_Core != null && m_Core.Fusion != null)
            {
                m_Core.Fusion.Shifted -= OnShifted;
                m_Core.Fusion.IsCovered = false;
            }
            if (IsOn && m_Core != null && m_Core.Room != null)
                m_Core.Room.HurryWhileCovered(false, 0f);
            if (m_Quad != null)
                Destroy(m_Quad);
            if (m_Material != null)
                Destroy(m_Material);
            if (m_Mesh != null)
                Destroy(m_Mesh);
        }
    }

    // When the view can be seen as the app starts, and what covers it till then. Pure, for testing.
    public sealed class StartWait
    {
        // The face comes after this long, in seconds.
        public const float k_FaceSeconds = 2f;
        // It's over after this long whatever happens, so nothing that never comes, such as a camera that isn't allowed, leaves it black.
        public const float k_MostSeconds = 16f;
        // How long the view has to be right without moving.
        public const float k_SettledSeconds = 0.35f;
        // How much longer for the room's real depth, which a phone may not have.
        const float k_DepthSeconds = 2.5f;
        // How much longer for the rest: the floor, which may not be in view, and the saved room, which this may not be.
        public const float k_ArrangeSeconds = 4f;
        const float k_FadeSeconds = 0.25f;
        // The most one frame counts, so loading doesn't.
        const float k_MaxStep = 0.1f;

        float m_Waited;
        float m_SettledFor;
        float m_FlatFor;
        float m_ArrangedFor;
        float m_FadedFor;

        public bool IsOver { get; private set; }
        public bool RanOut { get; private set; }
        public bool IsGone => IsOver && m_FadedFor >= k_FadeSeconds;
        // How black it is, and how much of the face shows on it.
        public float Black => 1f - Mathf.Clamp01(m_FadedFor / k_FadeSeconds);
        public float Face { get; private set; }

        // Each frame: AR knows where the head is, the camera's picture is live, it's in real depth, everything else has its place, and something put the view elsewhere.
        public void Update(bool tracks, bool isLive, bool isDeep, bool isArranged, bool moved, float deltaTime)
        {
            m_Waited += deltaTime;
            var step = Mathf.Min(deltaTime, k_MaxStep);
            if (IsOver)
            {
                m_FadedFor += step;
                Face = Mathf.Min(Face, Black);
                return;
            }
            var ready = tracks && isLive;
            m_FlatFor = ready && !isDeep ? m_FlatFor + step : 0f;
            m_ArrangedFor += ready && !isArranged ? step : 0f;
            m_SettledFor = ready && !moved && (isArranged || m_ArrangedFor >= k_ArrangeSeconds) && (isDeep || m_FlatFor >= k_DepthSeconds) ? m_SettledFor + step : 0f;
            if (m_Waited > k_FaceSeconds)
                Face = Mathf.MoveTowards(Face, 1f, step / k_FadeSeconds);
            RanOut = m_Waited >= k_MostSeconds;
            IsOver = RanOut || m_SettledFor >= k_SettledSeconds;
        }
    }
}
