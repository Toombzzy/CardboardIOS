using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos
{
    // The room scan's words and buttons for someone wearing the viewer (RoomScanScreen.InViewer): a panel low in front of
    // them, clear of what they're scanning. It stays where it is as they look around, and comes along when they walk,
    // which a scan needs them to (PanelPlace). CoreServices makes it.
    public class RoomScanPanel : MonoBehaviour
    {
        const float k_Distance = 1.3f;
        const float k_Pitch = -24f;
        // As wide as any window but low: it would hide the floor being scanned and walked on.
        static readonly Vector2 k_Size = new(WorldUi.k_WindowWidth, 124f);

        CoreServices m_Core;
        RectTransform m_Panel;
        PanelGrab m_Grab;
        TMP_Text m_Status;
        GameObject m_ChooseRow;
        GameObject m_ScanRow;
        M3Button m_Delete;
        M3Button m_Save;
        int m_RecenteredFrame;

        public void Initialize(CoreServices core)
        {
            m_Core = core;
            core.Fusion.Shifted += OnShifted;
        }

        void OnShifted(Pose by)
        {
            if (m_Grab != null)
                m_Grab.Place.Shift(by);
        }

        void LateUpdate()
        {
            var scan = m_Core.RoomScan;
            var shown = scan.IsOpen && scan.InViewer;
            if (!shown)
            {
                if (m_Panel != null && m_Panel.gameObject.activeSelf)
                    m_Panel.gameObject.SetActive(false);
                return;
            }
            if (m_Panel == null)
                Build();
            var opened = !m_Panel.gameObject.activeSelf;
            m_Panel.gameObject.SetActive(true);
            m_ChooseRow.SetActive(scan.IsChoosing);
            m_ScanRow.SetActive(!scan.IsChoosing);
            if (m_Status.text != scan.Status)
                m_Status.text = scan.Status;
            if (m_Delete.Text != scan.DeleteLabel)
                m_Delete.Text = scan.DeleteLabel;
            if (m_Save.Interactable != scan.CanSave)
                m_Save.Interactable = scan.CanSave;

            var head = m_Core.Head;
            var place = m_Grab.Place;
            var yaw = PanelPlace.HeadYaw(head, place.Facing);
            // Starting 6DoF, or the room being found, puts the user somewhere else in the world.
            var recentered = m_Core.Fusion.RecenteredFrame;
            if (opened || recentered != m_RecenteredFrame)
            {
                m_RecenteredFrame = recentered;
                place.Put(head.position, head.position + Quaternion.Euler(-k_Pitch, yaw, 0f) * Vector3.forward * k_Distance, yaw);
            }
            place.Walk(head.position, yaw, Time.unscaledDeltaTime);
            m_Panel.SetPositionAndRotation(place.Point, Quaternion.Euler(-k_Pitch, place.Facing, 0f));
        }

        void Build()
        {
            var scan = m_Core.RoomScan;
            m_Panel = WorldUi.Panel("Room Scan Panel", transform, k_Size, k_Distance);
            m_Panel.gameObject.SetActive(false);
            m_Grab = m_Panel.GetComponent<PanelGrab>();
            m_Grab.PlacedByOwner = true;
            m_Panel.GetComponentInChildren<WindowBadge>().Closing = scan.Cancel;
            m_Status = M3.Text("Status", m_Panel, "", M3Theme.Type.BodyLarge, new Vector2(0f, 26f), new Vector2(684f, 56f));
            var choose = WorldUi.CreateGroup("Choose", m_Panel);
            M3.Button("Close", choose, "Close", M3Button.Variant.Tonal, new Vector2(-190f, -32f), scan.Cancel, "close", 180f);
            m_Delete = M3.Button("Delete room", choose, "Delete room", M3Button.Variant.Tonal, new Vector2(0f, -32f), scan.Delete, "delete", 178f);
            M3.Button("Rescan", choose, "Rescan", M3Button.Variant.Filled, new Vector2(190f, -32f), scan.Scan, "refresh", 180f);
            m_ChooseRow = choose.gameObject;
            var row = WorldUi.CreateGroup("Scan", m_Panel);
            M3.Button("Cancel", row, "Cancel", M3Button.Variant.Tonal, new Vector2(-92f, -32f), scan.Cancel, "close", 168f);
            m_Save = M3.Button("Save", row, "Save", M3Button.Variant.Filled, new Vector2(92f, -32f), scan.Save, "check", 168f);
            m_ScanRow = row.gameObject;
        }

        void OnDestroy()
        {
            if (m_Core != null && m_Core.Fusion != null)
                m_Core.Fusion.Shifted -= OnShifted;
            if (m_Panel != null)
                Destroy(m_Panel.gameObject);
        }
    }
}
