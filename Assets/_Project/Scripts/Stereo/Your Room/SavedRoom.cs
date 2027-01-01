using System;
using System.Collections.Generic;
using System.IO;
using CardboardXR.UI;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_IOS || UNITY_EDITOR
using UnityEngine.XR.ARKit;
#endif

namespace CardboardXR.Stereo
{
    // How well ARKit knows the room so far, as its ARWorldMappingStatus.
    public enum RoomMapping
    {
        None,
        Limited,
        Extending,
        Mapped,
    }

    // Knows the user's rooms again after the app restarts. There can be several; the current one was recognized or scanned last. Each time 6DoF starts, ARKit is given the map saved
    // by a scan (RoomScanScreen). Once it recognizes the room, its space is the scan's again, so what was left somewhere
    // in the room can be put back there (TryGetScreen). If it doesn't in time (RoomRecognition), the map is taken away,
    // tracking starts normally, and RoomFinder goes on looking for any of the rooms by their shapes. Without a saved room, and on Android, this does nothing. Files are read and maps unpacked
    // off the main thread. Put it on the XR Origin. Logs [Room].
    public class SavedRoom : MonoBehaviour
    {
        // The view's height and heading settle on the room for a moment after it's recognized. Nothing is put back
        // until then, or for longer than this, in seconds.
        const float k_SettleSeconds = 0.7f;
        const float k_HurrySettleSeconds = 0.3f;
        const float k_NoticeSeconds = 5f;
        const float k_MapRequestSeconds = 15f;

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] ARSession m_Session;

        readonly RoomRecognition m_Recognition = new();
        RoomStore m_Store;
        bool m_WasSixDof;
        // Goes up whenever 6DoF starts or stops, to drop a map that was still being read.
        int m_Start;
        bool m_MapGiven;
        float m_KnownFor;
        GameObject m_Notice;
        TMP_Text m_NoticeText;
        float m_NoticeUntil;

        // Where the current room's axes are in AR's session space: the same, if ARKit recognized it by its map or it was scanned
        // just now, and otherwise wherever its shape was found to be (RoomFinder).
        public Pose InSession { get; private set; } = Pose.identity;
        // Goes up whenever AR's session space becomes another one.
        public int Space { get; private set; }

        RoomStore Store => m_Store ??= new RoomStore(RoomStore.FolderFor(Application.persistentDataPath, Application.platform == RuntimePlatform.IPhonePlayer));

        public bool HasRoom => Store.HasRoom;
        public DateTime SavedAt => Store.SavedAt;
        public RoomState State => m_Recognition.State;
        public string MeshId => Store.MeshId;
        // Reads a file; not for the main thread.
        public byte[] ReadMesh(string id) => Store.ReadMesh(id);
        public byte[] ReadTidy(string id) => Store.ReadTidy(id);
        public void SaveTidy(string id, byte[] mesh) => Store.SaveTidy(id, mesh);
        public List<RoomGap> Gaps(string id) => Store.Gaps(id);
        public void SetGaps(string id, List<RoomGap> gaps) => Store.SetGaps(id, gaps);
        public void ChooseGap(string id, int index, GapChoice choice) => Try(() => Store.ChooseGap(id, index, choice));

