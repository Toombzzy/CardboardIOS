using CardboardXR.Tracking;
using UnityEngine;
using CardboardXR.UI;

namespace CardboardXR.Stereo
{
    // Drives the head in one of two modes. 3DoF: GyroHeadTracker's rotation alone, with ARCore off
    // and the display at up to 120 Hz. 6DoF: ARCore adds position; Android caps the display at 60 Hz
    // while the camera runs. The rotation still comes from the head tracker's 400 Hz sensor fusion.
    // ARCore's 30 Hz camera poses only correct its heading (YawAligner) and fix the position.
    // PositionFilter integrates the accelerometer between those fixes, which are 45-100 ms old when
    // they arrive, and predicts ahead to the display.
    //
    // ARCore misbehaves in poor light or with few features. It loses tracking, or keeps "tracking"
    // while its position slides or jumps, or turns its whole space when it relocalizes. In each case
    // the view holds or carries on from where it is, never jumping: ARCore's positions are offset to
    // meet the eyes and the filter restarts there at rest ("re-anchoring"). A position estimate that
    // runs away faster than anyone moves in a room is re-anchored too. While the motion sensors say the
    // head is still, the view is held where it is, whatever ARCore's position does (StillHold). What all this
    // leaves the view off by is put right later, by an anchor in the room, a little at a time while the head
    // moves (RoomReturn). The "dof" launch option (3 or
    // 6) picks the starting mode.
    //   All of that moves the world over the real room, and on the iPhone it was what made windows slide as the head moved: real movement
    // held back while "still" was put right later. ARKit doesn't need it. There the world is locked to ARKit's space (IsLocked): nothing moves the one over the other but
    // recentering, meeting the floor, and an anchor that's plainly off after ARKit changed its mind, which is put right at once. If ARKit
    // corrects where the head is, the view goes along, with the windows and the room in the camera's picture together.
    [DefaultExecutionOrder(-90)]
    public class HeadPoseFusion : MonoBehaviour
    {
        public enum Mode
        {
            ThreeDof,
            SixDof,
        }

        const float k_StatsIntervalSeconds = 5f;
        // Longer than this without a new ARCore pose counts as lost tracking.
        const long k_TrackingTimeoutNs = 300_000_000;
        // This many rejected fixes in a row means ARCore's position jumped or slid away for good.
        const int k_RejectionsToReanchor = 10;
        // A rotation pair further than this from the heading-corrected one is treated as mismatched.
        const float k_MaxPairErrorDegrees = 10f;
        // This many mismatched pairs in a row means ARCore's space turned; accelerations stop until
        // the rotations agree again.
        const int k_MismatchesToCoast = 3;
        // Faster than this, in m/s, the position estimate has run away.
        const float k_MaxSpeed = 3f;
        // A re-anchor after rejections keeps a bias smaller than this, in m/s^2.
        const double k_TrustedBias = 0.3;
        // A frame longer than this, in seconds, is a hitch: AR poses couldn't be read meanwhile, which
        // isn't AR losing track.
        const float k_HitchSeconds = 0.15f;
        // Each AR fix corrects the position. The correction is spread over about this long, in seconds, not
        // shown as a step; one larger than k_MaxEase meters isn't a correction.
        const float k_EaseSeconds = 0.06f;
        const float k_MaxEase = 0.1f;
        // How fast the world rises or falls to meet the floor when it's first detected. After that it only
        // moves as fast as the head's own movement hides (HiddenCorrection): when ARCore jumped up or down, the
        // whole view once glided after it.
        const float k_FloorEaseMetersPerSecond = 0.5f;
        const float k_FloorMet = 0.005f;
        // While the head is still, following ARCore's heading may turn the view at most this fast, in degrees
        // a second: enough for the gyroscope's drift.
        const float k_StillTurnDegreesPerSecond = 0.2f;
        // With the world locked to AR's space: a jump this far, in meters or degrees, is another space altogether, as after a
        // restart, and the view carries on from where it was after all.
        const float k_OtherSpace = 1.5f;
        const float k_OtherSpaceDegrees = 30f;
        // A jump this far in one go, while nothing was missed, is AR changing its mind and not the head moving, and the view and the windows stay. In a scanned room the scan says
        // within a second which it was (RoomFinder), and only if AR was right after all do they move. Going along with it once took every window, locked ones too, as much as a
        // meter and a half across the room. The head can only have gone so much farther for each second nobody saw it.
        const float k_FarJump = 0.2f;
        const float k_UnseenSpeed = 0.5f;
        // The same for its heading, which the gyroscope goes on following while AR is lost: it drifts a little, in degrees, and a second. At two meters a turn of 28 degrees,
        // which a log had, is a window a meter away from where it was.
        const float k_FarTurn = 8f;
        const float k_UnseenTurn = 0.5f;
        // How far off the room has to be to move the world back, and how fast that then goes, in meters and degrees, and a second.
        const float k_LockedNear = 0.05f;
        const float k_LockedNearDegrees = 2f;
        const float k_LockedReturnSpeed = 0.5f;
        const float k_LockedTurnSpeed = 20f;
        // Only when it's farther off than this does the user see it go back at once. Less is left to the head's own movement to hide: it came again
        // and again, a few centimeters at a time, and each looked like the room jumping.
        const float k_FarOff = 0.3f;
        const float k_FarOffDegrees = 10f;
        // The floor's height gets better by a few centimeters as AR sees more of it. Only this much is worth moving the room for.
        const float k_FloorWrong = 0.1f;

        [SerializeField] GyroHeadTracker m_Tracker;
        [SerializeField] ArPoseSource m_ArPose;
        [SerializeField] Mode m_Mode = Mode.ThreeDof;
        [Tooltip("How long the eyes take to move onto the camera, or back, when EyesAtCamera changes.")]
        [SerializeField] float m_EyeShiftSeconds = 0.5f;
        [Tooltip("The virtual floor's height in world space. In 6DoF a detected real floor is lined up with it.")]
        [SerializeField] float m_VirtualFloorHeight = -1.6f;

