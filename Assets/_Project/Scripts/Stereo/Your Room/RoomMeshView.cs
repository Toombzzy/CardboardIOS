using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // The saved room's shape, put where the room is. Once the room is recognized it stands where SavedRoom says the
    // room is measured to be in the world, all the time, so it meets the real one that the camera shows. Things then collide with the real furniture and walls, and, if
    // the user wants (Hide behind furniture), passthrough hides what's behind them. The My Room app shows it as a place
    // to walk in (ShowRoom), and the lobby as its own walls once it's recognized (StandIn); in My Room it also works unrecognized, standing around the user, but not lined up.
    //   It's built anew from the scan first, whole and flat (RoomModel, or RoomTidy where that can't be); RoomFinder has the scan as it was measured. It's read, unpacked and made ready for collisions off the main thread. Put it on the XR Origin. Logs [Room].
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
        // What was last asked for, and what's there.
        bool m_IsTidy;
        bool m_HasTidy;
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

        // The tidy copy or the scan as it was measured, whatever the setting says, to look at; null for the setting's. The other is read again, so there's only ever one in memory.
        public bool? Tidy { get; set; }
        bool WantsTidy => Tidy ?? VisionSettings.TidyRoom.On;
        // Whether what's shown is the tidy copy.
        public bool IsTidy => m_HasTidy;
        public bool IsChanging { get; private set; }

        // The places in the tidy copy's walls that only the user can tell about, in the room's own space; none for the scan. See Choose.
        public IReadOnlyList<RoomGap> Gaps { get; private set; } = Array.Empty<RoomGap>();

        // Fills one of them or leaves it open. The room is read again with that, which takes a moment.
        public void Choose(int gap, GapChoice choice)
        {
            if (m_Id == null || gap < 0 || gap >= Gaps.Count || Gaps[gap].choice == choice)
                return;
            m_Room.ChooseGap(m_Id, gap, choice);
            Debug.Log($"[Room] Gap {gap + 1} of {Gaps.Count}, {Gaps[gap].size.x:F1} by {Gaps[gap].size.y:F1} m: {choice}");
            Load(m_Id);
        }

        // Where it's drawn, lined up or not. False while it isn't.
        public bool TryGetShown(out Pose place)
        {
            place = m_Object != null ? new Pose(m_Object.transform.position, m_Object.transform.rotation) : Pose.identity;
            return m_Object != null && ShowRoom && (m_IsLinedUp || m_IsAround);
        }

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
            if ((id != m_Id || id != null && m_IsTidy != WantsTidy) && (id == null || m_Room.IsKnown || ShowRoom))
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
            RoomSurfaces.Scanned = m_IsLinedUp ? m_Collider : null;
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
            var tidy = m_IsTidy = WantsTidy;
            IsChanging = id != null;
            if (id == null)
            {
                Unload();
                return;
            }
            try
            {
                var started = Time.realtimeSinceStartup;
                await Awaitable.BackgroundThreadAsync();
                var shape = tidy ? RoomMesh.FromBytes(m_Room.ReadTidy(id), k_TidyMark + id) : null;
                var how = shape != null ? ", tidied before" : "";
                if (shape == null)
                {
                    var scan = shape = RoomMesh.FromBytes(m_Room.ReadMesh(id), id);
                    if (tidy && scan != null && !scan.IsEmpty)
                        shape = Tidied(scan, id);
                    tidy = shape != scan;
                    how = tidy ? $" of the scan's {scan.Triangles.Length / 3}, tidied now" : "";
                }
                IReadOnlyList<RoomGap> gaps = Array.Empty<RoomGap>();
                if (tidy)
                {
                    gaps = m_Room.Gaps(id);
                    shape = RoomGaps.Opened(shape, gaps);
                }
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
                m_HasTidy = tidy;
                Gaps = gaps;
                Make();
                Debug.Log($"[Room] The room's shape is in, {shape.Triangles.Length / 3} triangles{how}, after {Time.realtimeSinceStartup - started:F1} s");
            }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Debug.LogException(e);
            }
            finally
            {
                // Always on the main thread by now.
                if (loading == m_Loading)
                    IsChanging = false;
            }
        }

        // Kept beside the scan, so it's only made once for each: the app's start has enough to do. Another number here has them all made again, for when RoomModel or RoomTidy changes.
        const string k_TidyMark = "tidy 4 ";

        // The scan itself if anything's wrong with it: a bumpy room is better than none. Not for the main thread.
        RoomMesh Tidied(RoomMesh scan, string id)
        {
            try
            {
                var tidy = RoomModel.Modelled(scan, out var report);
                var flat = tidy == null ? RoomTidy.Tidied(RoomModel.WithTops(scan, ref report)) : null;
                Debug.Log($"[Room] {(tidy != null ? "Built the room anew" : "The room couldn't be made out, so what was scanned is made flat, with its tables whole")}: " +
                          $"{report.Surfaces} surfaces, {report.Cells} cells, {report.Space:F0} m3 with {report.Shell:F0} m2 around it, {report.Seen:P0} of that seen, {report.Held:P0} of the scan in it, {report.Tops} tops of {report.TopArea:F1} m2, {report.TopSeen:F1} of it scanned, {report.Gaps?.Count ?? 0} gaps to ask about");
                m_Room.SetGaps(id, report.Gaps ?? new List<RoomGap>());
                tidy ??= flat;
                if (tidy.IsEmpty)
                    return scan;
                try
                {
                    m_Room.SaveTidy(id, tidy.ToBytes(k_TidyMark + id));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Room] The tidy shape couldn't be kept, so it's made again next time: {e.Message}");
                }
                return tidy;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Room] The room's shape couldn't be tidied, so it's as it was scanned: {e.Message}");
                return scan;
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
            Gaps = Array.Empty<RoomGap>();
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
