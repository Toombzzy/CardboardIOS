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
        M3Button m_Save;
        GapCards m_Gaps;
        readonly Row[] m_Rows = new Row[k_Rows];
        int m_Page;
        // Whether Compare went into the room itself, and so leaves it again.
        bool m_CameToCompare;
        string m_Deleting;
        float m_DeleteUntil;

        public override AppView View => m_IsInside ? AppView.Immersive : AppView.Window;

        // Into the room, or back to the windows.
        void Walk(bool inside)
        {
            if (m_IsInside == inside)
                return;
            SetCompare(false);
            m_CameToCompare = false;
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
            if (m_Gaps != null)
                Destroy(m_Gaps.gameObject);
            m_Gaps = null;
            core.RoomScan.Cancel();
            SetCompare(false);
            m_IsInside = false;
            m_CameToCompare = false;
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
            UpdateGaps(scanning);
        }

        // On the walls themselves, so only in the room, or over the real one while it's the tidy copy that shows.
        void UpdateGaps(bool scanning)
        {
            var view = m_Core.RoomMesh;
            if (m_Gaps == null)
                m_Gaps = new GameObject("Gaps").AddComponent<GapCards>();
            var shows = view.TryGetShown(out var place) && !scanning && m_IsInside && view.IsTidy && !view.IsChanging;
            m_Gaps.Show(shows ? view.Gaps : null, view.Compare, place, m_Core.Head.position, view.Choose);
        }

        void UpdatePanel()
        {
            var room = m_Core.Room;
            var view = m_Core.RoomMesh;
            // The numbers a few times a second, as words made every frame are garbage.
            if (Time.unscaledTime < m_ToldUntil)
                Set(m_Status, m_Told);
            else if (!view.Compare || !view.IsLinedUp || Time.frameCount % 15 == 0)
                Set(m_Status, view.Compare && view.IsLinedUp
                ? CompareStatus(view.IsTidy, view.IsChanging, room.LastCheck.share, room.LastCheck.off, Time.unscaledTime - room.LastCheck.at)
                : m_IsInside && view.IsReady && !view.IsChanging && GapCards.Unanswered(view.Gaps) is > 0 and var gaps ? GapStatus(gaps, view.IsLinedUp)
                : Status(room.IsSupported, room.HasRoom, view.Viewed != null || room.MeshId != null, room.State, view.IsReady, view.IsLinedUp));
            UpdateRows();
            // Only where the user is can be lined up, or compared once it has been.
            var linedUp = m_Core.RoomMesh.IsLinedUp;
            m_LineUp.Interactable = room.MeshId != null && room.State != RoomState.Looking;
            m_Compare.Interactable = linedUp;
            m_Save.Interactable = !m_IsSaving && (view.Viewed != null || room.MeshId != null);
            var next = CompareLabel(view.Compare, view.Tidy == true);
            if (m_Compare.Text != next)
                m_Compare.Text = next;
            m_Walk.Interactable = m_IsInside || m_Core.RoomMesh.Viewed != null || room.MeshId != null;
            if (!linedUp && view.Compare)
                EndCompare();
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

        // Public, for testing.
        public static string GapStatus(int gaps, bool linedUp) =>
            (gaps == 1 ? "One orange place in the walls wasn't scanned. Pinch Fill if it's solid, or Leave open if it's a doorway or window."
                : $"{gaps} orange places in the walls weren't scanned. Pinch Fill where it's solid, or Leave open for doorways and windows.")
            + (linedUp ? "" : " Not lined up, so don't walk by it.");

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

        // For a CAD program, by way of the Files app.
        async void SaveFile()
        {
            var id = m_Core.RoomMesh.Viewed ?? m_Core.Room.Id;
            RoomStore.Info shown = null;
            foreach (var room in m_Core.Room.Rooms)
                if (room.id == id)
                    shown = room;
            if (m_IsSaving || shown == null)
                return;
            m_IsSaving = true;
            Tell("Saving a 3D file of this room…");
            var file = await m_Core.Room.SaveObj(shown.id, shown.name);
            m_IsSaving = false;
            Tell(file != null ? $"Saved as {file}. It's in the Files app: On My iPhone, Extruded Reality, Rooms." : "This room couldn't be saved as a 3D file.");
        }

        void Tell(string words)
        {
            m_Told = words;
            m_ToldUntil = Time.unscaledTime + k_ToldSeconds;
        }

        const float k_ToldSeconds = 8f;
        string m_Told;
        float m_ToldUntil;
        bool m_IsSaving;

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

        // Public, for testing.
        public static string CompareLabel(bool comparing, bool tidy) => !comparing ? "Tidy copy" : tidy ? "Raw scan" : "Hide";

        // What's shown over the real room, and how well the scan fits what LiDAR sees now. The tidy copy goes wherever the scan does. Public, for testing.
        public static string CompareStatus(bool tidy, bool changing, float share, float off, float secondsAgo)
        {
            if (changing)
                return "Getting the other one ready…";
            var shown = tidy ? "The tidy copy, over your real room." : "The scan as it was measured, over your real room.";
            return shown + (secondsAgo < 3f ? $" Checked live: {Mathf.RoundToInt(share * 100f)}% of what the camera sees fits, corrected by {off * 100f:F1} cm."
                : " Look around the room, so it can be checked.");
        }

        // The tidy copy, then the scan it was made from, then neither.
        void NextCompare()
        {
            var view = m_Core.RoomMesh;
            if (!view.Compare)
            {
                if (!m_IsInside)
                {
                    Walk(true);
                    m_CameToCompare = true;
                    // Going in turns the camera's picture off, which has to be before it's turned on here.
                    m_Core.Demos.UpdateView();
                }
                view.Tidy = true;
                SetCompare(true);
            }
            else if (view.Tidy == true)
            {
                view.Tidy = false;
            }
            else
            {
                EndCompare();
            }
            Debug.Log($"[MyRoom] Over the real room: {(!view.Compare ? "nothing" : view.Tidy == true ? "the tidy copy" : "the scan")}");
        }

        // Back to where it was started from.
        void EndCompare()
        {
            if (!m_CameToCompare)
            {
                SetCompare(false);
                return;
            }
            Walk(false);
            // At once, or the room in VR shows for a moment in between.
            m_Core.Demos.UpdateView();
        }

        // The room's shape see-through over the camera's picture, to see that it lies on the real room.
        void SetCompare(bool on)
        {
            if (!on)
                m_Core.RoomMesh.Tidy = null;
            if (m_Core.RoomMesh.Compare == on)
                return;
            m_Core.RoomMesh.Compare = on;
            m_Core.Passthrough.SetPassthrough(on);
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("My Room Panel", transform, WorldUi.WindowSize, k_Distance);
            // What to do on the left, the scans on the right.
            const float left = -184f;
            m_Status = M3.Text("Status", m_Panel, "", M3Theme.Type.BodyLarge, new Vector2(left, 112f), new Vector2(312f, 136f));
            for (var i = 0; i < k_Rows; i++)
            {
                var row = new Row();
                var group = WorldUi.CreateGroup($"Room {i + 1}", m_Panel);
                var y = 132f - 68f * i;
                row.Group = group.gameObject;
                row.Show = M3.Button("Show", group, "", M3Button.Variant.Tonal, new Vector2(101f, y), () => Show(row), "home", 226f);
                M3.IconButton("Rename", group, "edit", M3Button.Variant.Tonal, new Vector2(250f, y), () => m_Core.Room.Rename(row.Id));
                M3.IconButton("Delete", group, "delete", M3Button.Variant.Tonal, new Vector2(314f, y), () => Delete(row));
                m_Rows[i] = row;
            }
            m_LineUp = M3.Button("Line up", m_Panel, "Line up", M3Button.Variant.Tonal, new Vector2(left - 80f, -4f), m_Core.Room.LookAgain, "my_location", 152f);
            m_Compare = M3.Button("Compare", m_Panel, "Tidy copy", M3Button.Variant.Tonal, new Vector2(left + 80f, -4f), NextCompare, "visibility", 152f);
            m_Scan = M3.Button("Scan", m_Panel, "Scan my room", M3Button.Variant.Tonal, new Vector2(left, -72f), OpenScan, "radar", 312f);
            m_Save = M3.Button("Save 3D file", m_Panel, "Save a 3D file", M3Button.Variant.Tonal, new Vector2(165f, -72f), SaveFile, "view_in_ar", 354f);
            m_More = M3.Button("More", m_Panel, "More", M3Button.Variant.Tonal, new Vector2(165f, -140f), () => m_Page++, "chevron_right", 354f);
            m_Walk = M3.Button("Walk in", m_Panel, "Walk in", M3Button.Variant.Filled, new Vector2(left, -140f), () => Walk(!m_IsInside), "home", 312f);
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
