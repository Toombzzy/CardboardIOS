using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos
{
    // A slim second line under the menu that an open palm brings up, only there while music plays (NowPlaying): the song, and previous, pause and next. The
    // menu's X moves down for it. Paused from here it stays until the menu closes, to be able to go on. On the menu's own panel.
    public class MusicLine : MonoBehaviour
    {
        const float k_Width = 440f;
        const float k_Height = 52f;
        const float k_Gap = 8f;
        const float k_Button = 44f;
        const float k_Edge = 8f;

        RectTransform m_Line;
        RectTransform m_Close;
        Vector2 m_CloseAt;
        TMP_Text m_Song;
        M3Button m_Play;
        string m_Title;
        string m_Artist;
        bool m_ShowsPause;

        public bool IsShown => m_Line != null && m_Line.gameObject.activeSelf;

        bool m_JustOpened;

        // Nothing may be put on the menu while it's only just being switched on, so the rest waits for Update.
        void OnEnable() => m_JustOpened = true;

        void Update()
        {
            Show(Shows(IsShown && !m_JustOpened, NowPlaying.IsThere, NowPlaying.IsPlaying));
            m_JustOpened = false;
        }

        // Public, for testing.
        public static bool Shows(bool shown, bool isThere, bool isPlaying) => isThere && (isPlaying || shown);

        void Show(bool shown)
        {
            if (shown && m_Line == null)
                Build();
            if (m_Line == null)
                return;
            if (shown != IsShown)
            {
                m_Line.gameObject.SetActive(shown);
                if (m_Close != null)
                    m_Close.anchoredPosition = m_CloseAt + (shown ? Vector2.down * (k_Height + k_Gap) : Vector2.zero);
            }
            if (!shown)
                return;
            if (m_Title != NowPlaying.Title || m_Artist != NowPlaying.Artist)
            {
                m_Title = NowPlaying.Title;
                m_Artist = NowPlaying.Artist;
                m_Song.text = m_Artist.Length > 0 ? $"{m_Title}  ·  {m_Artist}" : m_Title;
            }
            if (m_ShowsPause == NowPlaying.IsPlaying)
                return;
            m_ShowsPause = NowPlaying.IsPlaying;
            m_Play.Icon = m_ShowsPause ? "pause" : "play_arrow";
        }

        void Build()
        {
            var panel = (RectTransform)transform;
            m_Close = (RectTransform)panel.Find("Close");
            if (m_Close != null)
                m_CloseAt = m_Close.anchoredPosition;
            m_Line = M3.Surface("Music", panel, new Vector2(0f, -panel.rect.height / 2f - k_Gap - k_Height / 2f), new Vector2(k_Width, k_Height),
                M3Theme.SurfaceContainerHigh, k_Height / 2f, raycastTarget: true).rectTransform;
            m_Line.gameObject.AddComponent<M3Backdrop>();
            m_Line.gameObject.SetActive(false);
            const float buttons = 3f * k_Button;
            const float text = k_Width - buttons - 20f - 2f * k_Edge;
            m_Song = M3.Text("Song", m_Line, "", M3Theme.Type.LabelLarge, new Vector2(-k_Width / 2f + 20f + text / 2f, 0f), new Vector2(text, 24f),
                alignment: TextAlignmentOptions.Left);
            m_Song.textWrappingMode = TextWrappingModes.NoWrap;
            // What's in a title is no formatting.
            m_Song.richText = false;
            var x = k_Width / 2f - k_Edge - buttons + k_Button / 2f;
            M3.IconButton("Previous", m_Line, "skip_previous", M3Button.Variant.Text, new Vector2(x, 0f), NowPlaying.Previous, k_Button);
            m_Play = M3.IconButton("Play", m_Line, "play_arrow", M3Button.Variant.Text, new Vector2(x + k_Button, 0f), NowPlaying.Toggle, k_Button);
            M3.IconButton("Next", m_Line, "skip_next", M3Button.Variant.Text, new Vector2(x + 2f * k_Button, 0f), NowPlaying.Next, k_Button);
        }
    }
}