        readonly PositionFilter m_Filter = new();
        readonly YawAligner m_Yaw = new();
        readonly StillnessDetector m_Stillness = new();
        readonly StillHold m_Hold = new();
        // Steadies the neck, not the eyes, which a turn of the head swings: that swing has to show at once.
        readonly SteadyPoint m_Steady = new();
        static readonly Vector3 k_NeckToEyes = new(0f, 0.075f, 0.08f);
        // The tracker's rotation last frame, and how fast the head turns, in radians a second.
        Quaternion m_LastTracked = Quaternion.identity;
        long m_LastTrackedNs;
        float m_Turn;
        // The heading correction the view last had.
        Quaternion m_ShownCorrection = Quaternion.identity;
        long m_ShownCorrectionNs;
        bool m_HasShownCorrection;
        bool m_HasMetFloor;
        // The heading has been worked out since 6DoF began: the first time only says where AR started.
        bool m_HasAligned;
        // The way back to the right place, the anchor that shows it, and the height without a floor.
        readonly RoomReturn m_Return = IsLocked ? new RoomReturn(k_LockedNear, k_LockedNearDegrees) : new RoomReturn();
        Pose m_RoomAnchor;
        bool m_HasRoomAnchor;
        bool m_IsRoomScan;
        Vector3 m_SpotInRoom;
        bool m_RoomAnchorTracked;
        bool m_WasReturning;
        // When AR last found its place again after losing it, and how long after that going back by the scanned room is quicker, in seconds.
        float m_FoundAt = float.NegativeInfinity;
        const float k_JustFoundSeconds = 15f;
        bool m_RoomIsRight;
        float m_LastReturnTime;
        float m_HeightWithoutFloor;
        // Learns the gyroscope bias behind the heading drift; kept across modes, since it applies in
        // 3DoF too.
        readonly GyroDriftEstimator m_Drift = new();
        long m_LastArTimestampNs;
        long m_LastArArrivalNs;
        // Camera timestamps on the tracker's clock; ARKit's and the tracker's differ on iOS.
        readonly CameraClock m_CameraClock = new();
        bool m_Tracking;
        // Added to ARCore positions so the view continues from where it was, not where ARCore jumped.
        Vector3 m_ArOffset;
        Vector3 m_LastEyes;
        // How far the eyes have moved onto the camera, from 0 to 1.
        float m_EyesAtCameraAmount;
        // ViewFrom, on the way there, and how fast that goes, in m/s.
        Vector3 m_ViewFrom;
        const float k_ViewShiftSpeed = 0.2f;
        // The heading correction in use while YawAligner starts over.
        Quaternion m_HeldCorrection = Quaternion.identity;
        // Since when it has been, and the longest frame, in seconds, whose turns the gyroscope's samples still cover.
        float m_LostAt;
        const float k_GyroscopeKeeps = 1f;
        // The full rotation from the tracker's space to ARCore's at the latest consistent pose, for
        // accelerations. It includes the tilt the two disagree on, which would leak gravity in.
        Quaternion m_AccelerationCorrection = Quaternion.identity;
        bool m_HasAccelerationCorrection;
        Quaternion m_RecenterRotation = Quaternion.identity;
        Vector3 m_RecenterPivot;
        bool m_RecenterPending;
        // Raises or lowers the world so the detected floor meets the virtual one.
        bool m_HasFloor;
        float m_FloorHeight;
        float m_HeightOffset;
        float m_LastHeightTime;
        // What's left of the corrections, and when it last faded.
        Vector3 m_Ease;
        float m_LastEaseTime;
        int m_LastHitchFrame;
        int m_Hitches;
        int m_ConsecutiveRejections;
        int m_ConsecutiveMismatches;
        // The "imuPosition" launch option (0) leaves the accelerometer out, for comparison.
        bool m_UseAccelerometer = true;

        // Statistics for the [Pose] log.
        int m_ArSamples;
        int m_UnmatchedSamples;
        int m_MismatchedPairs;
        int m_Reanchors;
        // Every re-anchoring since the start, not just this log interval's.
        int m_Anchors;
        // One has happened since 6DoF began: the first only says where AR started.
        bool m_HasAnchored;
        int m_AlignmentSamples;
        float m_AlignmentErrorSum;
        float m_TiltErrorSum;
        float m_StatsStart;

        public Mode CurrentMode => m_Mode;

        // Whether the world stays where it is in AR's own space, which takes AR as good as ARKit's.
#if UNITY_IOS && !UNITY_EDITOR
        public static readonly bool IsLocked = true;
#else
        public static readonly bool IsLocked = false;
#endif

        // Whether AR has got into another space, rather than put its place in the same one right. Public, for testing.
        public static bool IsOtherSpace(Vector3 jump, float turned) => jump.magnitude > k_OtherSpace || Mathf.Abs(turned) > k_OtherSpaceDegrees;

        // Whether a jump of AR's position, or a turn of its space, is more than the head can have moved, or the gyroscope drifted, in the seconds that nobody saw it: then the
        // windows stay where the user sees them. Public, for testing.
        public static bool IsDoubtful(Vector3 jump, float unseen) => jump.magnitude > k_FarJump + k_UnseenSpeed * unseen;
        public static bool IsDoubtfulTurn(float degrees, float unseen) => Mathf.Abs(degrees) > k_FarTurn + k_UnseenTurn * unseen;

        // Whether the floor is so far from where it was met that the world has to meet it again. Public, for testing.
        public static bool IsFloorWrong(float off) => Mathf.Abs(off) > k_FloorWrong;

        // Just before switching to a mode, while the old one still runs: what else uses the camera
        // (PinchSensor) must let go of it before the AR session starts.
        public event System.Action<Mode> ModeChanging;

