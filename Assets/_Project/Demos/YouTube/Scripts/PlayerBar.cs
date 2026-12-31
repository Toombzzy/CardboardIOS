using System;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace CardboardXR.Demos.YouTube
{
    // The controls under a video in a window: how far it is, over play, back, ahead, the big screen and the cinema. YouTube, Crunchyroll, Netflix and Safari all have
    // this one, so they look and work the same. Full screen, its buttons are those of YouTube's own panel there: smaller, bigger, center and exit too.
    public sealed class PlayerBar
    {
        public const float k_ToolbarHeight = 84f;
        public const float k_SeekHeight = 36f;

        // What the buttons do. Previous and Next may be null: then there are no such buttons. The last five are for full screen, which YouTube has its own panel for.
        public struct Actions
        {
            public UnityAction Videos, Previous, Back, Play, Ahead, Next, BigScreen, Theatre;
            public Action<float> Seek;
            public UnityAction Exit, Smaller, Bigger, Center;
        }

        readonly M3Slider m_Seek;
        readonly TMP_Text m_Time;
        readonly M3Button m_Play;
        readonly M3Button m_FullPlay;
        readonly M3Button m_FullTheatre;
        readonly RectTransform m_InWindow;
        readonly RectTransform m_InFull;
        Vector2Int m_ShownClock = -Vector2Int.one;

        public RectTransform Root { get; }
        public M3Button Big { get; }
        public M3Button Theatre { get; }

        public PlayerBar(RectTransform window, Actions actions)
        {
            Root = WorldUi.Bar("Player Bar", window, k_ToolbarHeight + k_SeekHeight);
            const float y = k_ToolbarHeight / 2f - 2f;
            m_Seek = M3.Slider("Seek", Root, new Vector2(-64f, y), 560f);
            m_Seek.Clicked += share => actions.Seek?.Invoke(share);
            m_Time = M3.Text("Time", Root, "", M3Theme.Type.BodyMedium, new Vector2(288f, y), new Vector2(136f, 24f), M3Theme.OnSurfaceVariant);

            var inWindow = Row("In Window", ("arrow_back", "Videos", actions.Videos), ("skip_previous", "Previous", actions.Previous), ("replay_10", "Back", actions.Back),
                ("play_arrow", "Play", actions.Play), ("forward_10", "Ahead", actions.Ahead), ("skip_next", "Next", actions.Next), ("fullscreen", "Big screen", actions.BigScreen), ("movie", "Theatre", actions.Theatre));
            m_InWindow = inWindow.row;
            m_Play = Array.Find(inWindow.made, button => button.Text == "Play");
            Big = inWindow.made[^2];
            Theatre = inWindow.made[^1];
            if (actions.Exit == null)
                return;
            var inFull = Row("Full Screen", ("fullscreen_exit", "Exit", actions.Exit), ("remove", "Smaller", actions.Smaller), ("replay_10", "Back", actions.Back),
                ("play_arrow", "Play", actions.Play), ("forward_10", "Ahead", actions.Ahead), ("add", "Bigger", actions.Bigger), ("my_location", "Center", actions.Center),
                ("movie", "Theatre", actions.Theatre));
            m_InFull = inFull.row;
            m_FullPlay = inFull.made[3];
            m_FullTheatre = inFull.made[^1];
            m_InFull.gameObject.SetActive(false);
        }

        (RectTransform row, M3Button[] made) Row(string name, params (string icon, string label, UnityAction pressed)[] buttons)
        {
            buttons = Array.FindAll(buttons, button => button.pressed != null);
            const float across = WorldUi.k_InnerWidth;
            var row = M3.Group(name, Root, new Vector2(0f, -k_SeekHeight / 2f), new Vector2(across, k_ToolbarHeight));
            var width = across / buttons.Length;
            var made = new M3Button[buttons.Length];
            for (var i = 0; i < buttons.Length; i++)
            {
                var (icon, label, pressed) = buttons[i];
                made[i] = M3.ToolbarItem(label, row, icon, label, new Vector2(-across / 2f + (i + 0.5f) * width, 0f), width, pressed);
            }
            return (row, made);
        }

        public void Show(bool playing, float time, float length)
        {
            Label(m_Play, playing ? "pause" : "play_arrow", playing ? "Pause" : "Play");
            if (m_FullPlay != null)
                Label(m_FullPlay, playing ? "pause" : "play_arrow", playing ? "Pause" : "Play");
            m_Seek.Value = length > 0f ? time / length : 0f;
            // Worded once a second, not for every frame.
            var shown = length > 0f ? new Vector2Int(Mathf.FloorToInt(time), Mathf.FloorToInt(length)) : -Vector2Int.one;
            if (shown == m_ShownClock)
                return;
            m_ShownClock = shown;
            m_Time.text = length > 0f ? $"{YouTubeDemo.Clock(time)} / {YouTubeDemo.Clock(length)}" : "";
        }

        // The buttons for full screen, and whether that's the cinema, or those for the window.
        public void ShowFull(bool full, bool theatre)
        {
            if (m_InFull == null)
                return;
            if (m_InFull.gameObject.activeSelf != full)
            {
                m_InFull.gameObject.SetActive(full);
                m_InWindow.gameObject.SetActive(!full);
            }
            if (full)
                Label(m_FullTheatre, theatre ? "fullscreen" : "movie", theatre ? "Big screen" : "Theatre");
        }

        public static void Label(M3Button button, string icon, string label)
        {
            if (button.Text == label)
                return;
            button.Icon = icon;
            button.Text = label;
        }
    }
}
