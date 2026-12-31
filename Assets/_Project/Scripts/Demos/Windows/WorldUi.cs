using CardboardXR.Interaction;
using CardboardXR.Stereo;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Helpers for demos that build their panels at runtime with the Material kit (CardboardXR.UI.M3):
    // a panel the gaze pointer works (look, then pinch or tap the screen), laid out in dp, that a pinch
    // can carry (PanelGrab) or make larger (WindowCorner), its arrows raise or lower (WindowLift) and its corner's circles close or make full screen (WindowBadge), and where to put it.
    public static class WorldUi
    {
        const int k_SortingOrder = -1;
        // Every app's window is as large as the app library (AppLibrary.Size), in dp, with barely an edge around what's in it and hardly rounded corners.
        // Its buttons are in a bar under it (Bar), as the library's are.
        public const float k_WindowWidth = 724f;
        public const float k_WindowHeight = 386f;
        public const float k_Edge = 4f;
        public const float k_Radius = 6f;
        public static readonly Vector2 WindowSize = new(k_WindowWidth, k_WindowHeight);
        // What's inside the edge.
        public const float k_InnerWidth = k_WindowWidth - 2f * k_Edge;
        public const float k_InnerHeight = k_WindowHeight - 2f * k_Edge;
        const float k_BarGap = 10f;
        // Room for the corner that makes the window larger (WindowCorner).
        const float k_SideGap = 20f;

        // A Material panel the gaze works, laid out in dp at its distance (see M3Canvas): a rounded surface
        // that stops the gaze, the surface container by default. Seen from the front, as GazeCanvas expects.
        public static RectTransform Panel(string name, Transform parent, Vector2 sizeDp, float distance, Color? color = null,
            float radius = k_Radius)
        {
            var panel = M3.Canvas(name, parent, sizeDp, distance, color ?? M3Theme.SurfaceContainer, radius);
            panel.gameObject.AddComponent<M3Backdrop>();
            panel.gameObject.AddComponent<GazeCanvas>();
            // Drawn before the settings panel, the pointer and the hand, which would otherwise show through it.
            panel.GetComponent<Canvas>().sortingOrder = k_SortingOrder;
            var grab = panel.gameObject.AddComponent<PanelGrab>();
            panel.gameObject.AddComponent<WindowShadow>();
            grab.Corner = WindowCorner.Add(panel, grab);
            grab.Lift = WindowLift.Add(panel, grab, WindowBadge.Add(panel, canFill: true));
            return panel;
        }

        // A surface of its own just under a window, for its buttons, that goes with its lower edge whatever size the window is.
        public static RectTransform Bar(string name, RectTransform window, float height, float width = k_WindowWidth)
        {
            var bar = M3.Surface(name, window, Vector2.zero, new Vector2(width, height), M3Theme.SurfaceContainerHigh, k_Radius, raycastTarget: true).rectTransform;
            bar.gameObject.AddComponent<M3Backdrop>();
            bar.gameObject.AddComponent<M3Window>().SetRadius(k_Radius);
            bar.gameObject.AddComponent<WindowBar>();
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, -k_BarGap - height / 2f);
            Grip(bar, window);
            return bar;
        }

        // The same standing at a window's left, for its buttons one under another. It moves the window too, but the line that shows that is under the window.
        public static RectTransform SideBar(string name, RectTransform window, Vector2 size)
        {
            var bar = M3.Surface(name, window, Vector2.zero, size, M3Theme.SurfaceContainerHigh, k_Radius, raycastTarget: true).rectTransform;
            bar.gameObject.AddComponent<M3Backdrop>();
            bar.gameObject.AddComponent<M3Window>().SetRadius(k_Radius);
            bar.gameObject.AddComponent<WindowBar>().IsBeside = true;
            bar.anchorMin = bar.anchorMax = new Vector2(0f, 0.5f);
            bar.anchoredPosition = new Vector2(-k_SideGap - size.x / 2f, 0f);
            return bar;
        }

        static void Grip(RectTransform bar, RectTransform window)
        {
            // The menus over the palm's toolbar are moved by that together, and have no line of their own.
            if (window.TryGetComponent<PanelGrab>(out var grab))
                BarGrip.Add(bar, grab);
        }

        // Puts a panel ahead of the head at a distance, turned yawDegrees from where it faces and
        // pitchDegrees above (+) or below (-) the eyes, facing it.
        public static void PlaceInFront(RectTransform panel, Transform head, float distance, float pitchDegrees, float yawDegrees = 0f)
        {
            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            var yaw = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat.normalized) : Quaternion.identity;
            var position = head.position + yaw * Quaternion.Euler(-pitchDegrees, yawDegrees, 0f) * Vector3.forward * distance;
            var movedBy = Vector3.Distance(panel.position, position);
            panel.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position, Vector3.up));
            if (panel.TryGetComponent<PanelGrab>(out var grab))
                grab.PutInFront(head);
            if (movedBy > 0.01f)
                Stability.Report(StabilityEvent.ScreenMoved, movedBy, $"{panel.name} put in front");
        }

        // An empty area to group elements, such as one page of a panel.
        public static RectTransform CreateGroup(string name, RectTransform parent) => M3.Group(name, parent);
    }
}