        // The last frame when the view was turned and moved to face straight ahead, for panels to be put in front
        // of it again. In 3DoF the head has turned by the frame after.
        public int RecenteredFrame { get; private set; }

        // Whether it's about to be, so the world isn't settled yet.
        public bool IsRecentering => m_RecenterPending;

        // The view was moved in the world while the user stood still, to meet the floor or go back to its place in the room: what this did to
        // the world, as the user sees it. A panel that's there for the user, and not for the room, has to move along or it floats off.
        public event System.Action<Pose> Shifted;

        // AR's space was moved under the view, which stayed: from a place in it as it was to the same real place in it now. What's kept in it has to go along.
        public event System.Action<Pose> SpaceMoved;

        // AR has started over since, so where it says the head is and which way it faces have to be met anew.
        int m_Restarts;
        bool m_NewPlace;
        bool m_NewHeading;

        void NoticeRestart()
        {
            if (m_ArPose.Restarts == m_Restarts)
                return;
            m_Restarts = m_ArPose.Restarts;
            if (!m_HasAnchored)
                return;
            m_NewPlace = m_NewHeading = true;
            if (m_Tracking)
                LoseTracking();
            Debug.Log("[Pose] AR started over; the view stays where it is meanwhile");
        }

        // before: the session's place in the world until now.
        void TellSpaceMoved(Pose before)
        {
            var by = before.GetTransformedBy(RoomMatch.Inverse(SessionToWorld));
            if (m_IsRoomScan)
                m_RoomAnchor = m_RoomAnchor.GetTransformedBy(by);
            // An anchor of AR's own stays where AR has it, and going back by that would take the windows along after all, a few seconds later. It's right where it is now.
            else
                ForgetRoomAnchor();
            SpaceMoved?.Invoke(by);
        }

        // When AR last said where the head is, and the last frame long enough to miss something in, and how long that was.
        float m_SeenAt;
        float m_MissedAt = float.NegativeInfinity;
        float m_Missed;
        const float k_MissedSeconds = 1.5f;

        // For how long nobody has seen the head move: since AR was lost, or in a frame that took long.
        float Unseen(bool wasLost)
        {
            var now = Time.unscaledTime;
            return Mathf.Max(wasLost ? now - m_SeenAt : 0f, now - m_MissedAt < k_MissedSeconds ? m_Missed : 0f);
        }

        // From where AR's space was in the world to where it is, which moves what was seen in one place to be seen there still. Public, for testing.
        public static Pose ShiftFrom(Pose before, Pose after)
        {
            var turn = after.rotation * Quaternion.Inverse(before.rotation);
            return new Pose(after.position - turn * before.position, turn);
        }

        // Nothing of the view shows (StartCover), so whatever has to move can at once.
        public bool IsCovered { get; set; }

        // Whether the view is where it's going to stay: the eyes at their place, on the floor, and in the room.
        public bool IsArranged => IsArrangedButFloor && (m_Mode != Mode.SixDof || m_HasMetFloor);
        // The same whether or not a floor has been seen, which may take a look down.
        public bool IsArrangedButFloor => m_Mode != Mode.SixDof || !m_RecenterPending && m_EyesAtCameraAmount == (EyesAtCamera ? 1f : 0f) &&
            m_ViewFrom == ViewFrom && !m_Return.IsReturning;

        // Whether something that's off by this much, in meters and degrees, goes back where the user can see it. Public, for testing.
        public static bool GoesAtOnce(float way, float turn) => way > k_FarOff || Mathf.Abs(turn) > k_FarOffDegrees;

        // Goes up whenever the mode changes: a place in AR's session space from before then means nothing.
        public int Spaces { get; private set; }

        // Where the floor is in the world, and whether AR has found the real one there.
        public float VirtualFloorHeight => m_VirtualFloorHeight;
        public bool HasFloor => m_HasFloor;

        // When the pose was last worked out in 6DoF, on Time.realtimeSinceStartupAsDouble's clock.
        public double PoseTime { get; private set; }

        // Whether ARCore is tracking the phone in 6DoF right now.
        public bool IsArTracking => m_Mode == Mode.SixDof && m_Tracking;

        // Where ARCore's session space sits in the world, for placing what ARCore detects, such as
        // planes.
        public Pose SessionToWorld => new(
            m_RecenterRotation * (Offset - m_RecenterPivot) + Vector3.up * m_HeightOffset, m_RecenterRotation);

        // The eyes' position in ARCore's session space.
        public Vector3 EyesInSession => m_LastEyes - Offset;

        // What ARCore's positions are moved by to where the view is.
        Vector3 Offset => m_ArOffset + ToVector3(m_Hold.Offset);

        // Whether the view is being held because the head is still.
        public bool IsHeld => m_Mode == Mode.SixDof && m_Hold.IsHolding;

        // Puts the eyes at the AR camera instead of the viewer's eyes, for passthrough: the camera
        // image is then seen from where it was taken, so near things in it line up with the virtual
        // world. The eyes move there over m_EyeShiftSeconds.
        public bool EyesAtCamera { get; set; }

        // Where from the AR camera EyesAtCamera puts the eyes, in head axes: at it, or with the room's depth measured, where its image can be shown
        // from another place too, farther back (PassthroughController).
        public Vector3 ViewFrom { get; set; }

        // From the AR camera to the eyes, in head axes: as the view is drawn now, and as the user has set them.
        public Vector3 ShownCameraToEyes => CameraToEyes;
        public static Vector3 TrueCameraToEyes => VisionSettings.CameraToEyes;

        // The middle of the user's own eyes in the world, wherever the view is drawn from.
        public Vector3 TrueEyes => transform.position + transform.rotation * (TrueCameraToEyes - CameraToEyes);

        // A pose to take as-is instead of the fused one while AR tracks, or null: the AR camera's, for
        // the single phone view in passthrough, where the camera image should sit still on the screen
        // with virtual things locked to it, as in an ordinary AR app (PassthroughController). It has
        // the image's own delay, which doesn't matter in a hand-held view as it does in a viewer.
        public Transform FollowPose { get; set; }

