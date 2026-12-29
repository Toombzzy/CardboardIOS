using System;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.MyRoom
{
    // The user's own room in VR, from the shape saved when they scanned it, at its real size. Once the room is recognized
    // the virtual walls and furniture stand on the real ones, so it can be walked around in. Elsewhere it's only to
    // look at, and says so, since the real walls are then somewhere else. It's a window until Walk in is pressed, which shows the room all around. Every scan is listed, to look at, rename or delete. Logs [MyRoom].
    public class MyRoomDemo : Demo
    {
        const float k_Distance = 1.5f;
        const int k_Rows = 3;
        const float k_ConfirmSeconds = 4f;

        sealed class Row
        {
            public string Id;
            public GameObject Group;
            public M3Button Show;
        }

        CoreServices m_Core;
        bool m_IsInside;
        M3Button m_Walk;
        RectTransform m_Panel;
        TMP_Text m_Status;
        M3Button m_Scan;
        M3Button m_More;
        M3Button m_LineUp;
        M3Button m_Compare;
        readonly Row[] m_Rows = new Row[k_Rows];
        int m_Page;
        string m_Deleting;
        float m_DeleteUntil;

        public override AppView View => m_IsInside ? AppView.Immersive : AppView.Window;

        // Into the room, or back to the windows.
        void Walk(bool inside)
        {
            if (m_IsInside == inside)
                return;
            SetCompare(false);
            m_IsInside = inside;
            m_Core.RoomMesh.ShowRoom = inside;
            m_Walk.Text = inside ? "Back to my windows" : "Walk in";
            Debug.Log($"[MyRoom] {(inside ? "Walked in" : "Back to the windows")}");
        }

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            BuildPanel();
            UpdatePanel();
            Debug.Log($"[MyRoom] Ready, {(core.Room.MeshId != null ? "with" : "without")} a scanned shape");
        }

        public override void OnDemoExit(CoreServices core)
        {
            core.RoomScan.Cancel();
            SetCompare(false);
            m_IsInside = false;
            core.RoomMesh.ShowRoom = false;
            core.RoomMesh.Viewed = null;
        }

        void Update()
        {
            if (m_Core == null)
                return;
            // The scan has a panel of its own.
            var scanning = m_Core.RoomScan.IsOpen;
            if (m_Panel.gameObject.activeSelf == scanning)
                m_Panel.gameObject.SetActive(!scanning);
            if (!scanning)
                UpdatePanel();
        }

        void UpdatePanel()
        {
            var room = m_Core.Room;
            Set(m_Status, Status(room.IsSupported, room.HasRoom, m_Core.RoomMesh.Viewed != null || room.MeshId != null, room.State, m_Core.RoomMesh.IsReady, m_Core.RoomMesh.IsLinedUp));
            UpdateRows();
            // Only where the user is can be lined up, or compared once it has been.
            var linedUp = m_Core.RoomMesh.IsLinedUp;
            m_LineUp.Interactable = room.MeshId != null && room.State != RoomState.Looking;
            m_Compare.Interactable = linedUp && m_IsInside;
            m_Walk.Interactable = m_IsInside || m_Core.RoomMesh.Viewed != null || room.MeshId != null;
            if (!linedUp)
                SetCompare(false);
            var label = !room.HasRoom ? "Scan my room" : room.State == RoomState.Recognized ? "Scan again" : "Scan another room";
            if (m_Scan.Text != label)
                m_Scan.Text = label;
        }

        static void Set(TMP_Text text, string words)
        {
            if (text.text != words)
                text.text = words;
        }

        // Public, for testing.
        public static string Status(bool supported, bool hasRoom, bool hasShape, RoomState state, bool ready, bool linedUp)
        {
            if (!supported && !hasRoom)
                return "Scanning a room only works on an iPhone with LiDAR.";
            if (!hasRoom)
                return "Scan your room first. Then you can walk around in it here.";
            if (!hasShape)
                return "Your saved room has no shape. That takes an iPhone with LiDAR.";
            if (!ready)
                return "Loading your room…";
            if (linedUp)
                return "This is your room. The walls and furniture are where the real ones are, but things may have moved since the scan.";
            return state == RoomState.Looking || state == RoomState.Recognized
                ? "Finding where you are in your room. Look around, and don't walk yet."
                : "Not lined up with where you are, so don't walk by it. Look slowly around the real room, floor too, and it lines up once it's recognized.";
        }

        // A page of the scans, newest first.
        void UpdateRows()
        {
            var room = m_Core.Room;
            var rooms = room.Rooms;
            var pages = Mathf.Max(1, (rooms.Count + k_Rows - 1) / k_Rows);
            m_Page %= pages;
            m_More.gameObject.SetActive(pages > 1);
            if (m_Deleting != null && Time.unscaledTime > m_DeleteUntil)
                m_Deleting = null;
            var shown = m_Core.RoomMesh.Viewed ?? room.Id;
            for (var i = 0; i < k_Rows; i++)
            {
                var at = rooms.Count - 1 - m_Page * k_Rows - i;
                var row = m_Rows[i];
                row.Group.SetActive(at >= 0);
                row.Id = at >= 0 ? rooms[at].id : null;
                if (at < 0)
                    continue;
                var label = row.Id == m_Deleting ? "Press delete again" : RowLabel(rooms[at].name, rooms[at].SavedAt.ToLocalTime(),
                    room.State == RoomState.Recognized && row.Id == room.Id, row.Id == shown);
                if (row.Show.Text != label)
                    row.Show.Text = label;
            }
        }

        // Public, for testing.
        public static string RowLabel(string name, DateTime scanned, bool here, bool shown) =>
            $"{name}, {scanned:d MMM}{(here ? ", you're here" : shown ? ", showing" : "")}";

        void Show(Row row)
        {
            m_Core.RoomMesh.Viewed = row.Id == m_Core.Room.Id ? null : row.Id;
            Debug.Log("[MyRoom] Showing another scan");
        }

        void Delete(Row row)
        {
            if (m_Deleting != row.Id)
            {
                m_Deleting = row.Id;
                m_DeleteUntil = Time.unscaledTime + k_ConfirmSeconds;
                return;
            }
            m_Deleting = null;
            if (m_Core.RoomMesh.Viewed == row.Id)
                m_Core.RoomMesh.Viewed = null;
            m_Core.Room.Delete(row.Id);
        }

        // The scan see-through over the camera's picture, to see that it lies on the real room.
        void SetCompare(bool on)
        {
            if (m_Core.RoomMesh.Compare == on)
                return;
            m_Core.RoomMesh.Compare = on;
            m_Core.Passthrough.SetPassthrough(on);
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("My Room Panel", transform, new Vector2(480f, 486f), k_Distance);
            // The rows are laid out around this far above the middle.
            const float up = 31f;
            m_Status = M3.Text("Status", m_Panel, "", M3Theme.Type.BodyLarge, new Vector2(0f, 156f + up), new Vector2(432f, 88f));
            for (var i = 0; i < k_Rows; i++)
            {
                var row = new Row();
                var group = WorldUi.CreateGroup($"Room {i + 1}", m_Panel);
                var y = 80f + up - 56f * i;
                row.Group = group.gameObject;
                row.Show = M3.Button("Show", group, "", M3Button.Variant.Tonal, new Vector2(-60f, y), () => Show(row), "home", 312f);
                M3.IconButton("Rename", group, "edit", M3Button.Variant.Tonal, new Vector2(132f, y), () => m_Core.Room.Rename(row.Id));
                M3.IconButton("Delete", group, "delete", M3Button.Variant.Tonal, new Vector2(192f, y), () => Delete(row));
                m_Rows[i] = row;
            }
            m_LineUp = M3.Button("Line up", m_Panel, "Line up", M3Button.Variant.Tonal, new Vector2(-116f, -98f + up), m_Core.Room.LookAgain, "my_location", 200f);
            m_Compare = M3.Button("Compare", m_Panel, "Compare", M3Button.Variant.Tonal, new Vector2(116f, -98f + up),
                () => SetCompare(!m_Core.RoomMesh.Compare), "visibility", 200f);
            m_Scan = M3.Button("Scan", m_Panel, "Scan my room", M3Button.Variant.Tonal, new Vector2(-88f, -160f + up), OpenScan, "radar", 256f);
            m_More = M3.Button("More", m_Panel, "More", M3Button.Variant.Tonal, new Vector2(140f, -160f + up), () => m_Page++, "chevron_right", 152f);
            m_Walk = M3.Button("Walk in", m_Panel, "Walk in", M3Button.Variant.Filled, new Vector2(0f, -222f + up), () => Walk(!m_IsInside), "home", 432f);
        }

        void OpenScan()
        {
            Walk(false);
            // The scan switches passthrough for itself, from what's on once the windows are back.
            m_Core.Demos.UpdateView();
            m_Core.RoomScan.Open(inViewer: true);
        }
    }
}
