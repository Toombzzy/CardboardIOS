using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The slider that the circle with the loudspeaker over a window opens (WindowBadge): that window's own volume, apart from the others' and the phone's. Look along it
    // and pinch. It goes away by itself a while after it was last looked at, or with another pinch on the circle.
    public class VolumeSlider : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // In dp.
        public const float k_Width = 296f;
        public const float k_Height = 52f;
        // How far above the window's edge its middle is: clear of the circles.
        const float k_Above = 78f;
        const float k_TrackWidth = 184f;
        const float k_ShownSeconds = 4f;
        // Nearer to its left end than this is off.
        public const float k_Off = 0.04f;

        M3Slider m_Slider;
        TMP_Text m_Icon;
        TMP_Text m_Share;
        bool m_LookedAt;
        float m_ShownUntil;

        public bool IsShown => gameObject.activeSelf && M3Fade.IsShown(gameObject);

        // The user picked a volume, from 0 to 1.
        public event System.Action<float> Picked;

        // Over a window's top right corner, and hidden until Show.
        public static VolumeSlider Add(RectTransform window)
        {
            var surface = M3.Surface("Volume", window, Vector2.zero, new Vector2(k_Width, k_Height), M3Theme.SurfaceContainerHigh, k_Height / 2f, raycastTarget: true);
            var rect = surface.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.anchoredPosition = new Vector2(-k_Width / 2f, k_Above);
            var made = surface.gameObject.AddComponent<VolumeSlider>();
            surface.gameObject.AddComponent<CanvasGroup>();
            surface.gameObject.AddComponent<M3Fade>();
            made.m_Icon = M3.Icon("Icon", rect, "volume_up", 22f, new Vector2(-k_Width / 2f + 28f, 0f), M3Theme.OnSurface);
            made.m_Slider = M3.Slider("Slider", rect, new Vector2(-6f, 0f), k_TrackWidth);
            made.m_Slider.Clicked += made.Pick;
            made.m_Share = M3.Text("Share", rect, "", M3Theme.Type.LabelLarge, new Vector2(k_Width / 2f - 32f, 0f), new Vector2(52f, 24f));
            surface.gameObject.SetActive(false);
            return made;
        }

        void Pick(float at)
        {
            Keep();
            Picked?.Invoke(at < k_Off ? 0f : at);
        }

        void Keep() => m_ShownUntil = Time.unscaledTime + k_ShownSeconds;

        public void Show(bool shown)
        {
            Keep();
            if (shown)
                M3Fade.Show(gameObject);
            else
                M3Fade.Hide(gameObject);
        }

        public void SetVolume(float volume)
        {
            if (m_Share.text.Length > 0 && Mathf.Approximately(m_Slider.Value, volume))
                return;
            m_Slider.Value = volume;
            m_Icon.text = M3Icons.Glyph(IconFor(volume));
            m_Share.text = $"{Mathf.RoundToInt(volume * 100f)}%";
        }

        public static string IconFor(float volume) => volume <= 0f ? "volume_off" : volume < 0.5f ? "volume_down" : "volume_up";

        public void OnPointerEnter(PointerEventData eventData) => m_LookedAt = true;

        public void OnPointerExit(PointerEventData eventData) => m_LookedAt = false;

        void OnDisable() => m_LookedAt = false;

        void Update()
        {
            if (m_LookedAt)
                Keep();
            else if (Time.unscaledTime > m_ShownUntil && IsShown)
                M3Fade.Hide(gameObject);
        }
    }
}
