using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo
{
    // Compares what LiDAR sees with the scanned rooms' shapes. While the room isn't known it gathers a look around and
    // searches every scan for it; once it is, it checks where the room is in AR's space, which drifts: several times a second until
    // the two line up, and then every second.
    // When AR lost its place, as in the dark, it looks again at once, and in a dark room, where AR drifts most, it keeps checking quickly.
    //   Nothing seen moves by it directly: SavedRoom is told, and the view goes back by the room as the head's own movement
    // hides it (RoomAnchor, RoomReturn). It uses the depth that's measured for the hands and passthrough, and keeps that on in
    // every app that runs in 6DoF, hands or not. It does nothing while a room is scanned. The comparing is done off the main thread.
    // Put it on the XR Origin. Logs [Room].
    [DefaultExecutionOrder(50)]
    public class RoomFinder : MonoBehaviour
    {
        const float k_LookSeconds = 0.2f;
        const float k_CheckSeconds = 1f;
        const float k_QuickCheckSeconds = 0.3f;
        // How many checks are quick once the room is found, and again when one is farther off than this, in meters.
        const int k_QuickChecks = 12;
        const int k_MoreChecks = 4;
        const float k_Off = 0.025f;
        const float k_Near = 0.015f;
        const float k_SearchSeconds = 1.5f;
        // After several searches without a room it's most likely none of them.
        const float k_LateSearchSeconds = 20f;
        const int k_EarlySearches = 10;
        // And after this many the user is surely somewhere that wasn't scanned: in a log a hot phone went on searching for 20 minutes there.
        const float k_ElsewhereSearchSeconds = 60f;
        const int k_LateSearches = 16;
        // The same while the user waits for it (SavedRoom.LineUpNow).
        const float k_HurryLookSeconds = 0.1f;
        const float k_HurryCheckSeconds = 0.15f;
        const float k_HurrySearchSeconds = 0.5f;
        float m_Hurried;
        // While nobody waits a search has one core, and then rests for this many times as long as it took: without a room to find, as in a dark one, searches once kept
        // three cores of a hot phone busy for a sixth of the time, and half of the frames that came late came in them.
        const float k_RestTimes = 3f;
        const float k_LogSeconds = 15f;
        // One in this many of the depth image's pixels each way.
        const int k_Skip = 5;
        // In meters. Nearer is mostly the user's hands, and LiDAR gets vague farther off.
        const float k_Nearest = 0.6f;
        const float k_Farthest = 4.5f;
        // A depth image and a pose belong together if their timestamps are this close.
        const long k_MatchNs = 1_000_000;

        [SerializeField] SavedRoom m_Room;
        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] ArPoseSource m_PoseSource;
        [SerializeField] ARCameraManager m_CameraManager;
        [SerializeField] AROcclusionManager m_Occlusion;

        readonly RoomGlimpses m_Glimpses = new();
        readonly RoomFix m_Fix = new();
        // The last second's looks, in AR's session space.
        readonly Queue<List<Vector3>> m_Looks = new();
        // The rooms' shapes, by ID; null for one that can't be read.
        readonly Dictionary<string, RoomShape> m_Shapes = new();
        Matrix4x4 m_Display;
        bool m_HasDisplay;
        int m_Space = -1;
        string m_FixedRoom;
        RoomState m_LastState;
        bool m_Busy;
        // Whether every scan is being compared with what's seen, for the log of slow frames.
        public static bool IsSearching { get; private set; }
        int m_Searches;
        int m_Quick;
        float m_LinesUpUntil;
        const float k_LineUpSeconds = 10f;

        // Whether the room has only just been found and is still being lined up with what's seen, which says nothing about AR's own space.
        public bool IsLiningUp => m_Quick > 0 && Time.unscaledTime < m_LinesUpUntil;
        // Since when AR has been without its place, or -1, and how long that has to be to doubt where it says it is after, in seconds.
        float m_LostSince = -1f;
        const float k_DoubtSeconds = 0.5f;
        float m_NextLook;
        float m_NextCheck;
        float m_NextSearch;
        float m_NextLog;
        // Each time AR's space is moved under the view: a comparison from before that means nothing after.
        int m_Moves;
        // When a room that was known is found again, every window in it moves, the locked ones too. So it has to be found in the same place several times in a row: this much of
        // what's seen has to fit, or it takes more of them, and somewhere far from where it was has to be both. A room has places that look alike, and one look at the
        // wrong one once sent the windows across it. Until then they stay where the user sees them, and it's looked for again as the user looks around.
        const float k_Certain = 0.85f;
        const int k_AgreeCertain = 2;
        const int k_AgreeUncertain = 4;
        // Farther than this from where it was, in meters and degrees, at the user.
        const float k_FarMeters = 1f;
        const float k_FarDegrees = 15f;
        // Two of them are in the same place.
        const float k_SameMeters = 0.15f;
        const float k_SameDegrees = 4f;
        Pose m_LastFound;
        int m_Agreed;
        // Whether what's seen has ever fitted the room where it's thought to be. AR recognizing its map says so by itself, and was wrong for a whole session in the log: with
        // nothing that was ever right to go back to, the windows stay when the room is found.
        bool m_HasFitted;

        void OnEnable()
        {
            m_CameraManager.frameReceived += OnFrame;
            m_Fusion.SpaceMoved += OnSpaceMoved;
        }

        void OnDisable()
        {
            if (m_CameraManager != null)
                m_CameraManager.frameReceived -= OnFrame;
            if (m_Fusion != null)
                m_Fusion.SpaceMoved -= OnSpaceMoved;
        }

        // The room goes along, so what's in it stays where the user sees it, and is then checked against what the camera sees.
        void OnSpaceMoved(Pose by)
        {
            m_Moves++;
            m_Agreed = 0;
            m_Glimpses.Clear();
            m_Looks.Clear();
            m_Searches = 0;
            m_NextLook = m_NextCheck = m_NextSearch = 0f;
            if (m_Room.State != RoomState.Recognized)
                return;
            if (m_FixedRoom != m_Room.Id)
            {
                // Recognized, but not compared yet, or without a shape to compare.
                m_Room.Moved(m_Room.InSession.GetTransformedBy(by));
                return;
            }
            m_Fix.Set(m_Fix.Room.GetTransformedBy(by));
            m_Fix.Doubt();
            m_Quick = k_QuickChecks;
            m_Room.Moved(m_Fix.Room);
            Debug.Log("[Room] AR's space moved; the room is kept where it was, and checked");
        }

        // Whether a room that was found is sure enough to move the windows for, by how far that is, and how many times in a row it was found there. asked: the user waits for
        // it to line up, and sees to it that it does. Public, for testing.
        public static bool IsCertain(float share, bool wasKnown, int agreed, float way, float turn, bool asked)
        {
            if (!wasKnown)
                return true;
            if (asked)
                return agreed >= k_AgreeCertain;
            var far = way > k_FarMeters || Mathf.Abs(turn) > k_FarDegrees;
            return share >= k_Certain ? agreed >= (far ? k_AgreeUncertain : k_AgreeCertain) : !far && agreed >= k_AgreeUncertain;
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            if (!args.displayMatrix.HasValue)
                return;
            m_Display = args.displayMatrix.Value;
            m_HasDisplay = true;
        }

        void LateUpdate()
        {
            if (m_Space != m_Room.Space)
            {
                m_Space = m_Room.Space;
                m_FixedRoom = null;
                m_HasFitted = false;
                m_Agreed = 0;
                m_Searches = 0;
                m_NextSearch = 0f;
                m_Glimpses.Clear();
                m_Looks.Clear();
            }
            if (m_Room.State != m_LastState)
            {
                // As after Line up in My Room, which means now.
                m_LastState = m_Room.State;
                m_Searches = 0;
                m_NextSearch = 0f;
            }
            KeepDepth();
            LookAhead(Time.unscaledTime);
            LookForLevels(Time.unscaledTime);
            NoticeLoss();
            var hurried = m_Hurried != m_Room.HurriesUntil;
            m_Hurried = m_Room.HurriesUntil;
            if (hurried && m_Room.Hurries)
            {
                m_Searches = 0;
                m_NextLook = m_NextCheck = m_NextSearch = 0f;
                // Where it's thought to be may be wrong: a few looks that don't fit are enough to search again.
                if (m_Room.State == RoomState.Recognized && m_FixedRoom == m_Room.Id)
                {
                    m_Fix.Doubt();
                    m_Quick = k_QuickChecks;
                    m_LinesUpUntil = Time.unscaledTime + k_LineUpSeconds;
                }
            }
            if (!m_Fusion.IsArTracking || !Stability.IsTracking || m_Room.IsScanning || m_Room.State == RoomState.Looking || !m_Room.HasShapes)
                return;
            var now = Time.unscaledTime;
            if (now >= m_NextLook)
                Look(now);
            if (m_Busy)
                return;
            if (m_Room.State == RoomState.Recognized)
            {
                if (m_FixedRoom != m_Room.Id)
                {
                    m_FixedRoom = m_Room.Id;
                    m_HasFitted = false;
                    m_Agreed = 0;
                    m_Fix.Set(m_Room.InSession);
                    m_Quick = k_QuickChecks;
                    m_LinesUpUntil = now + k_LineUpSeconds;
                    // Somebody waits: if AR was wrong about it, a few looks are enough to search by its shape instead.
                    if (m_Room.Hurries)
                        m_Fix.Doubt();
                }
                if (now >= m_NextCheck && m_Looks.Count >= 3)
                {
                    m_NextCheck = now + (m_Room.Hurries ? k_HurryCheckSeconds : m_Quick > 0 || DarkRoom.IsDark ? k_QuickCheckSeconds : k_CheckSeconds);
                    Check();
                    return;
                }
                if (!m_Fix.IsLost)
                    return;
            }
            if (now < m_NextSearch || !m_Glimpses.IsEnough(now))
                return;
            m_NextSearch = now + (m_Room.Hurries ? k_HurrySearchSeconds : ++m_Searches <= k_EarlySearches ? k_SearchSeconds : m_Searches <= k_LateSearches ? k_LateSearchSeconds : k_ElsewhereSearchSeconds);
            Search(m_Glimpses.Points(now));
        }

        // What was seen before AR lost its place is in the way: where that was in AR's space may no longer be true.
        void NoticeLoss()
        {
            var now = Time.unscaledTime;
            if (!Stability.IsTracking)
            {
                if (m_LostSince < 0f)
                    m_LostSince = now;
                return;
            }
            var lostFor = m_LostSince < 0f ? 0f : now - m_LostSince;
            m_LostSince = -1f;
            if (lostFor < k_DoubtSeconds)
                return;
            m_Glimpses.Clear();
            m_Looks.Clear();
            m_Searches = 0;
            m_NextLook = m_NextCheck = m_NextSearch = 0f;
            if (m_Room.State != RoomState.Recognized || m_FixedRoom != m_Room.Id)
                return;
            m_Fix.Doubt();
            m_Quick = k_QuickChecks;
            Debug.Log($"[Room] AR was lost for {lostFor:F1} s; checking where the room is");
        }

        // HandTracker turns it off when it stops. It isn't turned off here: HandTracker may be using it, and without AR it costs nothing.
        void KeepDepth()
        {
            if (Application.platform == RuntimePlatform.IPhonePlayer && m_Occlusion != null && !m_Occlusion.enabled &&
                m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof && m_Room.HasShapes)
                m_Occlusion.enabled = true;
        }

        // How far the room is where the head points, for the gaze's dot (RoomAhead).
        const float k_AheadSeconds = 0.1f;
        // In the depth image's pixels, to either side: about a degree.
        const int k_AheadReach = 3;
        readonly float[] m_Ahead = new float[(2 * k_AheadReach + 1) * (2 * k_AheadReach + 1)];
        float m_NextAhead;

        void LookAhead(float now)
        {
            if (now < m_NextAhead || !Stability.DepthOn || !Stability.IsTracking)
                return;
            m_NextAhead = now + k_AheadSeconds;
            if (!m_HasDisplay || m_Occlusion == null || !m_Occlusion.isActiveAndEnabled || !m_PoseSource.TryGetLatest(out var pose) ||
                !m_CameraManager.TryGetIntrinsics(out var camera) || !m_Occlusion.TryAcquireEnvironmentDepthCpuImage(out var depth))
                return;
            using (depth)
            {
                if (depth.format != XRCpuImage.Format.DepthFloat32)
                    return;
                var toWorld = m_Fusion.SessionToWorld;
                var head = m_Fusion.transform;
                AxesOnScreen(m_Display, out var across, out var down);
                var ahead = Quaternion.Inverse(toWorld.rotation * pose.rotation) * head.forward;
                if (!TryToPixel(ahead, camera.principalPoint, camera.focalLength, across, down, out var pixel))
                    return;
                var (x, y) = ((int)(pixel.x / camera.resolution.x * depth.width), (int)(pixel.y / camera.resolution.y * depth.height));
                var meters = depth.GetPlane(0);
                var floats = meters.data.Reinterpret<float>(1);
                var row = meters.rowStride / sizeof(float);
                var count = 0;
                for (var v = Mathf.Max(0, y - k_AheadReach); v <= Mathf.Min(depth.height - 1, y + k_AheadReach); v++)
                {
                    for (var u = Mathf.Max(0, x - k_AheadReach); u <= Mathf.Min(depth.width - 1, x + k_AheadReach); u++)
                    {
                        var d = floats[v * row + u];
                        if (d > 0.1f && d < 12f)
                            m_Ahead[count++] = d;
                    }
                }
                if (count == 0)
                    return;
                var there = toWorld.position + toWorld.rotation * (pose.position + pose.rotation * (ahead / ahead.z * RoomAhead.Middle(m_Ahead, count)));
                RoomAhead.See(Vector3.Dot(there - head.position, head.forward), now);
            }
        }

        // What faces up in the depth image while the room is scanned, for the tables and seats ARKit's shape of it leaves out (RoomLevels).
        const float k_LevelSeconds = 0.15f;
        const int k_LevelSkip = 4;
        const float k_LevelNearest = 0.3f;
        const float k_LevelFarthest = 3.5f;
        Vector3[] m_LevelPoints;
        float m_NextLevels;

        void LookForLevels(float now)
        {
            if (!m_Room.IsScanning || now < m_NextLevels || !Stability.IsTracking)
                return;
            if (!m_HasDisplay || m_Occlusion == null || !m_Occlusion.isActiveAndEnabled || !m_PoseSource.TryGetLatest(out var pose) ||
                !m_CameraManager.TryGetIntrinsics(out var camera) || !m_Occlusion.TryAcquireEnvironmentDepthCpuImage(out var depth))
                return;
            using (depth)
            {
                if (depth.format != XRCpuImage.Format.DepthFloat32 || Math.Abs((long)Math.Round(depth.timestamp * 1e9) - pose.timestampNs) > k_MatchNs ||
                    !m_Occlusion.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence))
                    return;
                m_NextLevels = now + k_LevelSeconds;
                using (confidence)
                {
                    if (confidence.width != depth.width || confidence.height != depth.height || confidence.format != XRCpuImage.Format.OneComponent8)
                        return;
                    AxesOnScreen(m_Display, out var across, out var down);
                    var meters = depth.GetPlane(0);
                    var floats = meters.data.Reinterpret<float>(1);
                    var row = meters.rowStride / sizeof(float);
                    var sure = confidence.GetPlane(0);
                    int wide = depth.width / k_LevelSkip, high = depth.height / k_LevelSkip;
                    if (m_LevelPoints == null || m_LevelPoints.Length != wide * high)
                        m_LevelPoints = new Vector3[wide * high];
                    for (var j = 0; j < high; j++)
                        for (var i = 0; i < wide; i++)
                        {
                            int x = i * k_LevelSkip + k_LevelSkip / 2, y = j * k_LevelSkip + k_LevelSkip / 2;
                            var d = floats[y * row + x];
                            // What it's only fairly sure of too: that's how it sees a dark or shiny top. It has to be seen there again and again anyway.
                            if (!(d > k_LevelNearest && d < k_LevelFarthest) || sure.data[y * sure.rowStride + x] < 1)
                            {
                                m_LevelPoints[j * wide + i] = new Vector3(float.NaN, 0f, 0f);
                                continue;
                            }
                            var inImage = new Vector2((x + 0.5f) / depth.width * camera.resolution.x, (y + 0.5f) / depth.height * camera.resolution.y);
                            m_LevelPoints[j * wide + i] = pose.position + pose.rotation * FromCamera(inImage, d, camera.principalPoint, camera.focalLength, across, down);
                        }
                    m_Room.Levels.Add(m_LevelPoints, wide, pose.position);
                }
            }
        }

        // Which of the camera image's pixels a way in the AR camera's axes goes through: FromCamera the other way around. False if that's behind it. Public, for testing.
        public static bool TryToPixel(Vector3 way, Vector2 center, Vector2 focalLength, Vector2 across, Vector2 down, out Vector2 pixel)
        {
            pixel = default;
            if (way.z < 0.1f)
                return false;
            var onScreen = new Vector2(way.x, way.y) / way.z;
            pixel = center + new Vector2(Vector2.Dot(onScreen, across) * focalLength.x, Vector2.Dot(onScreen, down) * focalLength.y);
            return true;
        }

        void Look(float now)
        {
            if (!m_HasDisplay || m_Occlusion == null || !m_Occlusion.isActiveAndEnabled || !m_PoseSource.TryGetLatest(out var pose) ||
                !m_CameraManager.TryGetIntrinsics(out var camera) || !m_Occlusion.TryAcquireEnvironmentDepthCpuImage(out var depth))
                return;
            var points = new List<Vector3>();
            using (depth)
            {
                // The pose is of another image; the next frame's will do.
                if (depth.format != XRCpuImage.Format.DepthFloat32 || Math.Abs((long)Math.Round(depth.timestamp * 1e9) - pose.timestampNs) > k_MatchNs)
                    return;
                m_NextLook = now + (m_Room.Hurries ? k_HurryLookSeconds : k_LookSeconds);
                // Only what the sensor is sure of.
                if (!m_Occlusion.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence))
                    return;
                using (confidence)
                {
                    if (confidence.width != depth.width || confidence.height != depth.height || confidence.format != XRCpuImage.Format.OneComponent8)
                        return;
                    AxesOnScreen(m_Display, out var across, out var down);
                    var meters = depth.GetPlane(0);
                    var floats = meters.data.Reinterpret<float>(1);
                    var sure = confidence.GetPlane(0);
                    for (var y = k_Skip / 2; y < depth.height; y += k_Skip)
                    {
                        for (var x = k_Skip / 2; x < depth.width; x += k_Skip)
                        {
                            var d = floats[y * (meters.rowStride / sizeof(float)) + x];
                            if (!(d > k_Nearest && d < k_Farthest) || sure.data[y * sure.rowStride + x] < 2)
                                continue;
                            var inImage = new Vector2((x + 0.5f) / depth.width * camera.resolution.x, (y + 0.5f) / depth.height * camera.resolution.y);
                            points.Add(pose.position + pose.rotation * FromCamera(inImage, d, camera.principalPoint, camera.focalLength, across, down));
                        }
                    }
                }
            }
            if (points.Count < 100)
                return;
            var forward = pose.rotation * Vector3.forward;
            m_Glimpses.Add(points, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, now);
            m_Looks.Enqueue(points);
            while (m_Looks.Count > 4)
                m_Looks.Dequeue();
        }

        // A pixel at a depth, in the AR camera's axes: x right and y up on the screen, z forward. Public, for testing.
        public static Vector3 FromCamera(Vector2 pixel, float depth, Vector2 center, Vector2 focalLength, Vector2 across, Vector2 down)
        {
            var onScreen = across * ((pixel.x - center.x) / focalLength.x) + down * ((pixel.y - center.y) / focalLength.y);
            return new Vector3(onScreen.x, onScreen.y, 1f) * depth;
        }

        // Which way on the screen the camera image's columns and rows go, from AR's display matrix, as HandGeometry does.
        public static void AxesOnScreen(Matrix4x4 display, out Vector2 across, out Vector2 down)
        {
            var determinant = display.m00 * display.m11 - display.m10 * display.m01;
            across = ToAxis(new Vector2(display.m11, -display.m01) / determinant);
            down = ToAxis(new Vector2(-display.m10, display.m00) / determinant);
        }

        static Vector2 ToAxis(Vector2 v) => Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? new Vector2(Mathf.Sign(v.x), 0f) : new Vector2(0f, Mathf.Sign(v.y));

        async void Check()
        {
            m_Busy = true;
            var (space, id, guess, eyes, moves) = (m_Space, m_Room.Id, m_Fix.Room, m_Fusion.EyesInSession, m_Moves);
            var points = new List<Vector3>();
            foreach (var look in m_Looks)
                points.AddRange(look);
            try
            {
                await Awaitable.BackgroundThreadAsync();
                var shape = ShapeOf(id);
                var found = shape == null ? default : RoomMatch.Refine(shape, points, guess);
                await Awaitable.MainThreadAsync();
                if (this == null || shape == null || space != m_Room.Space || m_Room.State != RoomState.Recognized || m_Room.Id != id || m_FixedRoom != id || moves != m_Moves)
                    return;
                m_HasFitted |= found.Share >= RoomFix.k_FitsToJump;
                var jumped = m_Fix.Add(found.Room, found.Share, eyes, m_Quick > 0);
                m_Quick = jumped ? k_QuickChecks : m_Fix.LastOff > k_Off ? Mathf.Max(m_Quick - 1, k_MoreChecks) : Mathf.Max(0, m_Quick - 1);
                // Somebody waits, and it's as near as a comparison can tell.
                if (m_Room.Hurries && !jumped && found.Share >= RoomFix.k_Fits && m_Fix.LastOff < k_Near)
                    m_Quick = Mathf.Max(0, m_Quick - 3);
                if (jumped || m_Quick == 0)
                    m_LinesUpUntil = 0f;
                if (jumped)
                    Debug.Log("[Room] AR's space had moved from the scanned room; the room has been found in it again");
                m_Room.Moved(m_Fix.Room);
                m_Room.Checked(found.Share, m_Fix.LastOff);
                if (Time.unscaledTime < m_NextLog)
                    return;
                m_NextLog = Time.unscaledTime + k_LogSeconds;
                Debug.Log($"[Room] {found.Share:P0} of what's seen fits the scan, {m_Fix.LastOff * 100f:F1} cm off{(m_Fix.IsLost ? ", so looking for the room again" : "")}");
            }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Debug.LogException(e);
            }
            finally
            {
                m_Busy = false;
            }
        }

        async void Search(List<Vector3> points)
        {
            m_Busy = IsSearching = true;
            var space = m_Space;
            var moves = m_Moves;
            var state = m_Room.State;
            var was = m_Room.Id;
            var ids = new List<string>();
            foreach (var room in m_Room.Rooms)
            {
                if (room.hasMesh)
                    ids.Add(room.id);
            }
            var began = Time.realtimeSinceStartup;
            var cores = m_Room.Hurries ? 3 : 1;
            try
            {
                await Awaitable.BackgroundThreadAsync();
                var results = new List<RoomMatch.Result>();
                // Read one by one, and then compared all at once.
                var shapes = ids.ConvertAll(ShapeOf);
                shapes.RemoveAll(shape => shape == null);
                var each = new List<RoomMatch.Result>[shapes.Count];
                System.Threading.Tasks.Parallel.For(0, shapes.Count, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = cores },
                    i => each[i] = RoomMatch.Search(shapes[i], points));
                foreach (var found in each)
                    results.AddRange(found);
                var sure = RoomMatch.TryChoose(results, out var best, out var why);
                await Awaitable.MainThreadAsync();
                if (this == null)
                    return;
                var took = Time.realtimeSinceStartup - began;
                Debug.Log($"[Room] Compared {points.Count} points with {ids.Count} scans in {took:F1} s: {why}");
                var rest = m_Room.Hurries ? 0f : took * k_RestTimes;
                m_NextSearch = Mathf.Max(m_NextSearch, Time.unscaledTime + rest);
                if (!sure || space != m_Room.Space || m_Room.State != state || m_Room.IsScanning || moves != m_Moves)
                    return;
                // The same room again is AR having moved, and the windows go back to their places in it.
                var again = state == RoomState.Recognized && was == best.Id && m_FixedRoom == best.Id && m_HasFitted;
                var eyes = m_Fusion.EyesInSession;
                m_Agreed = m_Agreed > 0 && RoomFix.Off(m_LastFound, best.Room, eyes, out var other).magnitude < k_SameMeters && Mathf.Abs(other) < k_SameDegrees ? m_Agreed + 1 : 1;
                m_LastFound = best.Room;
                var turn = 0f;
                var way = again ? RoomFix.Off(m_Fix.Room, best.Room, eyes, out turn).magnitude : 0f;
                if (!IsCertain(best.Share, again && !m_Fusion.IsCovered, m_Agreed, way, turn, m_Room.Hurries))
                {
                    Debug.Log($"[Room] It may be {way * 100f:F0} cm and {turn:F0} deg from where it was, seen {m_Agreed} times; the windows stay until that's sure");
                    m_NextSearch = Time.unscaledTime + Mathf.Max(k_HurrySearchSeconds, rest);
                    return;
                }
                if (again)
                    Debug.Log($"[Room] It's {way * 100f:F0} cm and {turn:F0} deg from where it was, and the windows go along, by {best.Share:P0} seen {m_Agreed} times");
                m_Agreed = 0;
                m_HasFitted = true;
                m_Searches = 0;
                m_Fix.Set(best.Room);
                m_FixedRoom = best.Id;
                m_Quick = k_QuickChecks;
                m_LinesUpUntil = again ? 0f : Time.unscaledTime + k_LineUpSeconds;
                m_Room.Found(best.Id, best.Room);
            }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Debug.LogException(e);
            }
            finally
            {
                m_Busy = IsSearching = false;
            }
        }

        // Only one comparison runs at a time, so this isn't used from two threads at once.
        RoomShape ShapeOf(string id)
        {
            if (m_Shapes.TryGetValue(id, out var shape))
                return shape;
            var mesh = RoomMesh.FromBytes(m_Room.ReadMesh(id), id);
            return m_Shapes[id] = mesh == null || mesh.IsEmpty ? null : new RoomShape(id, mesh);
        }
    }
}
