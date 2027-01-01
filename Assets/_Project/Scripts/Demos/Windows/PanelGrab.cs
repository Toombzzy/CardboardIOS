using CardboardXR.Hands;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CardboardXR.Demos
{
    // Lets a pinch carry a panel: look at a part of it that isn't a button, pinch and move. In 6DoF it goes with
    // the hand; in 3DoF, where only the pinch itself is seen, with the gaze. It stays where it's let go.
    //   It watches for the pinch rather than taking its events: a panel that handled presses would take them from
    // the controls on it that only handle clicks, such as sliders. It runs right after HandInteractorRig, so it
    // sees the gaze that PinchRouter went by. WorldUi.Panel adds one to every panel.
    //   In 6DoF it also keeps the panel pinned to the room. The world itself is held to the room, by an anchor,
    // and eased back after AR jumps (RoomReturn), so a panel left alone in the world stays at its real spot.
    // Recentering turns the world around the user, so then the panel is put in front of them again, as it first
    // was, and stays there.
    //   Locked, with the circle over its corner (WindowBadge), it stays at its spot in the room whatever happens, recentering too.
    [DefaultExecutionOrder(-105)]
    public class PanelGrab : MonoBehaviour
    {
        PinchSensor m_Sensor;
        bool m_WasPinching;
        Vector3 m_Start;
        Quaternion m_StartRotation;
        bool m_Carried;

        public PanelPlace Place { get; } = new();

        // How it was put in front of the head, from the head and its heading, and the recentering it's good for.
        Pose m_InFront;
        bool m_WasPutInFront;
        int m_RecenteredFrame;

        // Whether it has been put back where it was left in the saved room (SavedRoom): once, as it opens, and never after the
        // user has moved it. A room that's recognized later leaves it where it is, or it would jump while it's being used.
        bool m_IsInRoom;
        float m_OpenedAt = float.NaN;
        const float k_ReturnSeconds = 1f;
        // How far off facing the user, and from where they look, the place it was left in may be, in degrees: from elsewhere in the
        // room it would open crooked, or out of sight.
        const float k_MostCrooked = 20f;
        const float k_MostAside = 50f;
        const float k_Nearest = 0.6f;
        const float k_Farthest = 3.5f;

        // Whether it's where the user put it, now or in the saved room, so nothing else should move it (DemoManager.Arrange).
        public bool IsKept => m_Kept || IsLocked;
        bool m_Kept;

        public bool IsLocked => Place.IsLocked;

        // Where it's locked in AR's own space, which recentering doesn't turn, and which of those spaces that was (HeadPoseFusion.Spaces).
        Pose m_InSession;
        int m_Space = -1;

        // The same in the scanned room's axes, and which room, for when AR has been off and on: its own space is another one then, but the room is the same. The window waits in
        // front of the user meanwhile, and goes back once the room is surely known, unless that takes so long, in seconds, that they'll have settled for where it is.
        Pose m_InScan;
        string m_Scan = "";
        float m_WaitsUntil = float.NegativeInfinity;
        const float k_WaitSeconds = 20f;

        public void Lock(bool locked)
        {
            var core = CoreServices.Instance;
            if (!PlacedByOwner)
                Place.Put(core != null ? core.Head.position : Vector3.zero, transform.position, Place.Facing);
            Place.Lock(locked, core != null ? core.Head.position : Vector3.zero);
            m_Scan = "";
            m_WaitsUntil = float.NegativeInfinity;
            // Unlocked, it's still where the user wants it.
            m_Kept |= !PlacedByOwner;
            Debug.Log($"[Demos] {name} {(locked ? "locked where it is" : "unlocked")}");
        }

        // Public, for testing.
        public static Pose InSession(Pose world, Pose sessionToWorld)
        {
            var back = Quaternion.Inverse(sessionToWorld.rotation);
            return new Pose(back * (world.position - sessionToWorld.position), back * world.rotation);
        }

        // Carried, pulled larger or smaller, or moved up or down.
        public bool IsHeld => Place.IsHeld || Corner != null && Corner.IsHeld || Lift != null && Lift.IsHeld;

        // What makes the window larger, if it can be.
        public WindowCorner Corner { get; set; }

        // What moves it straight up or down, if it can be.
        public WindowLift Lift { get; set; }

        // Whether only its bar moves it, as when a pinch on the window itself is for the app (PaintDemo).
        public bool OnlyByBar { get; set; }

        // Whether something else puts the panel at Place, rather than this moving it.
        public bool PlacedByOwner { get; set; }

        // Remembers where the panel is now as in front of the head, for after recentering.
        public void PutInFront(Transform head)
        {
            m_InFront = FromHead(new Pose(transform.position, transform.rotation), head.position, PanelPlace.HeadYaw(head, 0f));
            m_WasPutInFront = true;
            if (float.IsNaN(m_OpenedAt))
                m_OpenedAt = Time.unscaledTime;
            m_Kept = false;
            m_RecenteredFrame = CoreServices.Instance != null ? CoreServices.Instance.Fusion.RecenteredFrame : 0;
        }

        // It's back where the user had put it.
        public void Keep() => m_Kept = true;

        // A pose in the world from one relative to a head and its heading, and back. Public, for testing.
        public static Pose FromHead(Pose world, Vector3 head, float yaw)
        {
            var turn = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f));
            return new Pose(turn * (world.position - head), turn * world.rotation);
        }

        public static Pose ToWorld(Pose fromHead, Vector3 head, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            return new Pose(head + turn * fromHead.position, turn * fromHead.rotation);
        }

        void FollowRecentering(CoreServices core, bool sixDof)
        {
            var recentered = core.Fusion.RecenteredFrame;
            if (PlacedByOwner || !m_WasPutInFront || recentered == m_RecenteredFrame)
                return;
            m_RecenteredFrame = recentered;
            if (!sixDof)
                return;
            // Unless it was locked in 3DoF, or AR has started over since: then nobody knows where that was.
            if (IsLocked && m_Space == core.Fusion.Spaces && !core.Demos.IsFull(gameObject.scene))
            {
                var there = m_InSession.GetTransformedBy(core.Fusion.SessionToWorld);
                transform.SetPositionAndRotation(there.position, there.rotation);
                Place.Put(core.Head.position, there.position, Place.Facing);
                return;
            }
            // The user asked for it in front, so that's where it belongs now.
            if (!IsLocked && core.Room != null && core.Room.IsKnown)
            {
                core.Room.ForgetScreen(name);
                m_IsInRoom = true;
            }
            if (IsLocked && m_Scan.Length > 0)
                m_WaitsUntil = Time.unscaledTime + k_WaitSeconds;
            var pose = ToWorld(m_InFront, core.Head.position, PanelPlace.HeadYaw(core.Head, 0f));
            Place.LetGo(core.Head.position);
            m_Kept = false;
            Stability.Report(StabilityEvent.ScreenMoved, Vector3.Distance(transform.position, pose.position), $"{name} put in front by recentering");
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // Every frame, as AR corrects its own space while the panel stays where it is in the room. Full screen isn't where it belongs.
        void RememberPlace(CoreServices core, bool sixDof)
        {
            if (!IsLocked || PlacedByOwner || !sixDof || core.Fusion.IsRecentering || core.Demos != null && core.Demos.IsFull(gameObject.scene))
                return;
            if (core.Room != null && core.Room.IsSure)
            {
                if (Time.unscaledTime < m_WaitsUntil && core.Room.Id == m_Scan)
                {
                    var there = m_InScan.GetTransformedBy(core.Room.InWorld);
                    Stability.Report(StabilityEvent.ScreenMoved, Vector3.Distance(transform.position, there.position), $"{name}, which is locked, put back at its spot in the room");
                    transform.SetPositionAndRotation(there.position, there.rotation);
                    Place.Put(core.Head.position, there.position, Place.Facing);
                    Place.Lock(true, core.Head.position);
                }
                m_WaitsUntil = float.NegativeInfinity;
                m_Scan = core.Room.Id;
                m_InScan = InSession(new Pose(transform.position, transform.rotation), core.Room.InWorld);
            }
            m_InSession = InSession(new Pose(transform.position, transform.rotation), core.Fusion.SessionToWorld);
            m_Space = core.Fusion.Spaces;
        }

        void ReturnToRoom(CoreServices core)
        {
            if (m_IsInRoom || IsLocked || PlacedByOwner || core.Room == null || float.IsNaN(m_OpenedAt))
                return;
            if (Time.unscaledTime - m_OpenedAt > k_ReturnSeconds)
            {
                m_IsInRoom = true;
                return;
            }
            if (!core.Room.IsKnown)
                return;
            m_IsInRoom = true;
            if (!core.Room.TryGetScreen(name, out var pose, out _) || !FacesUser(pose, core.Head.position, PanelPlace.HeadYaw(core.Head, 0f)))
                return;
            m_Kept = true;
            Stability.Report(StabilityEvent.ScreenMoved, Vector3.Distance(transform.position, pose.position), $"{name} put back in the saved room");
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // Whether a panel there would face someone at head who looks along yaw, and be in front of them. Public, for testing.
        public static bool FacesUser(Pose panel, Vector3 head, float yaw)
        {
            var to = panel.position - head;
            to.y = 0f;
            var way = panel.rotation * Vector3.forward;
            way.y = 0f;
            return to.magnitude is > k_Nearest and < k_Farthest && Vector3.Angle(way, to) < k_MostCrooked &&
                   Vector3.Angle(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, to) < k_MostAside;
        }

        // A pinch already under way when it's shown isn't for it.
        void OnEnable() => m_WasPinching = true;

        void OnDisable()
        {
            if (CoreServices.Instance != null)
                Place.LetGo(CoreServices.Instance.Head.position);
        }

        void Update()
        {
            var core = CoreServices.Instance;
            if (core == null)
                return;
            var sixDof = core.Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof;
            FollowRecentering(core, sixDof);
            RememberPlace(core, sixDof);
            ReturnToRoom(core);
            var pinching = IsPinching(core, sixDof);
            var began = pinching && !m_WasPinching;
            m_WasPinching = pinching;
            var head = core.Head;
            if (Corner != null && Resize(core, sixDof, began, pinching))
                return;
            if (Lift != null && Raise(core, began, pinching))
                return;
            if (began && CanGrab(core))
            {
                if (!PlacedByOwner)
                    Place.Put(head.position, transform.position, 0f);
                m_Start = transform.position;
                m_StartRotation = transform.rotation;
                m_Carried = false;
                m_IsInRoom = true;
                Place.Grab(head.position, Hand(core, sixDof));
            }
            if (!Place.IsHeld)
                return;
            if (!pinching)
            {
                Place.LetGo(head.position);
                if (m_Carried && !PlacedByOwner && core.Room != null)
                    core.Room.KeepScreen(name, new Pose(transform.position, transform.rotation));
                if (m_Carried)
                    Stability.Report(StabilityEvent.ScreenMoved, Vector3.Distance(m_Start, transform.position), $"{name} carried with a pinch");
                return;
            }
            Place.Carry(head.position, Hand(core, sixDof), Time.unscaledDeltaTime);
            m_Carried |= Place.IsCarried;
            m_Kept |= Place.IsCarried;
            if (Place.IsCarried && !PlacedByOwner)
                transform.SetPositionAndRotation(Place.Point, Quaternion.Euler(0f, Place.Facing, 0f) * m_StartRotation);
        }

        // Whether the pinch is for the window's size.
        bool Resize(CoreServices core, bool sixDof, bool began, bool pinching)
        {
            if (began && !IsLocked && !PlacedByOwner && core.Gaze.PinchTarget == Corner.gameObject)
            {
                m_IsInRoom = true;
                Corner.Begin(core.Head.position, Hand(core, sixDof));
            }
            if (!Corner.IsHeld)
                return false;
            if (pinching)
                Corner.Pull(core.Head.position, Hand(core, sixDof), Time.unscaledDeltaTime);
            else if (Corner.LetGo())
                // Where it is now is where the user wants it.
                m_Kept = true;
            return true;
        }

        // Whether the pinch is for the arrows over it.
        bool Raise(CoreServices core, bool began, bool pinching)
        {
            var way = began && !IsLocked && !PlacedByOwner ? WindowLift.WayOf(core.Gaze.PinchTarget) : 0;
            if (way != 0 && core.Gaze.PinchTarget.transform.IsChildOf(Lift.transform))
            {
                m_IsInRoom = true;
                m_Start = transform.position;
                Lift.Begin(way);
            }
            if (!Lift.IsHeld)
                return false;
            var by = pinching ? Lift.Pull(Time.unscaledDeltaTime) : Lift.LetGo();
            transform.position = Raised(transform.position, by, core.Head.position.y);
            if (pinching)
                return true;
            m_Kept = true;
            if (core.Room != null)
                core.Room.KeepScreen(name, new Pose(transform.position, transform.rotation));
            Stability.Report(StabilityEvent.ScreenMoved, Vector3.Distance(m_Start, transform.position), $"{name} moved up or down with its arrows");
            return true;
        }

        // Only its height changes, and never to farther from the eyes' than a carried one goes. Public, for testing.
        public static Vector3 Raised(Vector3 at, float by, float eyes)
        {
            var to = Mathf.Clamp(at.y + by, eyes - PanelPlace.k_MaxHeight, eyes + PanelPlace.k_MaxHeight);
            // One that's already beyond that, as the user has sat down since, isn't pulled back.
            at.y = by > 0f ? Mathf.Max(at.y, to) : Mathf.Min(at.y, to);
            return at;
        }

        bool IsPinching(CoreServices core, bool sixDof)
        {
            if (sixDof)
                return core.HandRig != null && core.HandRig.isActiveAndEnabled && core.HandRig.IsPinching;
            if (m_Sensor == null && core.PinchInput != null)
                m_Sensor = core.PinchInput.GetComponent<PinchSensor>();
            return m_Sensor != null && m_Sensor.isActiveAndEnabled && m_Sensor.IsPinched;
        }

        bool CanGrab(CoreServices core)
        {
            if (IsLocked || MenuScroll.IsOn(core.Gaze.PinchTarget) || WindowCorner.IsOn(core.Gaze.PinchTarget) || WindowLift.WayOf(core.Gaze.PinchTarget) != 0)
                return false;
            var target = core.Gaze.PinchTarget;
            var byBar = BarGrip.IsOn(target);
            if (OnlyByBar && !byBar)
                return false;
            // While the settings panel is open, only it takes pinches, but for a window's bar, which is for nothing else.
            if (core.Settings != null && core.Settings.IsOpen && !PlacedByOwner && !byBar)
                return false;
            if (!byBar && core.HandRig != null && core.HandRig.HasGrabTarget)
                return false;
            return IsEmptyPart(target, transform);
        }

        // Whether target is on the panel and does nothing itself. Public, for testing.
        public static bool IsEmptyPart(GameObject target, Transform panel) =>
            target != null && target.transform.IsChildOf(panel) && !PinchRouter.IsButton(target) &&
            ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) == null;

        // From the head: the fingertips, or half a meter along the gaze.
        static Vector3 Hand(CoreServices core, bool sixDof) => sixDof
            ? core.HandTracker.PinchPoint - core.Head.position
            : core.Head.forward * 0.5f;
    }
}
