using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace CardboardXR.Stereo
{
    // Has ARKit build the room's shape with LiDAR while the user scans it, and only then: it's the costliest thing ARKit
    // does, so its manager is made when a scan starts and destroyed when it ends. Without LiDAR nothing comes, and
    // the room is saved without a shape. Put it on the XR Origin. Logs [Room].
    public class RoomMeshScanner : MonoBehaviour
    {
        const float k_Alpha = 0.4f;
        // Reading what's been scanned is spread over frames, with this much of each, in seconds.
        const float k_FrameSeconds = 0.004f;

        static readonly int k_AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int k_SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int k_DstBlendId = Shader.PropertyToID("_DstBlend");

        [SerializeField] Material m_Material;

        ARMeshManager m_Manager;
        GameObject m_Piece;
        Material m_SeeThrough;

        public bool IsRunning => m_Manager != null && m_Manager.enabled;

        public void Begin()
        {
            End();
            m_SeeThrough = SeeThrough(m_Material);
            m_Piece = new GameObject("Room Piece", typeof(MeshFilter), typeof(MeshRenderer));
            m_Piece.SetActive(false);
            m_Piece.transform.SetParent(transform, false);
            var pieceRenderer = m_Piece.GetComponent<MeshRenderer>();
            pieceRenderer.sharedMaterial = m_SeeThrough;
            pieceRenderer.shadowCastingMode = ShadowCastingMode.Off;
            pieceRenderer.receiveShadows = false;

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
            if (m_SeeThrough != null)
                Destroy(m_SeeThrough);
            m_Manager = null;
            m_Piece = null;
            m_SeeThrough = null;
        }

        void OnDestroy() => End();
    }
}
