using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // The saved room's shape, put where the room is. Once the room is recognized it stands where SavedRoom says the
    // room is measured to be in the world, all the time, so it meets the real one that the camera shows. Things then collide with the real furniture and walls, and, if
    // the user wants (Hide behind furniture), passthrough hides what's behind them. The My Room app shows it as a place
    // to walk in (ShowRoom), and the lobby as its own walls once it's recognized (StandIn); in My Room it also works unrecognized, standing around the user, but not lined up.
    //   It's read, unpacked and made ready for collisions off the main thread. Put it on the XR Origin. Logs [Room].
    public class RoomMeshView : MonoBehaviour
    {
        // Unity's own Ignore Raycast layer: the gaze goes through to menus and to AR's surfaces, which are what's pressed.
        const int k_Layer = RoomSurfaces.k_RoomLayer;

        [SerializeField] SavedRoom m_Room;
        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] PassthroughController m_Passthrough;
        [SerializeField] Material m_RoomMaterial;
        [Tooltip("Writes depth only (CardboardXR/DepthMask).")]
        [SerializeField] Material m_HideMaterial;
        [Tooltip("The virtual floor's height, for a room that isn't recognized.")]
        [SerializeField] float m_FloorHeight = -1.6f;

        string m_Id;
        int m_Loading;
        GameObject m_Object;
        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        MeshCollider m_Collider;
        Vector3 m_Middle;
        float m_MeshFloor;
        bool m_IsLinedUp;
        bool m_IsAround;
        bool m_WasKnown;
        Material m_SeeThrough;
        // Where the room is in AR's session space, as far as the mesh has followed it there, and in which of its spaces.
        Pose m_InSession;
        int m_Space = -1;
        const float k_FollowSeconds = 0.25f;
        const float k_Jump = 0.3f;

        // Shows it, for the My Room app.
        public bool ShowRoom { get; set; }

        // Another of the rooms to show, by its ID, or null for the one the user is in or was in last.
        public string Viewed { get; set; }
        // With ShowRoom and passthrough, draws it see-through over the real room, to see how well it lines up.
        public bool Compare { get; set; }

        // Shows it instead of the lobby's own room, wherever the user really is in theirs.
        public bool StandIn { get; set; }

        public bool IsReady => m_Object != null;
        // Whether it stands exactly on the real room.
        public bool IsLinedUp => m_IsLinedUp;

        // The middle of the room in the world, across the floor, once it's known where the room is.
        public bool TryGetMiddle(out Vector3 middle)
        {
            var known = m_IsLinedUp && m_Object != null;
            middle = known ? m_Object.transform.TransformPoint(m_Middle) : Vector3.zero;
            return known;
        }

        // Where the room's own space is in the world, once that's known.
        public bool TryGetPlace(out Pose place)
        {
            var known = m_IsLinedUp && m_Object != null;
            place = known ? new Pose(m_Object.transform.position, m_Object.transform.rotation) : Pose.identity;
            return known;
        }

        // Where something could walk in it, in its own space. Made the first time it's asked for, over a moment (RoomPaths.IsReady). Null without a room.
        public RoomPaths Paths => m_Mesh == null ? null : m_Paths ??= new RoomPaths(m_Mesh);
        RoomPaths m_Paths;

        // How far it is from a place in the world to the room's walls or furniture that way (of length 1), or this far if there's nothing nearer.
        public float Clear(Vector3 from, Vector3 way, float far) =>
            m_IsLinedUp && m_Collider != null && m_Collider.enabled && m_Collider.Raycast(new Ray(from, way), out var hit, far) ? hit.distance : far;

        void Update()
        {
            // While it's being replaced the old one stays.
            var known = m_Room.State == RoomState.Recognized;
            // Finding out where the user is brings that room up, in its place.
            if (known && !m_WasKnown)
                Viewed = null;
            m_WasKnown = known;
            var id = ShowRoom && Viewed != null ? Viewed : m_Room.MeshId;
            if (id != m_Id && (id == null || m_Room.IsKnown || ShowRoom))
                Load(id);
            if (!known || m_Id != m_Room.Id)
            {
                m_IsLinedUp = false;
                m_Space = -1;
            }
            else if (m_Room.IsKnown)
                m_IsLinedUp = true;
            var standIn = StandIn && !ShowRoom && m_IsLinedUp && m_Object != null && VisionSettings.RoomInLobby.On;
            VirtualEnvironment.SetReplaced(standIn);
            if (m_Object == null)
                return;

            if (m_IsLinedUp)
            {
                m_IsAround = false;
                var room = Follow();
                var at = m_Object.transform;
                at.SetParent(null, true);
                if ((at.position - room.position).sqrMagnitude > 1e-7f || HeadPoseFusion.AngleBetween(at.rotation, room.rotation) > 1e-4f)
                    at.SetPositionAndRotation(room.position, room.rotation);
            }
            else if (ShowRoom && !m_IsAround)
            {
                PutAround();
            }
            else if (!ShowRoom)
            {
                // Next time it's put around where the user is then.
                m_IsAround = false;
            }
            var hide = m_IsLinedUp && !ShowRoom && VisionSettings.HideBehind.On && m_Passthrough.IsOn;
            var compare = ShowRoom && Compare && m_IsLinedUp && m_Passthrough.IsOn;
            var material = compare ? SeeThrough() : ShowRoom || standIn && !m_Passthrough.IsOn ? m_RoomMaterial : m_HideMaterial;
            if (m_Renderer.sharedMaterial != material)
                m_Renderer.sharedMaterial = material;
            // In passthrough the real room can be seen.
            m_Renderer.enabled = compare || (ShowRoom ? !m_Passthrough.IsOn && (m_IsLinedUp || m_IsAround) : hide || standIn && !m_Passthrough.IsOn);
            m_Collider.enabled = m_IsLinedUp || ShowRoom && m_IsAround;
        }

        // Eases to where the room was last measured to be, in AR's space, so that the view being moved leaves it on the real room.
        Pose Follow()
        {
            var to = m_Room.InSession;
            var share = m_Space != m_Room.Space || Vector3.Distance(m_InSession.position, to.position) > k_Jump ? 1f
                : 1f - Mathf.Exp(-Time.unscaledDeltaTime / k_FollowSeconds);
            m_Space = m_Room.Space;
            m_InSession = new Pose(Vector3.Lerp(m_InSession.position, to.position, share), Quaternion.Slerp(m_InSession.rotation, to.rotation, share));
            return m_InSession.GetTransformedBy(m_Fusion.SessionToWorld);
        }

        Material SeeThrough()
        {
            if (m_SeeThrough == null)
                m_SeeThrough = RoomMeshScanner.SeeThrough(m_RoomMaterial);
            return m_SeeThrough;
        }

        // Its middle at the user, its floor at the virtual one.
        void PutAround()
        {
            var head = m_Fusion.transform.position;
            m_Object.transform.SetParent(null, false);
            m_Object.transform.SetPositionAndRotation(new Vector3(head.x, m_FloorHeight - m_MeshFloor, head.z) - m_Middle, Quaternion.identity);
            m_IsAround = true;
        }

        async void Load(string id)
        {
            var loading = ++m_Loading;
            m_Id = id;
            if (id == null)
            {
                Unload();
                return;
            }
            try
            {
                var started = Time.realtimeSinceStartup;
                await Awaitable.BackgroundThreadAsync();
                var shape = RoomMesh.FromBytes(m_Room.ReadMesh(id), id);
                var middle = shape?.Middle() ?? Vector3.zero;
                var floor = shape?.FloorHeight() ?? 0f;
                await Awaitable.MainThreadAsync();
                if (this == null || loading != m_Loading)
                    return;
                if (shape == null || shape.IsEmpty)
                {
                    Unload();
                    Debug.LogWarning("[Room] The saved room's shape can't be read");
                    return;
                }
                var mesh = new Mesh { name = "Saved Room", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(shape.Points);
                mesh.SetTriangles(shape.Triangles, 0);
                var meshId = mesh.GetEntityId();
                // Otherwise the collider does this work when it's given the mesh, on the main thread.
                await Awaitable.BackgroundThreadAsync();
                Physics.BakeMesh(meshId, false);
                await Awaitable.MainThreadAsync();
                if (this == null || loading != m_Loading)
                {
                    Destroy(mesh);
                    return;
                }
                Unload();
                m_Mesh = mesh;
                m_Middle = middle;
                m_MeshFloor = floor;
                Make();
                Debug.Log($"[Room] The room's shape is in, {shape.Triangles.Length / 3} triangles, after {Time.realtimeSinceStartup - started:F1} s");
            }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Debug.LogException(e);
            }
        }

        void Make()
        {
            m_Object = new GameObject("Saved Room") { layer = k_Layer };
            m_Object.transform.SetParent(transform, false);
            m_Object.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = m_Object.AddComponent<MeshRenderer>();
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.enabled = false;
            m_Collider = m_Object.AddComponent<MeshCollider>();
            m_Collider.enabled = false;
            m_Collider.sharedMesh = m_Mesh;
            m_IsAround = false;
        }

        void Unload()
        {
            m_Paths?.Dispose();
            m_Paths = null;
            if (m_Object != null)
                Destroy(m_Object);
            if (m_Mesh != null)
                Destroy(m_Mesh);
            m_Object = null;
            m_Mesh = null;
        }

        void OnDestroy()
        {
            m_Loading++;
            VirtualEnvironment.SetReplaced(false);
            Unload();
            if (m_SeeThrough != null)
                Destroy(m_SeeThrough);
        }
    }
}