        // Writes a scan as it was measured to the app's folder in the iPhone's Files app, as a 3D file. Gives the file's name, or null. It never leaves the phone by itself.
        public async Awaitable<string> SaveObj(string id, string name)
        {
            var folder = Path.Combine(Application.persistentDataPath, "Rooms");
            var file = ObjName(name);
            try
            {
                var store = Store;
                await Awaitable.BackgroundThreadAsync();
                var shape = RoomMesh.FromBytes(store.ReadMesh(id), id);
                if (shape != null)
                {
                    Directory.CreateDirectory(folder);
                    using var into = new StreamWriter(Path.Combine(folder, file));
                    shape.WriteObj(into);
                }
                await Awaitable.MainThreadAsync();
                Debug.Log(shape != null ? $"[Room] Saved {shape.Triangles.Length / 3} triangles as a 3D file" : "[Room] No shape to save as a 3D file");
                return shape != null ? file : null;
            }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Debug.LogWarning($"[Room] The 3D file couldn't be saved: {e.Message}");
                return null;
            }
        }

        // Public, for testing.
        public static string ObjName(string name)
        {
            foreach (var c in "/\\:*?\"<>|")
                name = name.Replace(c, '-');
            return $"{name.Trim()}.obj";
        }

        // Every scan there is, for My Room and RoomFinder.
        public IReadOnlyList<RoomStore.Info> Rooms => Store.Rooms;
        public bool HasShapes
        {
            get
            {
                foreach (var room in Store.Rooms)
                {
                    if (room.hasMesh)
                        return true;
                }
                return false;
            }
        }
        public string Name => Store.Current?.name ?? "";
        public string Id => Store.Id;
        public void Rename(string id) => Try(() => Store.Rename(id));

        // The room's shape was seen to be here, in AR's session space.
        public void Found(string id, Pose inSession)
        {
            var known = State == RoomState.Recognized && Id == id;
            Try(() => Store.Select(id));
            if (Id != id)
                return;
            InSession = inSession;
            m_KnownFor = 0f;
            m_Recognition.Know();
            Debug.Log($"[Room] Found the user in {Name} by its shape");
            if (!known)
                Say($"This is {Name}");
        }

        public void Moved(Pose inSession) => InSession = inSession;

        // RoomFinder's last comparison with what LiDAR sees: how much of that fits the scan, how far off it was in meters, and when, on Time.unscaledTime's clock.
        public (float share, float off, float at) LastCheck { get; private set; } = (0f, 0f, float.NegativeInfinity);
        public void Checked(float share, float off) => LastCheck = (share, off, Time.unscaledTime);

        // Looks for the room again, for when it doesn't line up. By its shape, which needs no restart of AR.
        public void LookAgain()
        {
            if (State == RoomState.Looking)
                return;
            m_Recognition.Stop();
            m_KnownFor = 0f;
        }

        // Until when the user is waiting for the room to line up (LineUpNow), on Time.unscaledTime's clock.
        public float HurriesUntil { get; private set; } = float.NegativeInfinity;
        public bool Hurries => Time.unscaledTime < HurriesUntil;
        const float k_HurrySeconds = 12f;

        // The user asked for it, by Scan Room: the finder looks and compares as fast as it can (RoomFinder), and the view goes to the room's place at once
        // rather than as the head's movement hides it (HeadPoseFusion).
        public void LineUpNow()
        {
            HurriesUntil = Time.unscaledTime + k_HurrySeconds;
            m_Fusion.HurryBack(k_HurrySeconds);
            Debug.Log($"[Room] Lining up now, as asked: {State}");
        }

        // The same while the app starts and nothing of the view shows yet (StartCover): the sooner the room is found, the sooner it does.
        public void HurryWhileCovered(bool covered, float most) => HurriesUntil = covered ? Time.unscaledTime + most : float.NegativeInfinity;

        // The room's axes in the world. Going back by the room (HeadPoseFusion) the view is what's moved, so this keeps still.
        public Pose InWorld => m_Fusion.TryGetRoomPlace(out var room) ? room : InSession.GetTransformedBy(m_Fusion.SessionToWorld);

        // Whether the room is recognized and the view has settled on it, so places in it can be used.
        public bool IsKnown => State == RoomState.Recognized && m_KnownFor >= (Hurries ? k_HurrySettleSeconds : k_SettleSeconds) && m_Fusion.IsArTracking;

        // The same, and what LiDAR sees right now fits the scan there: sure enough to put a locked window back by.
        const float k_CheckedSeconds = 3f;
        public bool IsSure => IsKnown && LastCheck.share >= RoomFix.k_FitsToJump && Time.unscaledTime - LastCheck.at < k_CheckedSeconds;

        // A scan is under way: the room isn't looked for.
        public bool IsScanning { get; private set; }

        // The level surfaces LiDAR has seen since the scan began (RoomFinder).
        public RoomLevels Levels { get; } = new();

        // For the Room settings page.
        public string Summary => !HasRoom ? "None. Scan it from the phone's gear menu" : State switch
        {
            RoomState.Looking => "Looking for it",
            RoomState.Recognized => $"In {Name}",
            RoomState.NotRecognized => "Not recognized here",
            _ => $"Saved {SavedAt.ToLocalTime():d MMM}",
        };

