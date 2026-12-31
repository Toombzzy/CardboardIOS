using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The small gray circles above a window's top right corner, flat with the window: the one at the corner makes an app's
    // window full screen, or puts it back (DemoManager.ToggleFull), and the one to its left closes it. A panel that can't be full
    // screen only has the second, at the corner. The one left of those locks the window where it is, and is red while it does (PanelGrab.Lock). Between those two is the loudspeaker, in a window that has sound: a pinch opens
    // a slider for that window's own volume (VolumeSlider), or, in one with a web page, turns its sound off or on. Next to the lock is one that puts the window's usual size back, after its corner was pulled (WindowCorner), and then there may be one of the app's own, as for how a
    // Nintendo DS game's screens lie (Demo.CircleIcon), and one that puts the window away while its music or video goes on (DemoManager.Minimise). They're faint until they're looked at. WorldUi.Panel gives one to every panel, and closing then closes the app the panel belongs to, unless Closing says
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
        public static readonly Color k_Gray = new(0.62f, 0.62f, 0.65f, 0.38f);
        public static readonly Color k_LookedAt = new(0.82f, 0.82f, 0.85f, 0.95f);
        public static readonly Color k_Red = new(0.86f, 0.16f, 0.14f, 0.95f);
        public static readonly Color k_Cross = new(0.1f, 0.1f, 0.12f, 0.45f);

        Image m_Circle;
        TMP_Text m_Icon;
        RectTransform m_Window;
        RectTransform m_Rect;
        // The other circle, on the one that closes; and whether this is that other.
        WindowBadge m_Full;
        bool m_IsFull;
        // What the one that locks does it to; and that one, on the one that closes.
        PanelGrab m_Locks;
        WindowBadge m_Lock;
        // The app's own and the one that puts the window away, on the one that closes; and which of the two this is.
        WindowBadge m_Own;
        WindowBadge m_Away;
        Extra m_Extra;
        string m_OwnIcon;

        WindowBadge m_Sound;
        VolumeSlider m_Slider;
        float m_ShownVolume = -1f;

        // Puts the window's usual size back (WindowCorner).
        WindowBadge m_Usual;

        enum Extra { None, Own, Away, Sound, Usual }
        bool m_WasLocked;
        bool m_IsPlaced;
        M3Fade m_Fade;
        bool m_LookedAt;
        float m_Bright;

        // What a pinch on it does, instead of closing the app.
        public System.Action Closing { get; set; }

        // How strongly its window shows, if that isn't the app's own to say (WindowStill).
        public System.Func<float> Showing { get; set; }

        // Whether this is the circle that makes the window full screen.
        public bool IsFullScreen => m_IsFull;

        // Whether this is the circle that locks the window.
        public bool IsLock => m_Locks != null;

        // Returns the one that closes. canFill: with the full screen one too. grab: what moves the window, if that isn't on it.
        public static WindowBadge Add(RectTransform window, System.Action closing = null, bool canFill = false, PanelGrab grab = null)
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
            if (canFill)
            {
                badge.m_Own = Circle(window, "Change Layout", "splitscreen");
                badge.m_Own.m_Extra = Extra.Own;
                badge.m_Own.gameObject.SetActive(false);
                badge.m_Away = Circle(window, "Put Away", "remove");
                badge.m_Away.m_Extra = Extra.Away;
                badge.m_Away.gameObject.SetActive(false);
                badge.m_Sound = Circle(window, "Volume", "volume_up");
                badge.m_Sound.m_Extra = Extra.Sound;
                badge.m_Sound.gameObject.SetActive(false);
            }
            if (grab != null || window.TryGetComponent(out grab))
            {
                badge.m_Lock = Circle(window, "Lock Window", "lock_open");
                badge.m_Lock.m_Locks = grab;
                if (grab.Corner != null)
                {
                    badge.m_Usual = Circle(window, "Usual Size", "restart_alt");
                    badge.m_Usual.m_Extra = Extra.Usual;
                }
                badge.PlaceLock();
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
            if (m_Full.gameObject.activeSelf == shown && m_IsPlaced)
                return;
            m_IsPlaced = true;
            m_Full.gameObject.SetActive(shown);
            m_Rect.anchoredPosition = new Vector2(-k_Size / 2f - 4f - (shown ? k_Apart : 0f), k_Above);
            PlaceLock();
        }

        // On the one that closes: how far in from the window's right edge the circles reach, in dp.
        public float Reach { get; private set; }

        void PlaceLock()
        {
            var at = m_Rect.anchoredPosition;
            foreach (var next in new[] { m_Sound, m_Lock, m_Usual, m_Own, m_Away })
            {
                if (next != null && next.gameObject.activeSelf)
                    next.m_Rect.anchoredPosition = at += Vector2.left * k_Apart;
            }
            Reach = k_Target / 2f - at.x;
        }

        // The app's own circles, as it is now.
        void ShowExtras(DemoManager demos)
        {
            var icon = demos.CircleIcon(gameObject.scene);
            if (icon != null && icon != m_OwnIcon)
                m_Own.m_Icon.text = M3Icons.Glyph(m_OwnIcon = icon);
            var away = demos.CanMinimise(gameObject.scene);
            var loudness = demos.LoudnessOf(gameObject.scene);
            var heard = loudness != Loudness.None;
            if (heard)
                ShowVolume(demos.VolumeOf(gameObject.scene));
            if (loudness != Loudness.Slider && m_Sound.m_Slider != null && m_Sound.m_Slider.IsShown)
                m_Sound.m_Slider.Show(false);
            // Full screen it has another size.
            var usual = m_Usual != null && !demos.IsFull(gameObject.scene);
            if ((m_Usual == null || m_Usual.gameObject.activeSelf == usual) && m_Sound.gameObject.activeSelf == heard && m_Own.gameObject.activeSelf == (icon != null) && m_Away.gameObject.activeSelf == away)
                return;
            m_Own.gameObject.SetActive(icon != null);
            m_Away.gameObject.SetActive(away);
            m_Sound.gameObject.SetActive(heard);
            if (m_Usual != null)
                m_Usual.gameObject.SetActive(usual);
            PlaceLock();
        }

        void ShowVolume(float volume)
        {
            if (volume == m_ShownVolume)
                return;
            m_ShownVolume = volume;
            m_Sound.m_Icon.text = M3Icons.Glyph(VolumeSlider.IconFor(volume));
            if (m_Sound.m_Slider != null)
                m_Sound.m_Slider.SetVolume(volume);
        }

        // On the circle with the loudspeaker.
        void PressSound(DemoManager demos)
        {
            if (demos.LoudnessOf(gameObject.scene) == Loudness.Switch)
            {
                demos.ToggleSound(gameObject.scene);
                return;
            }
            if (m_Slider == null)
            {
                m_Slider = VolumeSlider.Add(m_Window);
                m_Slider.Picked += volume => demos.SetVolume(gameObject.scene, volume);
            }
            m_Slider.SetVolume(demos.VolumeOf(gameObject.scene));
            m_Slider.Show(!m_Slider.IsShown);
        }

        void Press()
        {
            if (m_Locks != null)
                m_Locks.Lock(!m_Locks.IsLocked);
            else if (m_Extra == Extra.Usual)
                m_Window.GetComponent<PanelGrab>().Corner.Reset();
            else if (m_Extra == Extra.Own && CoreServices.Instance != null)
                CoreServices.Instance.Demos.PressCircle(gameObject.scene);
            else if (m_Extra == Extra.Sound && CoreServices.Instance != null)
                PressSound(CoreServices.Instance.Demos);
            else if (m_Extra == Extra.Away && CoreServices.Instance != null)
                CoreServices.Instance.Demos.Minimise(gameObject.scene);
            else if (!m_IsFull)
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

        // Red shows at a glance, looked at or not.
        void Paint(float bright, bool locked)
        {
            m_Bright = bright;
            m_WasLocked = locked;
            m_Circle.color = locked ? Color.Lerp(k_Red, Color.Lerp(k_Red, Color.white, 0.25f), bright) : Color.Lerp(k_Gray, k_LookedAt, bright);
            m_Icon.color = locked ? Color.white : Color.Lerp(k_Cross, Color.black, bright);
            if (m_Locks != null)
                m_Icon.text = M3Icons.Glyph(locked ? "lock" : "lock_open");
        }

        // As it is now, at once. Public, for pictures taken outside play mode.
        public void Refresh() => Paint(m_Bright, m_Locks != null && m_Locks.IsLocked);

        void Update()
        {
            var bright = Mathf.MoveTowards(m_Bright, m_LookedAt ? 1f : 0f, Time.unscaledDeltaTime / k_FadeSeconds);
            var locked = m_Locks != null && m_Locks.IsLocked;
            if (bright != m_Bright || locked != m_WasLocked)
                Paint(bright, locked);
            var core = CoreServices.Instance;
            if (core == null || core.Demos == null)
                return;
            if (m_Full != null)
                ShowFull(core.Demos.CanFill(gameObject.scene));
            if (m_Own != null)
                ShowExtras(core.Demos);
            if (m_IsFull)
            {
                var icon = M3Icons.Glyph(core.Demos.IsFull(gameObject.scene) ? "fullscreen_exit" : "fullscreen");
                if (m_Icon.text != icon)
                    m_Icon.text = icon;
            }
            if (m_Fade != null)
                m_Fade.Strength = Mathf.MoveTowards(m_Fade.Strength, Showing?.Invoke() ?? core.Demos.Shown(gameObject.scene), Time.unscaledDeltaTime / k_FadeSeconds);
        }
    }
}
