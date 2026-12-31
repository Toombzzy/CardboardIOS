using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Says when the user's hand is in front of a window, so that the camera's picture of it is drawn over that (HandCover): in the camera's view, with a hand of the user's own that's
    // tracked and nearer than the window. It fades in and out, so a hand that's lost for a moment doesn't flash. Without a hand over a window it costs nothing. The Hands
    // over windows setting turns it off.
    public class HandOverWindows : MonoBehaviour
    {
        const float k_FadeSeconds = 0.12f;
        // How much nearer than the window the palm has to be, in meters, and how much less once it is.
        public const float k_Nearer = 0.05f;
        const float k_StillNearer = 0.02f;

        CoreServices m_Core;
        float m_Shown;
        bool m_Is;
        bool m_Wants;

        public void Initialize(CoreServices core) => m_Core = core;

        void OnDisable()
        {
            m_Shown = 0f;
            m_Is = false;
            Tell();
        }

        int m_Logged = -1;

        // So the session's log tells which of them were on when it ran well or badly.
        void LogSwitches()
        {
            var on = (VisionSettings.RealDepth.On ? 1 : 0) + (VisionSettings.HandsOverWindows.On ? 2 : 0) + (VisionSettings.RealInFront.On ? 4 : 0) +
                     (VisionSettings.HandPush.On ? 8 : 0) + (VisionSettings.ThingShadows.On ? 16 : 0) + (VisionSettings.HideBehind.On ? 32 : 0) + (VisionSettings.TidyRoom.On ? 64 : 0);
            if (on == m_Logged)
                return;
            m_Logged = on;
            Debug.Log($"[Settings] Spatial: real depth {VisionSettings.RealDepth.On}, hands over windows {VisionSettings.HandsOverWindows.On}, real in front {VisionSettings.RealInFront.On}, " +
                      $"push {VisionSettings.HandPush.On}, shadows {VisionSettings.ThingShadows.On}, hide behind {VisionSettings.HideBehind.On}, tidy room {VisionSettings.TidyRoom.On}");
        }

        void Update()
        {
            LogSwitches();
            var tracker = m_Core.HandTracker;
            var tracked = VisionSettings.HandsOverWindows.On && m_Core.Passthrough.IsLive && tracker.isActiveAndEnabled && tracker.IsTracking && m_Core.HandRig.IsUsersHand;
            m_Is = tracked && IsOver(tracker.Joints[9], m_Core.Head.position, m_Is);
            m_Shown = Mathf.MoveTowards(m_Shown, m_Is ? 1f : 0f, Time.unscaledDeltaTime / k_FadeSeconds);
            Tell();
        }

        void Tell()
        {
            var wants = m_Shown > 0f;
            if (wants != m_Wants)
            {
                m_Wants = wants;
                if (wants)
                    RealThings.Want();
                else
                    RealThings.LetGo();
            }
            if (m_Core != null && m_Core.Passthrough != null)
                m_Core.Passthrough.CoverWindows(m_Core.HandTracker.Joints, m_Shown);
        }

        // Whether a palm there is in front of a window as seen from the eyes, or so near its edge that fingers may be. Every window it's over has to be behind it.
        static bool IsOver(Vector3 palm, Vector3 eyes, bool was)
        {
            var way = palm - eyes;
            var far = way.magnitude;
            if (far < 1e-3f)
                return false;
            var over = false;
            foreach (var canvas in GazeCanvas.Active)
            {
                // Menus don't have one of their own, and stay in front.
                if (!canvas.TryGetComponent<PanelGrab>(out var grab) || grab.PlacedByOwner || !GazePointer.TryBeside(new Ray(eyes, way / far), (RectTransform)canvas.transform, out var window))
                    continue;
                if (!IsNearer(far, window, was))
                    return false;
                over = true;
            }
            return over;
        }

        // Public, for testing.
        public static bool IsNearer(float hand, float window, bool was) => hand < window - (was ? k_StillNearer : k_Nearer);
    }
}
