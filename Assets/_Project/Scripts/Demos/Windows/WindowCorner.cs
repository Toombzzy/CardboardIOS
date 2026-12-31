using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The small right angle just off a window's top left corner, which makes the window larger or smaller: look at it, pinch and pull. The
    // opposite corner stays where it is. PanelGrab sees the pinch, and WindowBadge has a circle that puts the usual size back. All in the window grows with
    // it (M3Canvas.Larger). A locked window, a full one, and the menus, whose size is a setting, don't show it. WorldUi.Panel adds one.
    public class WindowCorner : MonoBehaviour
    {
        public const float k_Smallest = 0.6f;
        public const float k_Largest = 2.2f;
        // In dp: how long and thick its two lines are, how far off the window, and what the gaze can hit around it.
        const float k_Long = 24f;
        const float k_Thick = 4f;
        const float k_Off = 7f;
        const float k_Target = 46f;
        const float k_FadeSeconds = 0.12f;
        // Pulled less than this share of the size it stays as it is, and how fast it follows then: a hand near the face moves a window far away a lot.
        const float k_Slack = 0.02f;
        const float k_FollowSeconds = 0.07f;

        RectTransform m_Window;
        M3Canvas m_Canvas;
        PanelGrab m_Grab;
        Image m_Target;
        Image[] m_Lines;
        float m_Bright;

        // While it's pulled: the window's plane, where on it the pinch began, the corner that stays, the way to this one and how far that was, and the size then.
        Plane m_Plane;
        Vector3 m_From;
        Vector3 m_Fixed;
        Vector3 m_Way;
        float m_Far;
        float m_Began;
        bool m_Moved;

        public bool IsHeld { get; private set; }

        public static WindowCorner Add(RectTransform window, PanelGrab grab)
        {
            var target = M3.Surface("Resize", window, Vector2.zero, Vector2.one * k_Target, Color.clear, 0f, raycastTarget: true);
            var rect = target.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            // Hardly over the window, where its own buttons may be.
            rect.anchoredPosition = new Vector2(-1f, 1f) * (k_Target / 2f - 6f);
            var corner = target.gameObject.AddComponent<WindowCorner>();
            corner.m_Window = window;
            corner.m_Canvas = window.GetComponent<M3Canvas>();
            corner.m_Grab = grab;
            corner.m_Target = target;
            corner.m_Lines = new[] { Line(new Vector2(k_Long, k_Thick)), Line(new Vector2(k_Thick, k_Long)) };
            corner.Show(0f);
            return corner;

            Image Line(Vector2 size)
            {
                var line = M3.Surface("Line", rect, Vector2.zero, size, Color.white, k_Thick / 2f);
                // From the target's lower right, which is 6 dp inside the window's corner.
                line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(1f, 0f);
                var outer = new Vector2(-6f - k_Off - k_Thick, 6f + k_Off + k_Thick);
                line.rectTransform.anchoredPosition = outer + new Vector2(size.x, -size.y) / 2f;
                return line;
            }
        }

        public static bool IsOn(GameObject target) => target != null && target.GetComponent<WindowCorner>() != null;

        // Where the window's middle goes for the corner at the bottom right to stay. Public, for testing.
        public static Vector3 Middle(Vector3 corner, Quaternion rotation, Vector2 size, float metersPerDp) =>
            corner + rotation * new Vector3(-size.x, size.y) * (metersPerDp / 2f);

        // hand: from the head.
        public void Begin(Vector3 head, Vector3 hand)
        {
            m_Plane = new Plane(m_Window.forward, m_Window.position);
            if (!m_Plane.Raycast(new Ray(head, hand), out var far))
                return;
            var half = m_Window.rect.size * m_Canvas.Meters(1f) / 2f;
            m_From = head + hand.normalized * far;
            m_Fixed = m_Window.position + m_Window.rotation * new Vector3(half.x, -half.y);
            m_Way = m_Window.rotation * new Vector3(-half.x, half.y).normalized;
            m_Far = 2f * half.magnitude;
            m_Began = m_Canvas.Larger;
            m_Moved = false;
            IsHeld = true;
        }

        public void Pull(Vector3 head, Vector3 hand, float deltaTime)
        {
            if (!m_Plane.Raycast(new Ray(head, hand), out var far))
                return;
            var by = Vector3.Dot(head + hand.normalized * far - m_From, m_Way) / m_Far;
            m_Moved |= Mathf.Abs(by) > k_Slack;
            if (!m_Moved)
                return;
            var to = Mathf.Clamp(m_Began * (1f + by), k_Smallest, k_Largest);
            Resize(Mathf.Lerp(m_Canvas.Larger, to, 1f - Mathf.Exp(-deltaTime / k_FollowSeconds)));
        }

        // Returns whether its size was changed.
        public bool LetGo()
        {
            var moved = IsHeld && m_Moved;
            IsHeld = false;
            if (moved)
                Debug.Log($"[Demos] {m_Window.name} is {m_Canvas.Larger:F2} times its usual size");
            return moved;
        }

        // The usual size, with the same corner staying.
        public void Reset()
        {
            LetGo();
            if (m_Canvas == null)
                return;
            var half = m_Window.rect.size * m_Canvas.Meters(1f) / 2f;
            m_Fixed = m_Window.position + m_Window.rotation * new Vector3(half.x, -half.y);
            Resize(1f);
        }

        void Resize(float larger)
        {
            m_Canvas.Larger = larger;
            m_Window.position = Middle(m_Fixed, m_Window.rotation, m_Window.rect.size, m_Canvas.Meters(1f));
        }

        void OnDisable() => LetGo();

        void LateUpdate()
        {
            var core = CoreServices.Instance;
            if (core == null)
                return;
            var shown = !m_Grab.IsLocked && !m_Grab.PlacedByOwner && (core.Demos == null || !core.Demos.IsFull(gameObject.scene));
            if (m_Target.raycastTarget != shown)
            {
                m_Target.raycastTarget = shown;
                foreach (var line in m_Lines)
                    line.enabled = shown;
            }
            var bright = Mathf.MoveTowards(m_Bright, shown && (IsHeld || core.Gaze.Target == gameObject) ? 1f : 0f, Time.unscaledDeltaTime / k_FadeSeconds);
            if (bright != m_Bright)
                Show(bright);
        }

        void Show(float bright)
        {
            m_Bright = bright;
            foreach (var line in m_Lines)
                line.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.38f, 0.95f, bright));
        }
    }
}
