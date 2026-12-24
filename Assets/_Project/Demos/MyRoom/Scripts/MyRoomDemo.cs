using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.MyRoom
{
    // The user's own room in VR, from the shape saved when they scanned it, at its real size. Once the room is recognized
    // the virtual walls and furniture stand on the real ones, so it can be walked around in. Elsewhere it's only to
    // look at, and says so, since the real walls are then somewhere else. Logs [MyRoom].
    public class MyRoomDemo : Demo
    {
        const float k_Distance = 1.5f;

        CoreServices m_Core;
        RectTransform m_Panel;
        TMP_Text m_Status;
        M3Button m_Scan;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            core.RoomMesh.ShowRoom = true;
            BuildPanel();
            UpdatePanel();
            Debug.Log($"[MyRoom] Ready, {(core.Room.MeshId != null ? "with" : "without")} a scanned shape");
        }

        public override void OnDemoExit(CoreServices core)
        {
            core.RoomScan.Cancel();
            core.RoomMesh.ShowRoom = false;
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
            Set(m_Status, Status(room.IsSupported, room.HasRoom, room.MeshId != null, room.State, m_Core.RoomMesh.IsReady, m_Core.RoomMesh.IsLinedUp));
            var label = room.HasRoom ? "Scan again" : "Scan my room";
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
                : "Your room, but not lined up with where you are. Don't walk by it: the real walls are somewhere else.";
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("My Room Panel", transform, new Vector2(440f, 208f), k_Distance);
            m_Status = M3.Text("Status", m_Panel, "", M3Theme.Type.BodyLarge, new Vector2(0f, 36f), new Vector2(392f, 88f));
            m_Scan = M3.Button("Scan", m_Panel, "Scan my room", M3Button.Variant.Tonal, new Vector2(0f, -56f), () => m_Core.RoomScan.Open(inViewer: true), "radar", 200f);
            WorldUi.PlaceInFront(m_Panel, m_Core.Head, k_Distance, -12f);
        }
    }
}
