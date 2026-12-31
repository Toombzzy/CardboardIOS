using System;
using System.Collections;
using CardboardXR.Demos.Crunchyroll;
using CardboardXR.Demos.YouTube;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace CardboardXR.Demos.Spotify
{
    // Spotify's own site, with the user's own account. As a song starts, the window turns into a small player of the app's own, the cover and a few buttons, and
    // the site behind it is neither drawn nor copied, so all it costs the phone is the music. Browse goes back to the site.
    //   It plays on while other apps are used, and while it rests, and the menu has a line for it meanwhile (MusicLine, by NowPlaying).
    // Only what stops everything, as a 360 video does, stops it. iOS only. Logs [Spotify].
    public class SpotifyDemo : SiteDemo
    {
        public const string k_Home = "https://open.spotify.com/";
        const float k_CoverSize = 232f;

        [Tooltip("Says what plays, and presses the site's own buttons (music.txt).")]
        [SerializeField] TextAsset m_MusicScript;

        RectTransform m_Player;
        RawImage m_Cover;
        TMP_Text m_Title;
        TMP_Text m_Artist;
        M3Button m_Browse;
        Track m_Track;
        string m_CoverFrom = "";
        bool m_ShowsPlayer;
        Action m_PlayPressed;
        Action m_NextPressed;
        Action m_PreviousPressed;

        protected override SitePage Site => SitePage.Spotify;
        protected override string Name => "Spotify";
        protected override string Home => k_Home;
        protected override bool IsVideo => false;
        // While there's a song, it goes on without its window.
        public override bool CanMinimise => m_Track.Title is { Length: > 0 };
        protected override string SearchFor(string wanted) => SearchAddress(wanted);
        protected override string Script => base.Script + "\n" + (m_MusicScript != null ? m_MusicScript.text : "");

        public static string SearchAddress(string wanted) => k_Home + "search/" + Uri.EscapeDataString(wanted);

        // To hear of the next song.
        public override bool RunsAsleep => true;

        public override void OnSleep(bool asleep)
        {
            // Out of the way of others it plays on.
            if (!asleep || m_Core.Demos.IsHeld(this))
                base.OnSleep(asleep);
        }

        public override void OnDemoExit(CoreServices core)
        {
            NowPlaying.Clear(this);
            base.OnDemoExit(core);
            DropCover();
        }

        protected override (string icon, string label, UnityEngine.Events.UnityAction pressed)[] Buttons() => new (string, string, UnityEngine.Events.UnityAction)[]
        {
            ("arrow_back", "Back", Back),
            ("skip_previous", "Previous", Previous),
            ("play_arrow", "Play", PlayOrPause),
            ("skip_next", "Next", Next),
            ("music_note", "Player", () => ShowPlayer(!m_ShowsPlayer)),
            ("search", "Search", () => ShowSearch(!m_Search.gameObject.activeSelf)),
            ("mic", "Speak", Speak),
            ("smartphone", "By touch", ByTouch),
        };

        protected override void PlayOrPause() => Site.Do("music");
        void Next() => Site.Do("next");
        void Previous() => Site.Do("previous");

        // Seen by touch it has to be drawn.
        void ByTouch()
        {
            ShowPlayer(false);
            Site.Touch();
        }

        protected override void Build()
        {
            base.Build();
            foreach (var button in m_Panel.GetComponentsInChildren<M3Button>(true))
                m_Browse = button.name == "Player" ? button : m_Browse;
            m_Player = WorldUi.CreateGroup("Player", m_Panel);
            var left = -k_PageWidth / 2f + 60f;
            m_Cover = new GameObject("Cover", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            m_Cover.transform.SetParent(m_Player, false);
            m_Cover.rectTransform.sizeDelta = Vector2.one * k_CoverSize;
            m_Cover.rectTransform.anchoredPosition = new Vector2(left + k_CoverSize / 2f, 0f);
            m_Cover.raycastTarget = false;
            m_Cover.color = M3Theme.SurfaceContainerHigh;
            var width = k_PageWidth / 2f - left - k_CoverSize - 32f - 40f;
            var x = left + k_CoverSize + 32f + width / 2f;
            m_Title = M3.Text("Title", m_Player, "Nothing is playing", M3Theme.Type.TitleLarge, new Vector2(x, 34f), new Vector2(width, 64f),
                alignment: TextAlignmentOptions.BottomLeft);
            m_Artist = M3.Text("Artist", m_Player, "", M3Theme.Type.BodyLarge, new Vector2(x, -22f), new Vector2(width, 28f), M3Theme.OnSurfaceVariant,
                TextAlignmentOptions.Left);
            // What's in a title is no formatting.
            m_Title.richText = m_Artist.richText = false;
            m_Player.gameObject.SetActive(false);
        }

        protected override void UpdatePlayer()
        {
            var told = Track.TryRead(Site.TakeTrack(), out var track);
            // Stopped for one that stops everything, its page still says it plays.
            if (!m_Core.Demos.IsHeld(this))
                ReportPlaying((told ? track : m_Track).IsPlaying);
            if (!told)
                return;
            var before = m_Track;
            m_Track = track;
            var there = track.Title.Length > 0;
            if (there)
                NowPlaying.Set(this, track.Title, track.Artist, track.IsPlaying, m_PlayPressed ??= PlayOrPause, m_NextPressed ??= Next, m_PreviousPressed ??= Previous, "spotify");
            else
                NowPlaying.Clear(this);
            Label(m_Play, track.IsPlaying ? "pause" : "play_arrow", track.IsPlaying ? "Pause" : "Play");
            m_Hint.text = there && track.Length > 0 ? $"{YouTubeDemo.Clock(track.At)} / {YouTubeDemo.Clock(track.Length)}" : k_Hint;
            if (track.Title != before.Title || track.Artist != before.Artist)
            {
                m_Title.text = there ? track.Title : "Nothing is playing";
                m_Artist.text = track.Artist;
                if (there)
                    Debug.Log("[Spotify] Another song");
            }
            if (track.IsPlaying && !before.IsPlaying && !m_Search.gameObject.activeSelf)
                ShowPlayer(true);
            // The page has started over, as when the phone ran short of memory: the site is what helps now.
            else if (!there && m_ShowsPlayer && before.Title is { Length: > 0 })
                ShowPlayer(false);
            if (track.Cover != m_CoverFrom)
            {
                m_CoverFrom = track.Cover;
                StartCoroutine(LoadCover(track.Cover));
            }
        }

        void ShowPlayer(bool shown)
        {
            if (m_Search.gameObject.activeSelf)
                base.ShowSearch(false);
            m_ShowsPlayer = shown;
            m_Player.gameObject.SetActive(shown);
            m_Page.gameObject.SetActive(!shown);
            Label(m_Browse, shown ? "apps" : "music_note", shown ? "Browse" : "Player");
            Site.Do("hush", shown ? 1f : 0f);
        }

        protected override void ShowSearch(bool shown)
        {
            ShowPlayer(false);
            base.ShowSearch(shown);
        }

        // From the small player to the site, and then to the page before.
        protected override void Back()
        {
            if (m_ShowsPlayer)
                ShowPlayer(false);
            else
                base.Back();
        }

        IEnumerator LoadCover(string address)
        {
            if (address.Length == 0)
            {
                DropCover();
                yield break;
            }
            using var request = UnityWebRequestTexture.GetTexture(address, true);
            request.timeout = 15;
            yield return request.SendWebRequest();
            // Another song came meanwhile.
            if (request.result != UnityWebRequest.Result.Success || address != m_CoverFrom || m_Cover == null)
                yield break;
            DropCover();
            m_Cover.texture = DownloadHandlerTexture.GetContent(request);
            m_Cover.color = Color.white;
        }

        void DropCover()
        {
            if (m_Cover == null)
                return;
            if (m_Cover.texture != null)
                Destroy(m_Cover.texture);
            m_Cover.texture = null;
            m_Cover.color = M3Theme.SurfaceContainerHigh;
        }
    }
}
