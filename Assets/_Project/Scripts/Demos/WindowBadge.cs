using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The small gray circle above a window's top right corner, flat with the window, which closes it. It's faint until it's
    // looked at. WorldUi.Panel gives one to every panel, and closing then closes the app the panel belongs to, unless Closing says
    // otherwise. It also shows whether the window is the one in use: the others are a little faint (DemoManager.Shown).
    public class WindowBadge : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // In dp: the circle, what the gaze can hit around it, and how far above the window's edge its middle is.
        const float k_Size = 28f;
        const float k_Target = 48f;
        const float k_Above = 26f;
        const float k_FadeSeconds = 0.2f;
        static readonly Color k_Gray = new(0.62f, 0.62f, 0.65f, 0.38f);
        static readonly Color k_LookedAt = new(0.82f, 0.82f, 0.85f, 0.95f);
        static readonly Color k_Cross = new(0.1f, 0.1f, 0.12f, 0.45f);

        Image m_Circle;
        TMP_Text m_Icon;
        RectTransform m_Window;
        M3Fade m_Fade;
        bool m_LookedAt;
        float m_Bright;

        // What a pinch on it does, instead of closing the app.
        public System.Action Closing { get; set; }

        public static WindowBadge Add(RectTransform window, System.Action closing = null)
        {
            var target = M3.Surface("Close Window", window, new Vector2(-k_Size / 2f - 4f, k_Above), Vector2.one * k_Target, Color.clear,
                M3Theme.k_ShapeFull, raycastTarget: true);
            // Goes with the corner, whatever size the window is.
            var rect = target.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.anchoredPosition = new Vector2(-k_Size / 2f - 4f, k_Above);
            var badge = target.gameObject.AddComponent<WindowBadge>();
            badge.m_Window = window;
            badge.m_Fade = window.GetComponent<M3Fade>();
            badge.Closing = closing;
            badge.m_Circle = M3.Surface("Circle", rect, Vector2.zero, Vector2.one * k_Size, k_Gray, M3Theme.k_ShapeFull);
            badge.m_Icon = M3.Icon("Icon", rect, "close", 16f, Vector2.zero, k_Cross);
            var button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = target;
            button.onClick.AddListener(badge.Close);
            return badge;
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
            if (m_Fade != null && core != null && core.Demos != null)
                m_Fade.Strength = Mathf.MoveTowards(m_Fade.Strength, core.Demos.Shown(gameObject.scene), Time.unscaledDeltaTime / k_FadeSeconds);
        }
    }
}
