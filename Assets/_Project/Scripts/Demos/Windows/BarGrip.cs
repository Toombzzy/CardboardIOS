using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // What a window is moved by: the bar under it, anywhere between its buttons, and a strip around it with a short line in it, as under a page on an iPhone.
    // Looking at any of that brightens the line, so it's plain that a pinch now takes hold of the window (PanelGrab). WorldUi.Bar adds one.
    public class BarGrip : MonoBehaviour
    {
        // In dp: how far it reaches over the bar, which is up to the window, beside it and under it; and the line.
        public const float k_Over = 10f;
        public const float k_Beside = 12f;
        public const float k_Under = 24f;
        static readonly Vector2 k_Line = new(150f, 5f);
        static readonly Vector2 k_LineHeld = new(190f, 6f);
        const float k_FadeSeconds = 0.12f;

        Image m_Line;
        PanelGrab m_Grab;
        float m_Bright;
        // Shorter on a bar that stands beside its window.
        float m_Long = 1f;

        public static void Add(RectTransform bar, PanelGrab grab)
        {
            // Clear, and behind the buttons, but the gaze stops at it.
            var area = M3.Surface("Grip", bar, Vector2.zero, Vector2.zero, Color.clear, 0f, raycastTarget: true).rectTransform;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(-k_Beside, -k_Under);
            area.offsetMax = new Vector2(k_Beside, k_Over);
            area.SetAsFirstSibling();
            var grip = area.gameObject.AddComponent<BarGrip>();
            grip.m_Grab = grab;
            grip.m_Long = Mathf.Min(1f, bar.rect.width * 0.6f / k_LineHeld.x);
            grip.m_Line = M3.Surface("Line", area, Vector2.zero, k_Line, Color.white, k_Line.y / 2f);
            var line = grip.m_Line.rectTransform;
            line.anchorMin = line.anchorMax = new Vector2(0.5f, 0f);
            line.anchoredPosition = new Vector2(0f, k_Under / 2f - 1f);
            grip.Show(0f);
        }

        // Whether a pinch on this would move a window by its bar: on the bar or the strip around it. PanelGrab sees to it that it's no button.
        public static bool IsOn(GameObject target) => target != null && target.GetComponentInParent<WindowBar>() != null;

        void LateUpdate()
        {
            var core = CoreServices.Instance;
            if (core == null || m_Grab == null)
                return;
            var target = core.Gaze.Target;
            var isOn = !m_Grab.IsLocked && (m_Grab.IsHeld || IsOn(target) && PanelGrab.IsEmptyPart(target, m_Grab.transform));
            var bright = Mathf.MoveTowards(m_Bright, isOn ? 1f : 0f, Time.unscaledDeltaTime / k_FadeSeconds);
            if (bright != m_Bright)
                Show(bright);
        }

        void Show(float bright)
        {
            m_Bright = bright;
            m_Line.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.28f, 0.95f, bright));
            m_Line.rectTransform.sizeDelta = Vector2.Scale(Vector2.Lerp(k_Line, k_LineHeld, bright), new Vector2(m_Long, 1f));
        }
    }
}