        Vector3 CameraToEyes => Vector3.Lerp(TrueCameraToEyes, m_ViewFrom, m_EyesAtCameraAmount);

        // A detected real floor's height in ARCore's session space; the world eases to line it up
        // with the virtual floor.
        public void SetFloor(float sessionHeight)
        {
            m_HasFloor = true;
            m_FloorHeight = sessionHeight;
        }

        Quaternion Correction => m_Yaw.IsInitialized ? ToQuaternion(m_Yaw.Correction) : m_HeldCorrection;

        void OnEnable()
        {
            m_Tracker.LinearAccelerationSampled += OnLinearAcceleration;
            Application.onBeforeRender += UpdatePose;
            m_StatsStart = Time.unscaledTime;
            m_UseAccelerometer = LaunchOptions.GetInt("imuPosition", 1) != 0;
            var sixDof = LaunchOptions.GetInt("dof", m_Mode == Mode.SixDof ? 6 : 3) == 6;
            SetMode(sixDof ? Mode.SixDof : Mode.ThreeDof, force: true);
        }

        void OnDisable()
        {
            m_Tracker.LinearAccelerationSampled -= OnLinearAcceleration;
            Application.onBeforeRender -= UpdatePose;
        }

        public void SetMode(Mode mode) => SetMode(mode, force: false);

        void SetMode(Mode mode, bool force)
        {
            if (mode == m_Mode && !force)
                return;

            ModeChanging?.Invoke(mode);
            m_Mode = mode;
            Spaces++;
            var sixDof = mode == Mode.SixDof;
            m_ArPose.enabled = sixDof;
            m_Tracker.DrivesTransform = !sixDof;
            m_Filter.Reset();
            m_Yaw.Reset();
            m_Drift.Restart();
            m_HeldCorrection = Quaternion.identity;
            m_HasAccelerationCorrection = false;
            m_LastArTimestampNs = 0;
            m_CameraClock.Reset();
            m_Tracking = false;
            m_ConsecutiveRejections = 0;
            m_ConsecutiveMismatches = 0;
            m_ArOffset = Vector3.zero;
            m_LastEyes = Vector3.zero;
            m_Ease = Vector3.zero;
            m_HasAnchored = false;
            m_HasAligned = false;
            m_NewPlace = m_NewHeading = false;
            m_Stillness.Reset();
            m_Hold.Reset();
            m_Steady.Reset();
            m_LastTrackedNs = 0;
            m_Turn = 0f;
            m_HasShownCorrection = false;
            m_HasMetFloor = false;
            m_Return.Forget();
            m_WasReturning = false;
            m_HeightWithoutFloor = 0f;
            m_RecenterRotation = Quaternion.identity;
            m_RecenterPivot = Vector3.zero;
            m_RecenterPending = sixDof;
            m_HasFloor = false;
            m_HeightOffset = 0f;
            if (!sixDof)
            {
                transform.localPosition = Vector3.zero;
                m_Tracker.Recenter();
                RecenteredFrame = Time.frameCount;
            }

            Debug.Log(sixDof
                ? "[Pose] 6DoF: ARCore on. Android limits the display to 60 Hz while the camera runs."
                : "[Pose] 3DoF: ARCore off");
        }

        // Turns the current heading into straight ahead and puts the head over the origin, keeping
        // its height.
        public void Recenter()
        {
            Stability.Report(StabilityEvent.Recentered, 0f, "the view");
            if (m_Mode == Mode.ThreeDof)
            {
                m_Tracker.Recenter();
                RecenteredFrame = Time.frameCount;
            }
            else
                m_RecenterPending = true;
        }

        void Update()
        {
            UpdatePose();
            LogStats();
        }

        void UpdatePose()
        {
            // Reading the rotation also feeds the tracker's new samples, and their accelerations, in.
            if (m_Mode != Mode.SixDof || !m_Tracker.TryGetRotation(out var trackerRotation))
                return;

            var nowNs = m_Tracker.NowNs;
            PoseTime = Time.realtimeSinceStartupAsDouble;
            RideOutHitch(nowNs);
            MeasureTurn(trackerRotation, nowNs);
            var predictNs = nowNs + (long)(m_Tracker.PredictionSeconds * 1e9);
            var wasTracking = m_Tracking && m_Filter.IsInitialized;
            var expected = wasTracking ? ToVector3(m_Filter.PredictPosition(predictNs)) : Vector3.zero;
            var reanchors = m_Anchors;
            NoticeRestart();
            ConsumeArPose(nowNs);
            FadeEase();
            if (wasTracking && m_Tracking && m_Filter.IsInitialized && m_Anchors == reanchors)
                m_Ease = Vector3.ClampMagnitude(m_Ease + expected - ToVector3(m_Filter.PredictPosition(predictNs)), k_MaxEase);

            m_EyesAtCameraAmount = Mathf.MoveTowards(m_EyesAtCameraAmount, EyesAtCamera ? 1f : 0f,
                IsCovered ? 1f : Time.unscaledDeltaTime / Mathf.Max(0.01f, m_EyeShiftSeconds));
            m_ViewFrom = IsCovered ? ViewFrom : Vector3.MoveTowards(m_ViewFrom, ViewFrom, k_ViewShiftSpeed * Time.unscaledDeltaTime);
            HoldHeading(nowNs);
            var rotation = Correction * trackerRotation;
            var eyes = m_LastEyes;
            if (m_Tracking && m_Filter.IsInitialized)
            {
                var speed = (float)m_Filter.Velocity.Length;
                if (speed > k_MaxSpeed)
                {
                    // Nobody moves this fast in a room. Hold, and re-anchor at the next fix.
                    m_Reanchors++;
                    m_Tracking = false;
                    m_Filter.Reset();
                    Debug.Log($"[Pose] Position estimate ran away at {speed:F1} m/s; re-anchoring");
                    Stability.Report(StabilityEvent.Jump, 0f, $"the position estimate ran away at {speed:F1} m/s");
                }
                else
                {
                    var camera = ToVector3(m_Filter.PredictPosition(predictNs)) + m_Ease;
                    m_Hold.Update(nowNs, ToVector3d(camera), IsStill && !IsLocked);
                    var neck = camera + ToVector3(m_Hold.Offset) + rotation * (TrueCameraToEyes - k_NeckToEyes);
                    if (VisionSettings.SteadyStill.On)
                        neck = ToVector3(m_Steady.Update(nowNs, ToVector3d(neck)));
                    eyes = neck + rotation * (k_NeckToEyes + CameraToEyes - TrueCameraToEyes);
                    m_LastEyes = eyes;
                }
            }

            if (m_RecenterPending)
            {
                m_RecenterPending = false;
                m_RecenterRotation = Quaternion.Euler(0f, -rotation.eulerAngles.y, 0f);
                m_RecenterPivot = new Vector3(eyes.x, 0f, eyes.z);
                RecenteredFrame = Time.frameCount;
                m_Return.Accept(SessionToWorld);
            }

            var before = SessionToWorld;
            UpdateHeightOffset();
            ReturnToRoom();
            var after = SessionToWorld;
            if (Shifted != null && (before.position != after.position || before.rotation != after.rotation))
                Shifted(ShiftFrom(before, after));
            transform.SetPositionAndRotation(
                m_RecenterRotation * (eyes - m_RecenterPivot) + Vector3.up * m_HeightOffset, m_RecenterRotation * rotation);
            // Kept fused while AR has lost track, so the view doesn't freeze.
            if (FollowPose != null && IsArTracking)
                transform.SetPositionAndRotation(FollowPose.position, FollowPose.rotation);
        }