#if UNITY_IOS || UNITY_EDITOR
        ARKitSessionSubsystem ArKit => m_Session != null ? m_Session.subsystem as ARKitSessionSubsystem : null;

        public bool IsSupported => Application.platform == RuntimePlatform.IPhonePlayer && ARKitSessionSubsystem.worldMapSupported;

        public RoomMapping Mapping => ArKit is { running: true } arKit ? (RoomMapping)(int)arKit.worldMappingStatus : RoomMapping.None;

        void GiveMap(ARWorldMap map)
        {
            ArKit?.ApplyWorldMap(map);
            m_MapGiven = map.valid;
        }

        void TakeMapAway()
        {
            if (m_MapGiven)
                GiveMap(default);
        }

        float GiveUpSeconds => HasShapes ? RoomRecognition.k_GiveUpSoonSeconds : RoomRecognition.k_GiveUpSeconds;

        async void Load()
        {
            var start = m_Start;
            m_Recognition.Look(GiveUpSeconds);
            var began = Time.realtimeSinceStartup;
            var map = default(ARWorldMap);
            try
            {
                await Awaitable.BackgroundThreadAsync();
                var bytes = Store.ReadMap();
                var read = false;
                if (bytes != null)
                {
                    using var native = new NativeArray<byte>(bytes, Allocator.Persistent);
                    read = ARWorldMap.TryDeserialize(native, out map);
                }
                await Awaitable.MainThreadAsync();
                if (this == null || start != m_Start || ArKit == null)
                    return;
                if (!read)
                {
                    m_Recognition.Stop();
                    Debug.LogWarning("[Room] The saved room's map can't be read");
                    Say("Your saved room can't be read. Scan it again.");
                    return;
                }
                GiveMap(map);
                m_Recognition.Look(GiveUpSeconds);
                Debug.Log($"[Room] Looking for the saved room; its map, {bytes.Length / 1e6f:F1} MB, took {Time.realtimeSinceStartup - began:F1} s to read");
            }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Debug.LogException(e);
                if (this != null && start == m_Start)
                    m_Recognition.Stop();
            }
            finally
            {
                if (map.valid)
                    map.Dispose();
            }
        }

        // Saves the room as ARKit knows it now, and its scanned shape, in place of any saved before. False if it couldn't, or
        // the scan was cancelled meanwhile, which leaves the old room as it was.
        public async Awaitable<bool> Save(RoomMesh scanned)
        {
            var arKit = ArKit;
            if (arKit == null || !IsScanning)
                return false;
            var start = m_Start;
            var map = default(ARWorldMap);
            try
            {
                using (var request = arKit.GetARWorldMapAsync())
                {
                    var until = Time.realtimeSinceStartup + k_MapRequestSeconds;
                    while (!request.status.IsDone() && Time.realtimeSinceStartup < until)
                        await Awaitable.NextFrameAsync();
                    if (request.status != ARWorldMapRequestStatus.Success)
                    {
                        Debug.LogWarning($"[Room] ARKit gave no map: {request.status}");
                        return false;
                    }
                    map = request.GetWorldMap();
                }
                if (!IsScanning)
                    return false;
                // Only in a room it had recognized is it that one's new scan, and not another room.
                Pose? replaces = State == RoomState.Recognized ? InSession : null;
                var id = Guid.NewGuid().ToString("N");
                var levels = Levels.Copy();
                await Awaitable.BackgroundThreadAsync();
                byte[] bytes;
                using (var native = map.Serialize(Allocator.Persistent))
                    bytes = native.ToArray();
                var shape = scanned == null || scanned.IsEmpty ? null : scanned.Simplified();
                if (shape != null)
                {
                    shape = levels.AddTo(shape, out var added);
                    Debug.Log($"[Room] {added:F1} m2 of tables, seats and the like that the scan missed are added from what LiDAR saw");
                }
                Store.Save(id, bytes, shape?.ToBytes(id), replaces);
                await Awaitable.MainThreadAsync();
                HideFromBackups();
                Debug.Log($"[Room] Saved the room, {bytes.Length / 1e6f:F1} MB, and {(shape != null ? $"{shape.Triangles.Length / 3} triangles" : "no shape")}");
                if (this != null && start == m_Start)
                {
                    InSession = Pose.identity;
                    m_Recognition.Know();
                }
                return true;
            }
            catch (Exception e)
            {
                await Awaitable.MainThreadAsync();
                Debug.LogException(e);
                return false;
            }
            finally
            {
                if (map.valid)
                    map.Dispose();
            }
        }
