using CardboardXR.UI;
using UnityEngine;
using UnityEngine.Events;

namespace CardboardXR.Demos.YouTube
{
    // The buttons of an upright video, such as a Short, one under another at its window's left, and how far it is in a small bar under the window, a little
    // narrower than that. PlayerBar is the one under a video that lies down.
    public sealed class ShortsBar
    {
        // The window's own size: as tall as the view allows, and as wide as a phone's screen held upright.
        public const float k_VideoHeight = 540f;
        public const float k_VideoWidth = k_VideoHeight * 9f / 16f;
        public static readonly Vector2 WindowSize = new Vector2(k_VideoWidth, k_VideoHeight) + 2f * WorldUi.k_Edge * Vector2.one;
        const float k_Button = 84f;
        const float k_Row = 82f;
        // The bar under the window: how much narrower on each side, and what's left beside the line in it.
        const float k_Inset = 10f;
        const float k_SeekHeight = 40f;
        const float k_SeekMargin = 22f;

        public struct Actions
        {
            public UnityAction Videos, Previous, Play, Next, BigScreen, Theatre;
            public System.Action<float> Seek;
        }

        readonly M3Slider m_Seek;
        readonly M3Button m_Play;

        public RectTransform Root { get; }
        public RectTransform SeekBar { get; }

        public bool IsShown
        {
            set
            {
                Root.gameObject.SetActive(value);
                SeekBar.gameObject.SetActive(value);
            }
        }

        public ShortsBar(RectTransform window, Actions actions)
        {
            var buttons = new (string icon, string label, UnityAction pressed)[]
            {
                ("arrow_back", "Videos", actions.Videos), ("skip_previous", "Previous", actions.Previous), ("play_arrow", "Play", actions.Play),
                ("skip_next", "Next", actions.Next), ("fullscreen", "Big screen", actions.BigScreen), ("movie", "Theatre", actions.Theatre),
            };
            var height = buttons.Length * k_Row + 16f;
            Root = WorldUi.SideBar("Shorts Bar", window, new Vector2(k_Button + 8f, height));
            if (window.TryGetComponent<PanelGrab>(out var grab) && grab.Lift != null)
                grab.Lift.PlaceAtEnds(Root);
            var width = WindowSize.x - 2f * k_Inset;
            SeekBar = WorldUi.Bar("Shorts Seek", window, k_SeekHeight, width);
            m_Seek = M3.Slider("Seek", SeekBar, Vector2.zero, width - 2f * k_SeekMargin);
            m_Seek.Clicked += share => actions.Seek?.Invoke(share);
            for (var i = 0; i < buttons.Length; i++)
            {
                var (icon, label, pressed) = buttons[i];
                var made = M3.ToolbarItem(label, Root, icon, label, new Vector2(0f, (buttons.Length / 2f - i - 0.5f) * k_Row), k_Button, pressed);
                if (label == "Play")
                    m_Play = made;
            }
        }

        public void Show(bool playing, float time, float length)
        {
            PlayerBar.Label(m_Play, playing ? "pause" : "play_arrow", playing ? "Pause" : "Play");
            m_Seek.Value = length > 0f ? time / length : 0f;
        }
    }
}