        // A hitch, as when an app opens, once counted as AR losing track: the heading then started over and
        // the room was re-anchored where the head had got to, a jolt for every one.
        void RideOutHitch(long nowNs)
        {
            if (Time.unscaledDeltaTime < k_HitchSeconds || m_LastHitchFrame == Time.frameCount)
                return;
            m_LastHitchFrame = Time.frameCount;
            m_Hitches++;
            m_LastArArrivalNs = nowNs;
            m_MissedAt = Time.unscaledTime;
            m_Missed = Time.unscaledDeltaTime;
        }

        // Whether the head is still, by the sensors, and the user wants the view held then.
        bool IsStill => VisionSettings.SteadyStill.On && m_Stillness.IsStill;

        // In radians. Quaternion.Angle calls anything under about 0.16 degrees 0, which at 60 frames a second is
        // a turn of 10 degrees a second.
        public static float AngleBetween(Quaternion a, Quaternion b)
        {
            var turn = Quaternion.Inverse(a) * b;
            return 2f * Mathf.Asin(Mathf.Min(1f, new Vector3(turn.x, turn.y, turn.z).magnitude));
        }

        void MeasureTurn(Quaternion tracked, long nowNs)
        {
            var seconds = (nowNs - m_LastTrackedNs) * 1e-9f;
            // Twice a frame, the second time with only a sample or two more.
            if (m_LastTrackedNs != 0 && seconds < 0.004f)
                return;
            if (m_LastTrackedNs != 0)
            {
                m_Turn = AngleBetween(m_LastTracked, tracked) / seconds;
                m_Stillness.AddTurn(nowNs, m_Turn);
            }
            m_LastTracked = tracked;
            m_LastTrackedNs = nowNs;
        }

        // A turn of ARCore's own space, too small to count as a jump, is followed over a few seconds, which
        // turned the view while the head was still. What's more than the gyroscope's drift would need is
        // taken out of the recentering instead.
        void HoldHeading(long nowNs)
        {
            var correction = Correction;
            if (m_HasShownCorrection && IsStill && !IsLocked)
            {
                var turned = Mathf.DeltaAngle(0f, (correction * Quaternion.Inverse(m_ShownCorrection)).eulerAngles.y);
                var most = k_StillTurnDegreesPerSecond * Mathf.Min((nowNs - m_ShownCorrectionNs) * 1e-9f, 0.1f);
                var over = turned - Mathf.Clamp(turned, -most, most);
                if (over != 0f)
                    TurnRecentering(Quaternion.Euler(0f, -over, 0f));
            }
            m_ShownCorrection = correction;
            m_ShownCorrectionNs = nowNs;
            m_HasShownCorrection = true;
        }

        void FadeEase()
        {
            var now = Time.unscaledTime;
            m_Ease *= Mathf.Exp(-Mathf.Max(0f, now - m_LastEaseTime) / k_EaseSeconds);
            m_LastEaseTime = now;
        }

        // Eases toward lining the detected floor up with the virtual one. Positions carry
        // Offset, so the floor does too.
        void UpdateHeightOffset()
        {
            var now = Time.unscaledTime;
            var seconds = Mathf.Min(now - m_LastHeightTime, 0.1f);
            m_LastHeightTime = now;
            var target = m_HasFloor ? m_VirtualFloorHeight - (m_FloorHeight + Offset.y) : m_HeightWithoutFloor;
            if (IsLocked && m_HasMetFloor && m_HasFloor)
            {
                if (!IsFloorWrong(target - m_HeightOffset))
                    return;
                m_HasMetFloor = false;
            }
            var speed = k_FloorEaseMetersPerSecond;
            if (m_HasMetFloor || !m_HasFloor)
                speed = (float)HiddenCorrection.Speed(m_Tracking ? m_Filter.Velocity.Length : 0, m_Turn);
            m_HeightOffset = IsCovered && m_HasFloor ? target : Mathf.MoveTowards(m_HeightOffset, target, speed * seconds);
            if (m_HasFloor && Mathf.Abs(m_HeightOffset - target) < k_FloorMet)
                m_HasMetFloor = true;
            if (m_HasFloor)
                m_HeightWithoutFloor = m_HeightOffset;
        }

