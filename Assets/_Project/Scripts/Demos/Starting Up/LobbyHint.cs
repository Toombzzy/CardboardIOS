using UnityEngine;

namespace CardboardXR.Demos
{
    // Has the user's own room stand in for the lobby's while the lobby is there. The line of guidance that was here is LobbyFlow's now, shown once as the app starts; the
    // name stays, as the lobby's scene has it.
    public class LobbyHint : MonoBehaviour
    {
        void Start() => StandInMyRoom(true);

        void OnDestroy() => StandInMyRoom(false);

        // The user's own room is the lobby's, once it's been scanned and recognized.
        static void StandInMyRoom(bool on)
        {
            if (CoreServices.Instance != null && CoreServices.Instance.RoomMesh != null)
                CoreServices.Instance.RoomMesh.StandIn = on;
        }
    }
}
