using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // A slim second line under the menu that an open palm brings up, only there while music or a video plays (NowPlaying), or while the window of one is put away: the app's logo and
    // the title, which open its window, and previous, pause and next. The menu's X moves down for it. Paused from here it stays until the menu closes, to be able to go on. On the menu's own panel.
    public class MusicLine : MonoBehaviour
    {
        const float k_Width = 560f;
        const float k_Height = 52f;
        const float k_Gap = 8f;
        const float k_Button = 44f;
        const float k_Edge = 8f;
        const float k_Logo = 34f;

        RectTransform m_Line;
        RectTransform m_Close;
        Vector2 m_CloseAt;
        TMP_Text m_Song;
        M3Button m_Play;
        M3Button m_Previous;
        M3Button m_Next;
        RawImage m_Logo;
        TMP_Text m_NoLogo;
        string m_App;
        bool m_ShowsVideo;
        string m_Title;
        string m_Artist;
        bool m_ShowsPause;

        public bool IsShown => m_Line != null && m_Line.gameObject.activeSelf;

        bool m_JustOpened;

        // Nothing may be put on the menu while it's only just being switched on, so the rest waits for Update.
        void OnEnable() => m_JustOpened = true;

        void Update()
        {
            Show(Shows(IsShown && !m_JustOpened, NowPlaying.IsThere, NowPlaying.IsPlaying || NowPlaying.IsPutAway));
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
                // One in letters the app doesn't have is called by its app's name.
                var readable = M3Readable.For(m_Song.font);
                var title = readable != null ? readable.PreprocessText(m_Title) : m_Title;
                if (title.Trim().Length == 0)
                    title = CoreServices.Instance != null && CoreServices.Instance.Demos is { } demos && demos.Catalog.TryGet(demos.Catalog.IndexOf(NowPlaying.App), out var entry) ? entry.Title : "";
                m_Song.text = m_Artist.Length > 0 ? $"{title}  ·  {m_Artist}" : title;
            }
            if (m_App != NowPlaying.App)
            {
                m_App = NowPlaying.App;
                var logo = AppLogo.For(m_App);
                m_Logo.texture = logo;
                m_Logo.enabled = logo != null;
                m_NoLogo.enabled = logo == null;
            }
            if (m_ShowsVideo != NowPlaying.IsVideo)
            {
                m_ShowsVideo = NowPlaying.IsVideo;
                m_Previous.Icon = m_ShowsVideo ? "replay_10" : "skip_previous";
                m_Next.Icon = m_ShowsVideo ? "forward_10" : "skip_next";
            }
            if (m_ShowsPause == NowPlaying.IsPlaying)
                return;
            m_ShowsPause = NowPlaying.IsPlaying;
            m_Play.Icon = m_ShowsPause ? "pause" : "play_arrow";
        }

        // Its app's window, wherever it was put.
        static void Open()
        {
            if (CoreServices.Instance == null || CoreServices.Instance.Demos is not { } demos)
                return;
            Debug.Log($"[Demos] {NowPlaying.App} opened from the menu's line");
            demos.Enter(demos.Catalog.IndexOf(NowPlaying.App));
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
            M3Glass.On(m_Line, k_Height / 2f);
            m_Line.gameObject.SetActive(false);
            // The logo and the title are one button.
            const float buttons = 4f * k_Button;
            const float open = k_Width - buttons - 2f * k_Edge;
            var target = M3.Surface("Open", m_Line, new Vector2(-k_Width / 2f + open / 2f + 4f, 0f), new Vector2(open, k_Button), Color.clear, k_Button / 2f, raycastTarget: true);
            var state = M3.Surface("State Layer", target.rectTransform, Vector2.zero, new Vector2(open, k_Button), Color.clear, k_Button / 2f);
            var button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = target;
            button.onClick.AddListener(Open);
            target.gameObject.AddComponent<M3StateLayer>().Initialize(state, button, Color.white);
            var logoAt = new Vector2(-open / 2f + 10f + k_Logo / 2f, 0f);
            m_Logo = M3.Group("Logo", target.rectTransform, logoAt, Vector2.one * k_Logo).gameObject.AddComponent<RawImage>();
            m_Logo.raycastTarget = false;
            m_Logo.enabled = false;
            m_NoLogo = M3.Icon("No Logo", target.rectTransform, "music_note", 24f, logoAt, M3Theme.OnSurface);
            const float words = 10f + k_Logo + 12f;
            const float text = open - words - 12f;
            m_Song = M3.Text("Song", target.rectTransform, "", M3Theme.Type.LabelLarge, new Vector2(-open / 2f + words + text / 2f, 0f), new Vector2(text, 24f),
                alignment: TextAlignmentOptions.Left);
            m_Song.textWrappingMode = TextWrappingModes.NoWrap;
            // What's in a title is no formatting.
            m_Song.richText = false;
            var x = k_Width / 2f - k_Edge - buttons + k_Button / 2f;
            m_Previous = M3.IconButton("Previous", m_Line, "skip_previous", M3Button.Variant.Text, new Vector2(x, 0f), NowPlaying.Previous, k_Button);
            m_Play = M3.IconButton("Play", m_Line, "play_arrow", M3Button.Variant.Text, new Vector2(x + k_Button, 0f), NowPlaying.Toggle, k_Button);
            m_Next = M3.IconButton("Next", m_Line, "skip_next", M3Button.Variant.Text, new Vector2(x + 2f * k_Button, 0f), NowPlaying.Next, k_Button);
            M3.IconButton("Window", m_Line, "open_in_full", M3Button.Variant.Text, new Vector2(x + 3f * k_Button, 0f), Open, k_Button);
        }
    }
}
