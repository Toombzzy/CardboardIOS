using UnityEngine;

namespace CardboardXR.Demos.MyRoom
{
    // Scan My Room in the app library: opens the scan's screen (RoomScanScreen), which is used with the phone in the
    // hand. With the room's shape saved it goes on to My Room, while the room is still recognized, and otherwise back to the lobby. Logs [ScanRoom].
    public class ScanRoomDemo : Demo
    {
        // Its ID in the catalog (MyRoomSetup).
        const string k_MyRoom = "my-room";

        CoreServices m_Core;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            core.RoomScan.Closed += OnClosed;
            core.RoomScan.Open();
        }

        public override void OnDemoExit(CoreServices core) => core.RoomScan.Closed -= OnClosed;

        void OnClosed(bool saved)
        {
            Debug.Log($"[ScanRoom] Closed, {(saved ? "with a room saved" : "nothing saved")}");
            var catalog = m_Core.Demos.Catalog;
            if (saved && m_Core.Room.MeshId != null && catalog.TryGet(catalog.IndexOf(k_MyRoom), out var myRoom))
                m_Core.Demos.Enter(myRoom);
            else
                m_Core.Demos.ExitToLobby();
        }
    }
}