        // The scanned room's axes in the world, while it's what the view goes back by.
        public bool TryGetRoomPlace(out Pose room)
        {
            var known = m_HasRoomAnchor && m_IsRoomScan && m_Return.HasPlace;
            room = known ? RoomFrom(m_Return.Place, m_SpotInRoom) : Pose.identity;
            return known;
        }

        // Where a room is, from where one spot of it is. Public, for testing.
        public static Pose RoomFrom(Pose spot, Vector3 spotInRoom) => new(spot.position - spot.rotation * spotInRoom, spot.rotation);

        // The scanned room as the anchor, by one spot in it, in its own axes.
        public void SetRoomAnchor(Pose roomInSession, Vector3 spotInRoom, bool tracked)
        {
            m_IsRoomScan = true;
            m_SpotInRoom = spotInRoom;
            SetAnchor(new Pose(roomInSession.position + roomInSession.rotation * spotInRoom, roomInSession.rotation), tracked);
        }

        // The anchor RoomAnchor keeps, in ARCore's session space, and whether ARCore is sure of it.
        public void SetRoomAnchor(Pose inSession, bool tracked)
        {
            m_IsRoomScan = false;
            SetAnchor(inSession, tracked);
        }

        void SetAnchor(Pose inSession, bool tracked)
        {
            m_RoomAnchor = inSession;
            m_HasRoomAnchor = true;
            m_RoomAnchorTracked = tracked;
        }

        // The anchor is still being measured, not AR drifting: where it's seen to be now is right, and the view stays.
        public void AcceptRoomAnchor() => m_RoomIsRight = true;

        public void ForgetRoomAnchor()
        {
            if (m_HasRoomAnchor)
                m_Return.Forget();
            m_HasRoomAnchor = m_WasReturning = false;
        }

        // Moves the view back toward its right place, as fast as the head's own movement hides. The recentering
        // takes it, so ARCore's positions and the filter don't notice.
        // For so many seconds the view goes to its place in the room as soon as that's known, seen or not: the user asked for it.
        public void HurryBack(float seconds) => m_HurriesUntil = Time.unscaledTime + seconds;

        float m_HurriesUntil = float.NegativeInfinity;
        const float k_HurrySettleSeconds = 0.4f;

        void ReturnToRoom()
        {
            var now = Time.unscaledTime;
            var seconds = Mathf.Min(now - m_LastReturnTime, 0.1f);
            m_LastReturnTime = now;
            if (!m_HasRoomAnchor || m_RecenterPending)
                return;
            if (m_HasFloor)
                m_Return.AcceptHeight(SessionToWorld);
            var trusted = m_RoomAnchorTracked && m_Tracking && m_Yaw.IsInitialized && m_ConsecutiveRejections == 0 && !m_Hold.IsSliding;
            var hurries = now < m_HurriesUntil;
            m_Return.SettleSeconds = m_IsRoomScan && (hurries || IsCovered) ? k_HurrySettleSeconds : m_IsRoomScan && now - m_FoundAt < k_JustFoundSeconds ? RoomReturn.k_QuickSettleSeconds : RoomReturn.k_SettleSeconds;
            m_Return.Update(SessionToWorld, m_RoomAnchor, EyesInSession, trusted, seconds);
            if (m_RoomIsRight)
                m_Return.Accept(SessionToWorld);
            m_RoomIsRight = false;
            if (m_Return.IsReturning != m_WasReturning)
            {
                m_WasReturning = m_Return.IsReturning;
                Debug.Log(m_WasReturning
                    ? $"[Pose] ARCore is steady; going back {m_Return.Way.magnitude * 100f:F0} cm and {m_Return.Turn:F1} deg as the head moves"
                    : $"[Pose] Done going back, {m_Return.Way.magnitude * 100f:F1} cm and {m_Return.Turn:F1} deg off");
            }
            if (!m_Return.IsReturning)
                return;
            var speed = m_Tracking ? m_Filter.Velocity.Length : 0;
            // The camera's picture stays put while the windows go back, but without it all there is to see would move, so then the head's own movement
            // hides it on the iPhone too.
            var atOnce = IsLocked && EyesAtCamera && (IsCovered || hurries || GoesAtOnce(m_Return.Way.magnitude, m_Return.Turn));
            var turn = (atOnce ? k_LockedTurnSpeed : (float)HiddenCorrection.TurnSpeed(speed, m_Turn) * Mathf.Rad2Deg) * seconds;
            TurnRecentering(Quaternion.Euler(0f, Mathf.Clamp(m_Return.Turn, -turn, turn), 0f));
            var way = m_Return.Way;
            // The height has its own easing.
            if (!m_HasFloor)
                m_HeightWithoutFloor = m_HeightOffset + way.y;
            way.y = 0f;
            var step = Vector3.ClampMagnitude(way, (atOnce ? k_LockedReturnSpeed : (float)HiddenCorrection.Speed(speed, m_Turn)) * seconds);
            m_RecenterPivot -= Quaternion.Inverse(m_RecenterRotation) * step;
        }

