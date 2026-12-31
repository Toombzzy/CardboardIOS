using CardboardXR.Hands;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Keeps the settings panel, with the app library or settings menu above it, where it was opened: turning the
    // head doesn't bring it along, walking does, and a pinch on an empty part of it carries it (PanelPlace).
    //   SettingsSummoner opens the panel in front of the head, then moves it after the head each LateUpdate.
    // This puts it back just before the frame is drawn. So a panel that isn't where this left it when
    // LateUpdate starts, before SettingsSummoner's, has just been opened again.
    [DefaultExecutionOrder(-120)]
    public class SettingsPlacement : MonoBehaviour
    {
        const float k_SamePlace = 1e-4f;

        [SerializeField] CoreServices m_Core;
        [SerializeField] RectTransform m_Panel;
        [SerializeField] RectTransform m_Library;
        [SerializeField] RectTransform m_Menu;
        [SerializeField] RectTransform m_OpenApps;

        PanelGrab m_Grab;
        WindowBadge m_PanelBadge;
        RecordButton m_PanelRecord;
        bool m_IsPlaced;
        Vector3 m_LeftAt;
        int m_LeftFrame;
        int m_RecenteredFrame;

        void Awake()
        {
            m_Grab = m_Panel.gameObject.AddComponent<PanelGrab>();
            m_Grab.PlacedByOwner = true;
            // One shadow for the menu and the toolbar together, under both.
            m_Panel.gameObject.AddComponent<WindowShadow>().Over = () => m_Core.Settings.MenuShown;
            // The panel's own is only there while nothing's above it.
            m_PanelBadge = WindowBadge.Add(m_Panel, m_Core.Settings.Close);
            m_PanelRecord = RecordButton.Add(m_Panel);
            foreach (var above in new[] { m_Library, m_Menu, m_OpenApps })
            {
                WindowBadge.Add(above, m_Core.Settings.Close, grab: m_Grab);
                RecordButton.Add(above);
            }
        }

        void OnEnable()
        {
            Application.onBeforeRender += PutPanel;
            m_Core.Fusion.Shifted += OnShifted;
        }

        // The view was moved in the world, as when the floor is found: the panel stays where the user sees it.
        void OnShifted(Pose by)
        {
            if (m_IsPlaced && !m_Grab.IsLocked)
                m_Grab.Place.Shift(by);
        }

        void OnDisable()
        {
            Application.onBeforeRender -= PutPanel;
            m_Core.Fusion.Shifted -= OnShifted;
            m_IsPlaced = false;
        }

        void LateUpdate()
        {
            if (!m_Panel.gameObject.activeInHierarchy)
            {
                m_IsPlaced = false;
                return;
            }
            var bare = !m_Library.gameObject.activeSelf && !m_Menu.gameObject.activeSelf && !m_OpenApps.gameObject.activeSelf;
            if (m_PanelBadge.gameObject.activeSelf != bare)
                m_PanelBadge.gameObject.SetActive(bare);
            if (m_PanelRecord.gameObject.activeSelf != bare)
                m_PanelRecord.gameObject.SetActive(bare);
            var head = m_Core.Head;
            var recentered = m_Core.Fusion.RecenteredFrame;
            // If the last frame wasn't drawn, the panel is where SettingsSummoner had it, which says nothing.
            var openedAgain = m_LeftFrame == Time.frameCount - 1 && Vector3.Distance(m_Panel.position, m_LeftAt) > k_SamePlace;
            if (!m_IsPlaced || openedAgain || recentered != m_RecenteredFrame)
            {
                m_IsPlaced = true;
                m_RecenteredFrame = recentered;
                // Opened again, or asked for in front.
                if (m_Grab.IsLocked)
                    m_Grab.Lock(false);
                var yaw = PanelPlace.HeadYaw(head, m_Grab.Place.Facing);
                m_Grab.Place.Put(head.position, head.position + Ahead(yaw), yaw);
            }
            m_Grab.Place.Walk(head.position, PanelPlace.HeadYaw(head, m_Grab.Place.Facing), Time.unscaledDeltaTime);
        }

        static Vector3 Ahead(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * M3Theme.k_OverlayDistance;

        void PutPanel()
        {
            if (!m_IsPlaced || m_Panel == null || !m_Panel.gameObject.activeInHierarchy)
                return;
            var place = m_Grab.Place;
            m_Core.Settings.PlaceAt(place.Point - Ahead(place.Facing), place.Facing);
            m_LeftAt = m_Panel.position;
            m_LeftFrame = Time.frameCount;
        }
    }
}
