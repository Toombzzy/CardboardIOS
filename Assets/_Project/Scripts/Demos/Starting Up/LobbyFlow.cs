using System.Collections;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos
{
    // What the lobby does when it's entered. The first time, as the app starts (in 6DoF passthrough,
    // DemoCatalog.LobbyRequirements), it scans the room: a small panel asks the user to look around
    // at the floor and any tables while the surfaces appear in the scan's wave, and counts what's
    // been found. The scan ends by itself once nothing new turns up (RoomBoundary.ScanRoom), or with
    // Done or Skip. The apps wait at most k_MaxWaitSeconds for it, and it then goes on behind them: waiting
    // for the whole scan felt like the app not opening. With a room that's been scanned in My Room there's nothing to
    // show: the scan goes on out of sight, and the apps open as soon as the view does (StartCover). So demos mostly start with
    // tracking running and the floor and tables known. Then, and on every later visit, the settings
    // panel opens with the app library showing. Hand tracking can wait for the scan's first seconds
    // (the Hand wait setting, RoomBoundary.PausesHands), and then the panel's button may need a screen tap at first. The panel stays where it appeared as the user looks
    // around, and comes along if they walk (PanelPlace). Before that, once, how to open the menu is said right in front for the first seconds there's anything to see. Lives in the Core scene. Logs [Demos].
    public class LobbyFlow : MonoBehaviour
    {
        const float k_Distance = 1.5f;
        const float k_Pitch = -6f;
        // The apps don't wait longer than this for the scan, in seconds; it goes on behind them.
        const float k_MaxWaitSeconds = 6f;

        [SerializeField] CoreServices m_Core;
        [SerializeField] AppLibrary m_Library;

        // How long the hint is there, in seconds, and how far, in meters.
        const float k_HintSeconds = 4f;
        const float k_HintDistance = 1.3f;
        RectTransform m_Hint;
        Pose m_HintAt;

        bool m_Scanned;
        bool m_Ending;
        RectTransform m_Panel;
        TMP_Text m_Status;
        M3Button m_Button;
        PanelGrab m_Grab;
        int m_RecenteredFrame;

        void Awake()
        {
            m_Core.Demos.Loaded += OnLoaded;
            m_Core.Fusion.Shifted += OnShifted;
        }

        // The floor being found, or the room, moves the view just after the panel has come up.
        void OnShifted(Pose by)
        {
            if (m_Grab != null)
                m_Grab.Place.Shift(by);
            if (m_Hint != null)
            {
                m_HintAt = m_HintAt.GetTransformedBy(by);
                m_Hint.SetPositionAndRotation(m_HintAt.position, m_HintAt.rotation);
            }
        }

        void OnDestroy()
        {
            if (m_Core != null && m_Core.Demos != null)
                m_Core.Demos.Loaded -= OnLoaded;
            if (m_Core != null && m_Core.Fusion != null)
                m_Core.Fusion.Shifted -= OnShifted;
        }

        void OnLoaded(DemoCatalog.Entry entry)
        {
            if (entry != null)
            {
                // Left mid-scan, from the library: nothing more to show.
                StopAllCoroutines();
                EndHint();
                if (m_Panel != null)
                    M3Fade.Hide(m_Panel.gameObject);
                return;
            }
            if (!m_Scanned && m_Core.Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof)
                StartCoroutine(m_Core.Room != null && m_Core.Room.HasShapes ? OpenWhenSeen() : ScanThenOpen());
            else
                m_Library.Open();
        }

        IEnumerator OpenWhenSeen()
        {
            m_Scanned = true;
            m_Core.Boundary.ScanRoom();
            yield return SayHow();
            Greet();
        }

        // Not over a menu the user opened themselves meanwhile: it would jump, and turn to the apps.
        void Greet()
        {
            if (m_Core.Settings == null || !m_Core.Settings.IsOpen)
                m_Library.Open();
        }

        // Where the user looks as the view appears, for its first seconds and never again. Opening the menu ends it sooner.
        IEnumerator SayHow()
        {
            while (m_Core.Cover != null && m_Core.Cover.IsOn)
                yield return null;
            if (m_Core.Settings != null && m_Core.Settings.IsOpen)
                yield break;
            m_Hint = M3.Canvas("Apps Hint", transform, new Vector2(560f, 72f), k_HintDistance);
            M3.Surface("Back", m_Hint, Vector2.zero, new Vector2(560f, 72f), M3Theme.SurfaceContainer, 36f);
            M3.Icon("Icon", m_Hint, "apps", 24f, new Vector2(-240f, 0f), M3Theme.Primary);
            M3.Text("Text", m_Hint, "Look at your palm, then pinch, for apps and settings", M3Theme.Type.BodyLarge, new Vector2(20f, 0f), new Vector2(480f, 32f));
            PutHint();
            M3Fade.Show(m_Hint.gameObject);
            var recentered = m_Core.Fusion.RecenteredFrame;
            for (var left = k_HintSeconds; left > 0f && !(m_Core.Settings != null && m_Core.Settings.IsOpen); left -= Mathf.Min(Time.unscaledDeltaTime, 0.1f))
            {
                if (m_Core.Fusion.RecenteredFrame != recentered)
                {
                    recentered = m_Core.Fusion.RecenteredFrame;
                    PutHint();
                }
                yield return null;
            }
            EndHint();
        }

        // Right where the user looks, up or down too, and upright.
        void PutHint()
        {
            var way = m_Core.Head.forward;
            m_HintAt = new Pose(m_Core.Head.position + way * k_HintDistance, Quaternion.LookRotation(way, Mathf.Abs(way.y) < 0.95f ? Vector3.up : m_Core.Head.up));
            m_Hint.SetPositionAndRotation(m_HintAt.position, m_HintAt.rotation);
        }

        void EndHint()
        {
            if (m_Hint == null)
                return;
            M3Fade.Hide(m_Hint.gameObject);
            Destroy(m_Hint.gameObject, 1f);
            m_Hint = null;
        }

        IEnumerator ScanThenOpen()
        {
            m_Scanned = true;
            m_Ending = false;
            var boundary = m_Core.Boundary;
            boundary.ScanRoom();
            Build();
            PutInFront();
            PlacePanel();
            M3Fade.Show(m_Panel.gameObject);
            var started = Time.unscaledTime;
            var tracked = false;
            Debug.Log("[Demos] Scanning the room in the lobby");

            string how;
            while (true)
            {
                tracked |= m_Core.Fusion.IsArTracking;
                if (m_Ending)
                {
                    how = boundary.HasFloor ? "done" : "skipped";
                    boundary.FinishScan();
                    break;
                }
                if (m_Core.Fusion.CurrentMode != HeadPoseFusion.Mode.SixDof)
                {
                    how = "given up: 6DoF ended";
                    boundary.FinishScan();
                    break;
                }
                if (tracked && !boundary.IsScanning)
                {
                    how = "finished";
                    break;
                }
                if (Time.unscaledTime - started >= k_MaxWaitSeconds)
                {
                    how = "left running";
                    break;
                }
                UpdatePanel(tracked);
                yield return null;
            }
            Debug.Log($"[Demos] Room scan in the lobby {how} after {Time.unscaledTime - started:F0} s: " +
                      $"{boundary.SurfaceCount} surfaces, {boundary.SurfaceArea:F1} m2, {(boundary.HasFloor ? "floor found" : "no floor")}");
            M3Fade.Hide(m_Panel.gameObject);
            yield return SayHow();
            Greet();
        }

        // Done once the floor's found, Skip before.
        void End() => m_Ending = true;

        void UpdatePanel(bool tracked)
        {
            var boundary = m_Core.Boundary;
            var count = boundary.SurfaceCount;
            m_Status.text = m_Core.Room != null && m_Core.Room.State == RoomState.Looking ? "Looking for your saved room… look around."
                : !tracked ? "Starting tracking… move the phone a little."
                : count == 0 ? "No surfaces yet. Look down at the floor."
                : $"{count} surface{(count == 1 ? "" : "s")}, {boundary.SurfaceArea:F1} m²" +
                  (boundary.HasFloor ? ", floor found" : ". Look down at the floor.");
            var label = boundary.HasFloor ? "Done" : "Skip";
            if (m_Button.Text != label)
                m_Button.Text = label;

            // Tracking starting recenters the view, which would leave the panel behind.
            if (m_Core.Fusion.RecenteredFrame != m_RecenteredFrame)
                PutInFront();
            m_Grab.Place.Walk(m_Core.Head.position, HeadYaw(), Time.unscaledDeltaTime);
            PlacePanel();
        }

        void PutInFront()
        {
            m_RecenteredFrame = m_Core.Fusion.RecenteredFrame;
            var head = m_Core.Head.position;
            var yaw = HeadYaw();
            m_Grab.Place.Put(head, head + Quaternion.Euler(-k_Pitch, yaw, 0f) * Vector3.forward * k_Distance, yaw);
        }

        void PlacePanel() =>
            m_Panel.SetPositionAndRotation(m_Grab.Place.Point, Quaternion.Euler(-k_Pitch, m_Grab.Place.Facing, 0f));

        float HeadYaw() => PanelPlace.HeadYaw(m_Core.Head, m_Grab.Place.Facing);

        // A small Material panel: what to do, what's been found, and Skip (Done once there's a floor).
        void Build()
        {
            if (m_Panel != null)
                return;
            m_Panel = WorldUi.Panel("Room Scan", transform, new Vector2(WorldUi.k_WindowWidth, 124f), k_Distance);
            m_Grab = m_Panel.GetComponent<PanelGrab>();
            m_Grab.PlacedByOwner = true;
            m_Panel.GetComponentInChildren<WindowBadge>().Closing = End;
            M3.Icon("Icon", m_Panel, "radar", 24f, new Vector2(-326f, 32f), M3Theme.Primary);
            M3.Text("Title", m_Panel, "Scanning your room", M3Theme.Type.TitleLarge, new Vector2(-76f, 32f), new Vector2(460f, 30f),
                alignment: TextAlignmentOptions.Left);
            M3.Text("Body", m_Panel, "Look around slowly, at the floor and any tables.", M3Theme.Type.BodyMedium, new Vector2(-96f, -4f),
                new Vector2(484f, 20f), alignment: TextAlignmentOptions.Left);
            m_Status = M3.Text("Status", m_Panel, "", M3Theme.Type.BodyMedium, new Vector2(-96f, -32f), new Vector2(484f, 20f),
                M3Theme.OnSurfaceVariant, TextAlignmentOptions.Left);
            const float width = 140f;
            m_Button = M3.Button("End Scan", m_Panel, "Skip", M3Button.Variant.Tonal, new Vector2(338f - width / 2f, 0f), End,
                width: width);
            m_Panel.gameObject.SetActive(false);
        }
    }
}