        void ConsumeArPose(long nowNs)
        {
            if (!m_ArPose.TryGetLatest(out var sample) || sample.timestampNs <= m_LastArTimestampNs)
            {
                if (m_Tracking && nowNs - m_LastArArrivalNs > k_TrackingTimeoutNs)
                    LoseTracking();
                return;
            }

            m_LastArTimestampNs = sample.timestampNs;
            m_LastArArrivalNs = nowNs;
            m_ArSamples++;
            // From here on the sample's time is on the tracker's clock, which everything below
            // compares it with. Both clocks are read together, so the offset between them is exact.
            var systemNowNs = CameraClock.SystemNowNs();
            if (!m_CameraClock.TryToTrackerClock(sample.timestampNs, m_Tracker.NowNs, systemNowNs, out sample.timestampNs))
            {
                m_UnmatchedSamples++;
                return;
            }
            // The tracker's rotation when the camera image was captured, on the same clock.
            if (!m_Tracker.TryGetRotationAt(sample.timestampNs, out var trackedThen, out var upInSensor))
            {
                m_UnmatchedSamples++;
                return;
            }

            UpdateHeading(sample, trackedThen, upInSensor);

            if (!m_Tracking)
            {
                Reanchor(sample, keepBias: true, wasLost: true);
                m_Tracking = true;
                m_FoundAt = Time.unscaledTime;
                Debug.Log("[Pose] ARCore tracking");
                return;
            }

            if (m_Filter.AddPosition(sample.timestampNs, ToVector3d(sample.position + m_ArOffset)))
            {
                m_ConsecutiveRejections = 0;
                m_SeenAt = Time.unscaledTime;
            }
            else if (++m_ConsecutiveRejections >= k_RejectionsToReanchor)
            {
                var jump = m_Filter.LastRejectedInnovation.Length;
                m_Reanchors++;
                Stability.Report(StabilityEvent.Jump, (float)jump, "AR's position");
                Reanchor(sample, keepBias: m_Filter.AccelerometerBias.Length < k_TrustedBias, wasLost: false);
                Debug.Log($"[Pose] ARCore's position jumped {jump * 100:F0} cm; re-anchoring");
            }
        }

        // Carries on from where the view is: ARCore's positions are offset to meet the eyes, and the
        // filter restarts there at rest.
        void Reanchor(ArPoseSource.Sample sample, bool keepBias, bool wasLost)
        {
            m_Anchors++;
            m_Ease = Vector3.zero;
            m_Hold.Release();
            m_Steady.Reset();
            var before = m_ArOffset;
            var offset = m_LastEyes - ToVector3(m_Hold.Offset) - (sample.position + sample.rotation * CameraToEyes);
            // AR lost track or put itself right by a little, but its space is the same, and so the world stays where it is in it.
            var jump = offset - before;
            var unseen = Unseen(wasLost);
            if (!IsLocked || !m_HasAnchored)
            {
                m_ArOffset = offset;
            }
            else if (m_NewPlace || IsOtherSpace(jump, 0f) || IsDoubtful(jump, unseen))
            {
                var was = SessionToWorld;
                m_ArOffset = offset;
                TellSpaceMoved(was);
                Debug.Log($"[Pose] The windows stay, though AR went {jump.magnitude * 100f:F0} cm after {unseen:F1} s unseen");
            }
            else if (jump.magnitude > k_LockedNear)
            {
                Debug.Log($"[Pose] The windows go along with AR's {jump.magnitude * 100f:F0} cm after {unseen:F1} s unseen");
            }
            m_SeenAt = Time.unscaledTime;
            m_NewPlace = false;
            if (m_HasAnchored)
                Stability.Report(StabilityEvent.Reanchor, (m_ArOffset - before).magnitude, "the view held while AR's space moved under it");
            m_HasAnchored = true;
            m_Filter.Relocate(sample.timestampNs, ToVector3d(sample.position + m_ArOffset), keepBias);
            m_ConsecutiveRejections = 0;
        }

        void UpdateHeading(ArPoseSource.Sample sample, Quaternion trackedThen, Vector3d upInSensor)
        {
            var before = Correction;
            var wasAligned = m_Yaw.IsInitialized;
            m_Yaw.AddSample(sample.timestampNs, ToRotation(sample.rotation), ToRotation(trackedThen));
            if (wasAligned && !m_Yaw.IsInitialized)
            {
                // ARCore turned its space, as when it relocalizes: keep the old heading correction
                // meanwhile, stop accelerations, and re-anchor the position at this fix.
                m_HeldCorrection = before;
                m_LostAt = Time.unscaledTime;
                m_Drift.Restart();
                StopAccelerations();
                if (m_Tracking)
                {
                    m_Tracking = false;
                    m_Reanchors++;
                    Debug.Log("[Pose] ARCore's heading jumped; re-anchoring");
                    Stability.Report(StabilityEvent.Jump, 0f,
                        $"AR's heading, {Quaternion.Angle(before * trackedThen, sample.rotation):F0} deg off");
                }
            }
            else if (!wasAligned && m_Yaw.IsInitialized)
            {
                // A fresh alignment would turn the view by the change in correction; turn the
                // recentering back by the same amount so it doesn't.
                var turned = before * Quaternion.Inverse(ToQuaternion(m_Yaw.Correction));
                if (!IsLocked || !m_HasAligned)
                {
                    TurnRecentering(turned);
                }
                else
                {
                    // In a long frame the gyroscope may have missed a turn of the head, so then only a far one is AR's.
                    var degrees = Mathf.DeltaAngle(0f, turned.eulerAngles.y);
                    var unseen = Time.unscaledTime - m_LostAt;
                    var missed = Unseen(false) > k_GyroscopeKeeps;
                    if (m_NewHeading || IsOtherSpace(Vector3.zero, degrees) || !missed && IsDoubtfulTurn(degrees, unseen))
                    {
                        var was = SessionToWorld;
                        TurnRecentering(turned);
                        TellSpaceMoved(was);
                        Debug.Log($"[Pose] The windows stay, though AR turned {degrees:F0} deg");
                    }
                    else if (Mathf.Abs(degrees) > k_LockedNearDegrees)
                    {
                        Debug.Log($"[Pose] The windows go along with AR's turn of {degrees:F1} deg");
                    }
                }
                m_NewHeading = false;
                m_HasAligned = true;
                // Dealt with, so not HoldHeading's to take out again.
                m_HasShownCorrection = false;
            }

            if (!m_Yaw.IsInitialized)
                return;
            var aligned = ToQuaternion(m_Yaw.Correction) * trackedThen;
            var error = Quaternion.Angle(aligned, sample.rotation);
            if (error > k_MaxPairErrorDegrees)
            {
                m_MismatchedPairs++;
                if (++m_ConsecutiveMismatches >= k_MismatchesToCoast)
                    StopAccelerations();
                return;
            }

            m_ConsecutiveMismatches = 0;
            m_AlignmentErrorSum += error;
            m_TiltErrorSum += Vector3.Angle(Quaternion.Inverse(aligned) * Vector3.up, Quaternion.Inverse(sample.rotation) * Vector3.up);
            m_AlignmentSamples++;
            m_AccelerationCorrection = sample.rotation * Quaternion.Inverse(trackedThen);
            m_HasAccelerationCorrection = true;

            // ARCore's heading minus the tracker's; its trend is the gyroscope's drift.
            var difference = m_AccelerationCorrection * Vector3.forward;
            var updates = m_Drift.Updates;
            m_Drift.AddSample(sample.timestampNs, Mathf.Atan2(difference.x, difference.z), upInSensor);
            if (m_Drift.Updates != updates)
                m_Tracker.ExternalGyroscopeBias = m_Drift.Bias;
        }

