using UnityEngine;

namespace CardboardXR.Demos.MyRoom
{
    // Scan My Room in the app library: opens the scan's screen (RoomScanScreen), which is used with the phone in the
    // hand, and goes back to the lobby when it closes. Logs [ScanRoom].
    public class ScanRoomDemo : Demo
    {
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
            m_Core.Demos.ExitToLobby();
        }
    }
}
