using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // A virtual surrounding, such as a room, that passthrough hides so the camera image shows
    // instead. It can be in any scene, including a demo loaded after passthrough came on, which is
    // why PassthroughController finds these rather than holding a list. Goes on the environment's
    // root, which must be active when its scene loads.
    public class VirtualEnvironment : MonoBehaviour
    {
        static readonly List<VirtualEnvironment> s_All = new();
        static bool s_Hidden;
        static bool s_Replaced;
        static UnityEngine.SceneManagement.Scene s_Only;

        // Awake and OnDestroy rather than OnEnable and OnDisable, since hiding deactivates it.
        void Awake()
        {
            s_All.Add(this);
            if (!IsShown)
                gameObject.SetActive(false);
        }

        void OnDestroy() => s_All.Remove(this);

        bool IsShown => !s_Hidden && !s_Replaced && (!s_Only.IsValid() || gameObject.scene == s_Only);

        // Only this scene's, of those the open apps have.
        public static void ShowOnly(UnityEngine.SceneManagement.Scene scene)
        {
            s_Only = scene;
            ShowOrHide();
        }

        public static void SetAllHidden(bool hidden)
        {
            s_Hidden = hidden;
            ShowOrHide();
        }

        // The user's own room stands in its place (RoomMeshView).
        public static void SetReplaced(bool replaced)
        {
            if (s_Replaced == replaced)
                return;
            s_Replaced = replaced;
            ShowOrHide();
        }

        static void ShowOrHide()
        {
            foreach (var environment in s_All)
                environment.gameObject.SetActive(environment.IsShown);
        }
    }
}