        // Stops integrating accelerations, whose rotation into ARCore's space may be wrong, until
        // the rotations agree again. The filter coasts with no net acceleration meanwhile.
        void StopAccelerations()
        {
            if (!m_HasAccelerationCorrection)
                return;
            m_HasAccelerationCorrection = false;
            if (m_Filter.IsInitialized)
                m_Filter.AddAcceleration(m_Tracker.NowNs, m_Filter.AccelerometerBias);
        }

        // The position holds until tracking returns. ARCore may come back in a moved and turned
        // space, so the heading correction starts over, and accelerations wait for a new rotation.
        void LoseTracking()
        {
            m_Tracking = false;
            m_ConsecutiveRejections = 0;
            m_HasAccelerationCorrection = false;
            m_HeldCorrection = Correction;
            m_LostAt = Time.unscaledTime;
            m_Yaw.Reset();
            m_Drift.Restart();
            Debug.Log("[Pose] ARCore tracking lost; holding position");
            Stability.Report(StabilityEvent.Lost, 0f, "AR stopped tracking");
        }

        // Changes the recentering rotation by turn about the held eye position, so the view's pose
        // stays where it was.
        void TurnRecentering(Quaternion turn)
        {
            var world = m_RecenterRotation * (m_LastEyes - m_RecenterPivot);
            m_RecenterRotation *= turn;
            m_RecenterPivot = m_LastEyes - Quaternion.Inverse(m_RecenterRotation) * world;
        }

        void OnLinearAcceleration(long timeNs, Vector3 acceleration)
        {
            if (m_Mode == Mode.SixDof)
                m_Stillness.AddAcceleration(timeNs, ToVector3d(acceleration));
            if (m_Mode != Mode.SixDof || !m_Tracking || !m_HasAccelerationCorrection || !m_UseAccelerometer)
                return;
            m_Filter.AddAcceleration(timeNs, ToVector3d(m_AccelerationCorrection * acceleration));
        }

        void LogStats()
        {
            var seconds = Time.unscaledTime - m_StatsStart;
            if (seconds < k_StatsIntervalSeconds)
                return;
            if (m_Mode == Mode.SixDof)
            {
                m_Filter.TakeInnovationStats(out var fixes, out var rms, out var max);
                var alignment = m_AlignmentSamples == 0 ? "no rotation pairs" :
                    $"rotation vs ARCore {m_AlignmentErrorSum / m_AlignmentSamples:F1} deg (tilt {m_TiltErrorSum / m_AlignmentSamples:F1}), " +
                    $"{m_MismatchedPairs} mismatched";
                Debug.Log($"[Pose] 6DoF {(m_Tracking ? "tracking" : "not tracking")}, ARCore {m_ArSamples / seconds:F1} Hz " +
                          $"({m_UnmatchedSamples} unmatched, {m_Filter.RejectedPositions} rejected, {m_Reanchors} re-anchors, {m_Hitches} hitches), " +
                          $"camera clock {m_CameraClock.Source} with images {m_CameraClock.ArrivalAgeNs * 1e-6:F0} ms old on arrival, " +
                          $"fix vs prediction rms {rms * 1000:F1} mm max {max * 1000:F1} mm over {fixes}, " +
                          $"heading correction {m_Yaw.YawRadians * Mathf.Rad2Deg:F1} deg ({m_Yaw.Outliers} outliers, {m_Yaw.Rejected} tilted), " +
                          $"{alignment}, gyro drift {m_Drift.LastDriftRate * Mathf.Rad2Deg:F2} deg/s " +
                          $"(bias correction {m_Drift.Bias} after {m_Drift.Updates} fits), " +
                          $"accelerometer {(m_UseAccelerometer ? "on" : "off")}, height offset {m_HeightOffset:F2} m, " +
                          $"{(IsHeld ? "held still" : "moving")} with {m_Hold.Offset.Length * 100:F1} cm held back, " +
                          $"{m_Return.Way.magnitude * 100f:F1} cm and {m_Return.Turn:F1} deg from its place, " +
                          $"velocity {m_Filter.Velocity}, accel bias {m_Filter.AccelerometerBias}, eyes {m_LastEyes:F3}");
            }
            m_Hitches = 0;
            m_ArSamples = m_UnmatchedSamples = m_MismatchedPairs = m_Reanchors = m_AlignmentSamples = 0;
            m_AlignmentErrorSum = m_TiltErrorSum = 0f;
            m_StatsStart = Time.unscaledTime;
        }

        static Rotation ToRotation(Quaternion q) => Rotation.FromQuaternion(q.x, q.y, q.z, q.w);

        static Quaternion ToQuaternion(Rotation r) => new((float)r.x, (float)r.y, (float)r.z, (float)r.w);

        static Vector3d ToVector3d(Vector3 v) => new(v.x, v.y, v.z);

        static Vector3 ToVector3(Vector3d v) => new((float)v.x, (float)v.y, (float)v.z);
    }
}
