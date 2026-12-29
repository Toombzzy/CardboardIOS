using UnityEngine;

namespace CardboardXR.Demos.MyRoom
{
    // Scan My Room in the app library: opens the scan (RoomScanScreen), in the viewer or, in the phone view, with the phone
    // in the hand. With the room's shape saved it goes on to My Room, while the room is still recognized, and otherwise back to where the user was. It has no window of its own (RoomScanPanel). Logs [ScanRoom].
    public class ScanRoomDemo : Demo
    {
        // Its ID in the catalog (MyRoomSetup).
        const string k_MyRoom = "my-room";

        CoreServices m_Core;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            core.RoomScan.Closed += OnClosed;
            // By touch the hand isn't needed, and following it is most of the app's heat.
            if (core.Rig.IsMono)
                core.HandTracker.enabled = false;
            core.RoomScan.Open(inViewer: true);
        }

        public override void OnDemoExit(CoreServices core)
        {
            core.RoomScan.Closed -= OnClosed;
            core.RoomScan.Cancel();
        }

        void OnClosed(bool saved)
        {
            Debug.Log($"[ScanRoom] Closed, {(saved ? "with a room saved" : "nothing saved")}");
            m_Core.Demos.Close(this);
            var catalog = m_Core.Demos.Catalog;
            if (saved && m_Core.Room.MeshId != null && catalog.TryGet(catalog.IndexOf(k_MyRoom), out var myRoom))
                m_Core.Demos.Enter(myRoom);
        }
    }
}
