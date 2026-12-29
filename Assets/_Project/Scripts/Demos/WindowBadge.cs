using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The small gray circles above a window's top right corner, flat with the window: the one at the corner makes an app's
    // window full screen, or puts it back (DemoManager.ToggleFull), and the one to its left closes it. A panel that can't be full
    // screen only has the second, at the corner. They're faint until they're looked at. WorldUi.Panel gives one to every panel, and closing then closes the app the panel belongs to, unless Closing says
    // otherwise. It also shows whether the window is the one in use: the others are a little faint (DemoManager.Shown).
    public class WindowBadge : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // In dp: the circle, what the gaze can hit around it, and how far above the window's edge its middle is.
        const float k_Size = 28f;
        const float k_Target = 48f;
        const float k_Above = 26f;
        // From one circle's middle to the next.
        const float k_Apart = 48f;
        const float k_FadeSeconds = 0.2f;
        static readonly Color k_Gray = new(0.62f, 0.62f, 0.65f, 0.38f);
        static readonly Color k_LookedAt = new(0.82f, 0.82f, 0.85f, 0.95f);
        static readonly Color k_Cross = new(0.1f, 0.1f, 0.12f, 0.45f);

        Image m_Circle;
        TMP_Text m_Icon;
        RectTransform m_Window;
        RectTransform m_Rect;
        // The other circle, on the one that closes; and whether this is that other.
        WindowBadge m_Full;
        bool m_IsFull;
        M3Fade m_Fade;
        bool m_LookedAt;
        float m_Bright;

        // What a pinch on it does, instead of closing the app.
        public System.Action Closing { get; set; }

        // Whether this is the circle that makes the window full screen.
        public bool IsFullScreen => m_IsFull;

        // Returns the one that closes. canFill: with the full screen one too.
        public static WindowBadge Add(RectTransform window, System.Action closing = null, bool canFill = false)
        {
            var badge = Circle(window, "Close Window", "close");
            badge.Closing = closing;
            badge.m_Fade = window.GetComponent<M3Fade>();
            if (canFill)
            {
                badge.m_Full = Circle(window, "Full Screen", "fullscreen");
                badge.m_Full.m_IsFull = true;
                badge.ShowFull(true);
            }
            return badge;
        }

        static WindowBadge Circle(RectTransform window, string name, string icon)
        {
            var target = M3.Surface(name, window, new Vector2(-k_Size / 2f - 4f, k_Above), Vector2.one * k_Target, Color.clear,
                M3Theme.k_ShapeFull, raycastTarget: true);
            // Goes with the corner, whatever size the window is.
            var rect = target.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.anchoredPosition = new Vector2(-k_Size / 2f - 4f, k_Above);
            var badge = target.gameObject.AddComponent<WindowBadge>();
            badge.m_Window = window;
            badge.m_Rect = rect;
            badge.m_Circle = M3.Surface("Circle", rect, Vector2.zero, Vector2.one * k_Size, k_Gray, M3Theme.k_ShapeFull);
            badge.m_Icon = M3.Icon("Icon", rect, icon, 16f, Vector2.zero, k_Cross);
            var button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = target;
            button.onClick.AddListener(badge.Press);
            return badge;
        }

        // The one that closes makes room for the other at the corner.
        void ShowFull(bool shown)
        {
            if (m_Full.gameObject.activeSelf != shown)
                m_Full.gameObject.SetActive(shown);
            m_Rect.anchoredPosition = new Vector2(-k_Size / 2f - 4f - (shown ? k_Apart : 0f), k_Above);
        }

        void Press()
        {
            if (!m_IsFull)
                Close();
            else if (CoreServices.Instance != null)
                CoreServices.Instance.Demos.ToggleFull(m_Window);
        }

        void Close()
        {
            Debug.Log($"[Demos] {m_Window.name} closed with its circle");
            if (Closing != null)
                Closing();
            else if (CoreServices.Instance != null)
                CoreServices.Instance.Demos.Close(gameObject.scene);
        }

        public void OnPointerEnter(PointerEventData eventData) => m_LookedAt = true;

        public void OnPointerExit(PointerEventData eventData) => m_LookedAt = false;

        void OnDisable() => m_LookedAt = false;

        void Update()
        {
            var bright = Mathf.MoveTowards(m_Bright, m_LookedAt ? 1f : 0f, Time.unscaledDeltaTime / k_FadeSeconds);
            if (bright != m_Bright)
            {
                m_Bright = bright;
                m_Circle.color = Color.Lerp(k_Gray, k_LookedAt, bright);
                m_Icon.color = Color.Lerp(k_Cross, Color.black, bright);
            }
            var core = CoreServices.Instance;
            if (core == null || core.Demos == null)
                return;
            if (m_Full != null)
                ShowFull(core.Demos.CanFill(gameObject.scene));
            if (m_IsFull)
            {
                var icon = M3Icons.Glyph(core.Demos.IsFull(gameObject.scene) ? "fullscreen_exit" : "fullscreen");
                if (m_Icon.text != icon)
                    m_Icon.text = icon;
            }
            if (m_Fade != null)
                m_Fade.Strength = Mathf.MoveTowards(m_Fade.Strength, core.Demos.Shown(gameObject.scene), Time.unscaledDeltaTime / k_FadeSeconds);
        }
    }
}
