using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace CardboardXR.Stereo
{
    // Has ARKit build the room's shape with LiDAR while the user scans it, and only then: it's the costliest thing ARKit
    // does, so its manager is made when a scan starts and destroyed when it ends. Without LiDAR nothing comes, and
    // the room is saved without a shape. Meanwhile the shape shows faintly, in waves that run out over it from where the
    // scan began (CardboardXR/RoomRipple). Put it on the XR Origin. Logs [Room].
    public class RoomMeshScanner : MonoBehaviour
    {
        const float k_Alpha = 0.4f;
        // Reading what's been scanned is spread over frames, with this much of each, in seconds.
        const float k_FrameSeconds = 0.004f;

        // How fast the waves run, in meters a second, and how long the shape takes to fade once the scan is over.
        const float k_WaveSpeed = 1.6f;
        const float k_FadeSeconds = 1.5f;

        // Under every window (WorldUi) and shadow, however near the wall behind them is.
        public const int k_SortingOrder = -200;

        static readonly int k_OriginId = Shader.PropertyToID("_Origin");
        static readonly int k_ReachId = Shader.PropertyToID("_Reach");
        static readonly int k_ShownId = Shader.PropertyToID("_Shown");
        static readonly int k_AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int k_SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int k_DstBlendId = Shader.PropertyToID("_DstBlend");

        ARMeshManager m_Manager;
        GameObject m_Piece;
        Material m_Ripple;
        // Counts scans, so that whoever began one can't end another's.
        int m_Scan;
        float m_Reach;
        float m_Shown;
        bool m_Fading;

        public bool IsRunning => m_Manager != null && m_Manager.enabled;

        // The waves come from origin, in the world. Gives a number to end it with (FadeOut).
        public int Begin(Vector3 origin)
        {
            End();
            m_Scan++;
            m_Reach = 0f;
            m_Shown = 1f;
            m_Ripple = new Material(Resources.Load<Shader>("RoomRipple")) { name = "Room Ripple" };
            m_Ripple.SetVector(k_OriginId, origin);
            ShowWaves();
            m_Piece = new GameObject("Room Piece", typeof(MeshFilter), typeof(MeshRenderer));
            m_Piece.SetActive(false);
            m_Piece.transform.SetParent(transform, false);
            var pieceRenderer = m_Piece.GetComponent<MeshRenderer>();
            pieceRenderer.sharedMaterial = m_Ripple;
            pieceRenderer.shadowCastingMode = ShadowCastingMode.Off;
            pieceRenderer.receiveShadows = false;
            pieceRenderer.sortingOrder = k_SortingOrder;

            // Set up before it wakes.
            var host = new GameObject("Room Mesher");
            host.SetActive(false);
            host.transform.SetParent(transform, false);
            m_Manager = host.AddComponent<ARMeshManager>();
            m_Manager.meshPrefab = m_Piece.GetComponent<MeshFilter>();
            m_Manager.normals = false;
            m_Manager.concurrentQueueSize = 2;
            host.SetActive(true);
            Debug.Log(m_Manager.enabled ? "[Room] Scanning the room's shape" : "[Room] No LiDAR meshing here; the room's shape won't be saved");
            return m_Scan;
        }

        void ShowWaves()
        {
            m_Ripple.SetFloat(k_ReachId, m_Reach);
            m_Ripple.SetFloat(k_ShownId, Mathf.SmoothStep(0f, 1f, m_Shown));
        }

        void Update()
        {
            if (m_Ripple == null)
                return;
            m_Reach += k_WaveSpeed * Time.unscaledDeltaTime;
            if (m_Fading)
                m_Shown -= Time.unscaledDeltaTime / k_FadeSeconds;
            if (m_Shown <= 0f)
                End();
            else
                ShowWaves();
        }

        // Ends a scan that Begin gave this number, if it's still the one: no more is built, and what there is fades away.
        public void FadeOut(int scan)
        {
            if (scan != m_Scan || m_Manager == null)
                return;
            m_Manager.enabled = false;
            m_Fading = true;
        }

        // The room's material, but see-through, for over the camera's picture.
        public static Material SeeThrough(Material room)
        {
            var material = new Material(room) { renderQueue = (int)RenderQueue.Transparent - 10 };
            material.SetFloat(k_AlphaId, k_Alpha);
            material.SetFloat(k_SrcBlendId, (float)BlendMode.SrcAlpha);
            material.SetFloat(k_DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            return material;
        }

        // What's been scanned, in the room's axes; empty without LiDAR. Building it stops here.
        public async Awaitable<RoomMesh> Take()
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            if (m_Manager == null)
                return new RoomMesh(points.ToArray(), triangles.ToArray());
            m_Manager.enabled = false;
            var piecePoints = new List<Vector3>();
            var pieceTriangles = new List<int>();
            var frameStart = Time.realtimeSinceStartup;
            foreach (var piece in new List<MeshFilter>(m_Manager.meshes))
            {
                if (piece == null || piece.sharedMesh == null || piece.sharedMesh.vertexCount == 0 || piece.sharedMesh.subMeshCount == 0)
                    continue;
                piece.sharedMesh.GetVertices(piecePoints);
                piece.sharedMesh.GetTriangles(pieceTriangles, 0);
                var toRoom = transform.worldToLocalMatrix * piece.transform.localToWorldMatrix;
                var first = points.Count;
                foreach (var p in piecePoints)
                    points.Add(toRoom.MultiplyPoint3x4(p));
                foreach (var i in pieceTriangles)
                    triangles.Add(first + i);
                if (Time.realtimeSinceStartup - frameStart < k_FrameSeconds)
                    continue;
                await Awaitable.NextFrameAsync();
                frameStart = Time.realtimeSinceStartup;
            }
            Debug.Log($"[Room] Scanned {triangles.Count / 3} triangles");
            return new RoomMesh(points.ToArray(), triangles.ToArray());
        }

        // Goes on after a save that didn't work.
        public void Resume()
        {
            if (m_Manager != null)
                m_Manager.enabled = true;
        }

        public void End()
        {
            if (m_Manager != null)
            {
                m_Manager.enabled = false;
                m_Manager.DestroyAllMeshes();
                Destroy(m_Manager.gameObject);
                Debug.Log("[Room] Stopped scanning the room's shape");
            }
            if (m_Piece != null)
                Destroy(m_Piece);
            if (m_Ripple != null)
                Destroy(m_Ripple);
            m_Manager = null;
            m_Piece = null;
            m_Ripple = null;
            m_Fading = false;
        }

        void OnDestroy() => End();
    }
}