#else
        public bool IsSupported => false;
        public RoomMapping Mapping => RoomMapping.None;
        void TakeMapAway() { }
        void Load() { }
        public async Awaitable<bool> Save(RoomMesh scanned)
        {
            await Awaitable.NextFrameAsync();
            return false;
        }
#endif

        void HideFromBackups()
        {
#if UNITY_IOS && !UNITY_EDITOR
            UnityEngine.iOS.Device.SetNoBackupFlag(Store.Folder);
#endif
        }

        void Update()
        {
            var sixDof = m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof && m_Session.subsystem is { running: true };
            if (sixDof != m_WasSixDof)
            {
                m_WasSixDof = sixDof;
                m_Start++;
                Space++;
                InSession = Pose.identity;
                m_Recognition.Stop();
                m_KnownFor = 0f;
                if (sixDof && !IsScanning && HasRoom && IsSupported)
                    Load();
            }
            if (m_Recognition.Update(Stability.IsTracking, Time.unscaledDeltaTime))
            {
                if (State == RoomState.Recognized)
                {
                    Debug.Log("[Room] Recognized the saved room");
                    InSession = Pose.identity;
                    Space++;
                    Say($"This is {Name}");
                }
                else
                {
                    StartAfresh();
                    Debug.Log($"[Room] Not recognized in time; tracking starts afresh");
                    Say(HasShapes ? "Look around slowly, so your room can be found by its shape"
                        : "Your saved room wasn't recognized, so tracking has started normally");
                }
            }
            WarnOfDark(sixDof);
            m_KnownFor = State == RoomState.Recognized && m_Fusion.IsArTracking ? m_KnownFor + Time.unscaledDeltaTime : 0f;
            if (m_Notice != null && M3Fade.IsShown(m_Notice) && Time.unscaledTime > m_NoticeUntil)
                M3Fade.Hide(m_Notice);
            // The user was put somewhere else in the world.
            if (m_Notice != null && m_Notice.activeSelf && m_NoticeRecentered != m_Fusion.RecenteredFrame)
                PutNotice();
        }

        // How long AR is lost in the dark before saying so, and before saying it again, in seconds.
        const float k_DarkSeconds = 2f;
        const float k_DarkAgainSeconds = 60f;
        float m_DarkFor;
        float m_NextDarkWarning;

        void WarnOfDark(bool sixDof)
        {
            var lost = sixDof && !IsScanning && !Stability.IsTracking && Stability.Reason == NotTrackingReason.InsufficientLight;
            m_DarkFor = lost ? m_DarkFor + Time.unscaledDeltaTime : 0f;
            if (m_DarkFor < k_DarkSeconds || Time.unscaledTime < m_NextDarkWarning)
                return;
            m_NextDarkWarning = Time.unscaledTime + k_DarkAgainSeconds;
            Say(VisionSettings.NightLight.On ? "It's too dark to keep your place. Look around slowly"
                : "It's too dark to keep your place. Turn on a lamp, or Night light in Settings, Room");
        }

        void StartAfresh()
        {
            TakeMapAway();
            m_Session.Reset();
            Space++;
            InSession = Pose.identity;
        }

        // In a room that's already recognized the scan adds to what's known. Otherwise ARKit stops looking for the old one.
        public void BeginScan()
        {
            IsScanning = true;
            Levels.Clear();
            if (State != RoomState.Looking)
                return;
            m_Start++;
            m_Recognition.Stop();
            StartAfresh();
        }

        public void EndScan() => IsScanning = false;

        public void Delete() => Delete(Id);

        public void Delete(string id)
        {
            var current = id == Id;
            try
            {
                Store.Delete(id);
                Debug.Log("[Room] Deleted a saved room");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            if (!current)
                return;
            var looking = State == RoomState.Looking;
            m_Start++;
            m_Recognition.Stop();
            // Tracking goes on as it is, unless it's waiting for the room.
            if (looking)
                StartAfresh();
        }

        // Where the user left a screen in this room, in the world, once the room is known.
        public bool TryGetScreen(string screen, out Pose world, out float size)
        {
            world = Pose.identity;
            size = 0f;
            if (!IsKnown || !Store.TryGetScreen(screen, out var saved))
                return false;
            world = new Pose(saved.position, saved.rotation).GetTransformedBy(InWorld);
            size = saved.size;
            return true;
        }

        public void KeepScreen(string screen, Pose world, float size = 0f)
        {
            if (!IsKnown)
                return;
            var inRoom = InRoom(world, InWorld);
            Try(() => Store.SetScreen(new RoomScreen { name = screen, position = inRoom.position, rotation = inRoom.rotation, size = size }));
        }

        public void ForgetScreen(string screen)
        {
            if (IsKnown)
                Try(() => Store.ForgetScreen(screen));
        }

        // Public, for testing.
        public static Pose InRoom(Pose world, Pose roomToWorld)
        {
            var back = Quaternion.Inverse(roomToWorld.rotation);
            return new Pose(back * (world.position - roomToWorld.position), back * world.rotation);
        }

        static void Try(Action write)
        {
            try
            {
                write();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Room] Couldn't keep a screen's place: {e.Message}");
            }
        }

        // How far over the height of the eyes the line Say shows is, in degrees: about level, unless something's there (DemoManager).
        public float NoticePitch { get; set; } = k_NoticePitch;
        public const float k_NoticePitch = 2f;
        public const float k_NoticeDistance = 1.15f;
        int m_NoticeRecentered;

        // Ahead of a head that looks along yaw, upright, however far up or down it looks. Public, for testing.
        public static Pose NoticeAt(Vector3 head, float yaw, float pitch)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var up = Mathf.Tan(pitch * Mathf.Deg2Rad) * k_NoticeDistance;
            return new Pose(head + turn * new Vector3(0f, up, k_NoticeDistance), turn);
        }

        void PutNotice()
        {
            m_NoticeRecentered = m_Fusion.RecenteredFrame;
            var head = m_Fusion.transform;
            var ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            var yaw = ahead.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(ahead).eulerAngles.y : 0f;
            var at = NoticeAt(head.position, yaw, NoticePitch);
            m_Notice.transform.SetPositionAndRotation(at.position, at.rotation);
        }

        // It stays where the user sees it while the view moves to meet the floor or the room, which is just when it's shown.
        void OnShifted(Pose by)
        {
            if (m_Notice != null && m_Notice.activeSelf)
                m_Notice.transform.SetPositionAndRotation(by.rotation * m_Notice.transform.position + by.position, by.rotation * m_Notice.transform.rotation);
        }

        void OnEnable() => m_Fusion.Shifted += OnShifted;

        void OnDisable() => m_Fusion.Shifted -= OnShifted;

        // A line in front of the user for a few seconds. It stays in the room as the head turns, like every panel.
        public void Say(string message)
        {
            var size = new Vector2(420f, 48f);
            if (m_Notice == null)
            {
                var canvas = M3.Canvas("Room Notice", transform, size, k_NoticeDistance, M3Theme.InverseSurface, M3Theme.k_ShapeSmall);
                m_NoticeText = M3.Text("Message", canvas, "", M3Theme.Type.BodyMedium, Vector2.zero, size - new Vector2(24f, 4f), M3Theme.InverseOnSurface);
                m_Notice = canvas.gameObject;
                m_Notice.SetActive(false);
            }
            m_NoticeText.text = message;
            m_NoticeUntil = Time.unscaledTime + k_NoticeSeconds;
            PutNotice();
            M3Fade.Show(m_Notice);
        }
    }
}
