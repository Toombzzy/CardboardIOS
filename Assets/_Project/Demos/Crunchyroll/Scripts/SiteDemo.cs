using System;
using CardboardXR.Demos.YouTube;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Crunchyroll
{
    // A site in a window as it is, with the user's own account: Crunchyroll, and Netflix and Spotify in their own folders. One of videos at a time: each
    // holds much of the phone's memory.
    //   While browsing, the window shows pictures of the site, as YouTube's
    // does. Its videos are protected: only the phone itself may show them, and a picture of one would be black. So for an episode the
    // web view itself lies over Unity's picture, bent for each eye to look flat on the window (SheetMesh, CardboardXRCrunchyroll.mm), and
    // what's in front of it, such as the hand, is behind it.
    // Looking and pinching presses, pinching and moving up or down scrolls, and signing in is by touch, on the site's own page.
    // iOS only. Logs under its own name.
    public abstract class SiteDemo : Demo, IPinchHandler, IControllerHandler
    {
        protected abstract SitePage Site { get; }
        // Its scene's name, and what the user knows it as.
        protected abstract string Name { get; }
        protected abstract string Home { get; }
        protected abstract string SearchFor(string wanted);
        // Whether its videos lie over the window, only one such site at a time being open.
        protected virtual bool IsVideo => true;
        // Whether a video has all of the page by itself.
        protected virtual bool FillsItself => false;

        static SiteDemo s_Video;

        // In dp. The web view has the window's shape, so the site fills it.
        protected const float k_PageHeight = WorldUi.k_InnerHeight;
        protected const float k_PageWidth = k_PageHeight * SitePage.k_Width / SitePage.k_Height;
        const float k_HintHeight = 28f;
        const float k_ToolbarHeight = 84f;
        protected const string k_Hint = "Sign in with By touch, then look and pinch. Pinch and move to scroll";

        [Tooltip("Presses, scrolls and plays on the site (page.txt).")]
        [SerializeField] TextAsset m_PageScript;

        protected CoreServices m_Core;
        protected RectTransform m_Panel;
        protected RectTransform m_Page;
        protected RectTransform m_Search;
        SearchKeyboard m_Keyboard;
        protected TMP_Text m_Hint;
        protected M3Button m_Play;
        M3Button m_Large;
        readonly float[] m_Status = new float[3];
        bool m_Filled;
        bool m_WasPlaying;
        bool m_ByTouch;
        CoreState m_Before;
        // The pinch on the page: where it began, on the page and in the room, and how much it has scrolled.
        bool m_Pressed;
        bool m_Scrolling;
        Vector2 m_PressedAt;
        Vector3 m_From;
        float m_Sent;

        readonly Vector3[] m_World = new Vector3[4];
        readonly Vector2[] m_Corners = new Vector2[4];
        readonly float[][] m_Maps = { new float[9], new float[9] };
        readonly float[] m_BothMaps = new float[18];
        readonly float[] m_Shape = new float[16];
        bool m_Placed;
        readonly SheetMesh m_Mesh = new();
        SheetMesh.Seen m_Seen;
        // Whether an episode is open, for which the page itself is shown, and since when none has been.
        bool m_Over;
        float m_NoneSince = float.NegativeInfinity;
        const float k_LeaveSeconds = 0.6f;
        RawImage m_Image;
        Texture2D m_Texture;
        byte[] m_Pixels;
        protected TMP_Text m_Words;

        public override AppView View => m_ByTouch ? AppView.Alone : AppView.Window;

        public override float BackgroundSeconds => m_ByTouch ? 0f : 0.5f;

        // Protected videos leave no picture: its icon stands for it.
        public override bool HasPicture => !IsVideo;

        public override bool CanSleep => !m_ByTouch;

        PlaysOn m_PlaysOn;

        public override void OnSleep(bool asleep)
        {
            if (asleep)
            {
                m_PlaysOn.Sleep(m_Status[0] > 0f);
                OnePlayer.Rest(this);
            }
            Site.Sleep(asleep);
            if (!asleep)
                m_PlaysOn.Wake(Time.unscaledTime);
        }

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            core.HandTracker.enabled = true;
            if (IsVideo)
            {
                if (s_Video != null && s_Video != this)
                    core.Demos.Close(s_Video);
                s_Video = this;
            }
            Build();
            Site.Prepare(Script);
            Site.Open(Home);
            Application.onBeforeRender += Place;
            Debug.Log($"[{Name}] Ready");
        }

        protected virtual string Script => m_PageScript != null ? m_PageScript.text : "";

        public override void OnDemoExit(CoreServices core)
        {
            if (s_Video == this)
                s_Video = null;
            Application.onBeforeRender -= Place;
            OnePlayer.Leave(this);
            Site.Shutdown();
            m_Over = m_Placed = false;
            if (m_ByTouch)
                Uncover();
            m_ByTouch = false;
        }

        void OnDestroy()
        {
            Application.onBeforeRender -= Place;
            if (m_Texture != null)
                Destroy(m_Texture);
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var byTouch = Site.ByTouch();
            if (byTouch != m_ByTouch)
                Switch(byTouch);
            var note = Site.TakeNote();
            if (note.Length > 0)
                Debug.Log($"[{Name}] {note}");
            var problem = Site.TakeProblem();
            if (problem.Length > 0)
            {
                Debug.LogWarning($"[{Name}] {problem}");
                m_Hint.text = problem;
            }
            if (m_ByTouch)
                return;
            if (Site.TakeTyping())
                m_Hint.text = "To search, press Search. To type anything else, such as a password, press By touch";
            UpdatePlayer();
            UpdatePicture();
            if (m_Pressed && m_Core.HandRig.IsPinching && m_Core.HandTracker.IsTracking)
                Move(m_Core.HandTracker.PinchPoint);
        }

        // The site's latest picture, while no episode is open.
        void UpdatePicture()
        {
            if (m_Over || m_Core.Demos.IsAsleep(this) || !m_Page.gameObject.activeInHierarchy)
                return;
            m_Pixels ??= new byte[SitePage.k_PictureWidth * SitePage.k_PictureHeight * 4];
            if (!Site.Picture(m_Pixels))
                return;
            if (m_Texture == null)
            {
                m_Texture = new Texture2D(SitePage.k_PictureWidth, SitePage.k_PictureHeight, TextureFormat.RGBA32, false)
                {
                    name = "Site",
                    wrapMode = TextureWrapMode.Clamp,
                };
                m_Image.texture = m_Texture;
                // Its top row comes first, where Unity's textures start at the bottom.
                m_Image.uvRect = new Rect(0f, 1f, 1f, -1f);
            }
            m_Texture.LoadRawTextureData(m_Pixels);
            m_Texture.Apply(false);
            m_Image.color = Color.white;
            m_Words.enabled = false;
        }

        // The page itself for an episode, or pictures of it. A player that's changing over isn't gone yet.
        void ShowPage(bool episode)
        {
            if (episode)
                m_NoneSince = float.PositiveInfinity;
            else if (float.IsPositiveInfinity(m_NoneSince))
                m_NoneSince = Time.unscaledTime;
            var over = episode || m_Over && Time.unscaledTime - m_NoneSince < k_LeaveSeconds;
            if (over == m_Over)
                return;
            m_Over = over;
            Site.Over(over);
            // Under an episode the window is black, as a screen is, rather than the page as it was.
            m_Image.color = Color.black;
            Debug.Log($"[{Name}] {(over ? "An episode: the page itself" : "Browsing: pictures of the page")}");
        }

        protected virtual void UpdatePlayer()
        {
            Site.Status(m_Status);
            var playing = m_Status[0] > 0f;
            ShowPage(playing || m_Status[2] > 0f);
            ReportPlaying(playing);
            if (m_PlaysOn.Needs(playing, Time.unscaledTime))
                Site.Play();
            Label(m_Play, playing ? "pause" : "play_arrow", playing ? "Pause" : "Play");
            // An episode begins: it gets all of the window.
            if (playing && !m_WasPlaying)
                Fill(true);
            m_WasPlaying = playing;
            // The page it was on is gone.
            if (m_Filled && m_Status[2] <= 0f && !playing)
                Fill(false);
            // Worded once a second, not for every frame.
            var shown = m_Status[2] > 0f ? new Vector2Int(Mathf.FloorToInt(m_Status[1]), Mathf.FloorToInt(m_Status[2])) : -Vector2Int.one;
            if (shown == m_ShownClock)
                return;
            m_ShownClock = shown;
            m_Hint.text = m_Status[2] > 0f ? $"{YouTubeDemo.Clock(m_Status[1])} / {YouTubeDemo.Clock(m_Status[2])}" : k_Hint;
        }

        Vector2Int m_ShownClock = -Vector2Int.one;

        Action m_StopForOther;

        // For the rule that one plays at a time (OnePlayer).
        protected void ReportPlaying(bool playing) => OnePlayer.Report(this, playing, m_StopForOther ??= StopForOther, Time.unscaledTime);

        void StopForOther()
        {
            m_PlaysOn.Cancel();
            Site.Do("stop");
        }

        protected virtual void PlayOrPause() => Site.Play();

        void Fill(bool on)
        {
            if (FillsItself)
                return;
            m_Filled = on;
            Site.Fill(on);
            Label(m_Large, on ? "fullscreen_exit" : "fullscreen", on ? "Site" : "Large");
        }

        protected static void Label(M3Button button, string icon, string label)
        {
            if (button.Text == label)
                return;
            button.Icon = icon;
            button.Text = label;
        }

        // Puts the page where each eye sees the window in the frame that's about to be drawn.
        [BeforeRenderOrder(150)]
        void Place()
        {
            if (m_Core != null && m_Over && SitePage.CanBend() && VisionSettings.FlatVideo.On)
            {
                m_Seen ??= See;
                if (CanShow() && IsFacing() && m_Mesh.Fill(m_Seen, m_Core.Rig.IsMono ? 1 : 2))
                {
                    Site.Bend(m_Mesh, IsInUse && TryLookedAt(out var looked) ? looked : -Vector2.one);
                    m_Placed = true;
                    return;
                }
                Hide();
                return;
            }
            var eyes = m_Core == null || !CanShow() ? 0 : Map();
            if (eyes == 0)
            {
                Hide();
                return;
            }
            var corners = 0;
            if (eyes == 2)
            {
                foreach (var corner in SheetPlace.Visible(m_Maps[0], m_Maps[1]))
                {
                    if (corners == m_Shape.Length / 2)
                        break;
                    m_Shape[corners * 2] = corner.x;
                    m_Shape[corners++ * 2 + 1] = corner.y;
                }
            }
            m_Maps[0].CopyTo(m_BothMaps, 0);
            m_Maps[1].CopyTo(m_BothMaps, 9);
            var dot = IsInUse && TryLookedAt(out var at) ? at : -Vector2.one;
            Site.Place(m_BothMaps, eyes, m_Shape, corners, dot);
            m_Placed = true;
        }

        void Hide()
        {
            if (m_Placed)
                Site.Place(m_BothMaps, 0, m_Shape, 0, -Vector2.one);
            m_Placed = false;
        }

        // Where an eye sees a point of the page. The window's corners are the frame's, from IsFacing.
        bool See(int eye, Vector2 page, out Vector2 at)
        {
            var seen = m_Core.Rig.TryToScreen((Eye)eye, m_World[1] + (m_World[2] - m_World[1]) * page.x + (m_World[0] - m_World[1]) * page.y, out var up);
            at = new Vector2(up.x, 1f - up.y);
            return seen;
        }

        bool IsFacing()
        {
            // Bottom left, top left, top right, bottom right.
            m_Page.GetWorldCorners(m_World);
            return Vector3.Dot(m_Page.forward, m_Page.position - m_Core.Head.position) > 0f;
        }

        // It would cover whatever is in front of the window.
        bool CanShow() => m_Over && !m_ByTouch && !m_Search.gameObject.activeSelf && m_Page.gameObject.activeInHierarchy && M3Fade.IsShown(m_Panel.gameObject) &&
                          m_Core.Rig.enabled && !m_Core.Settings.IsOpen && m_Core.Demos.Shown(gameObject.scene) > 0f;

        int Map()
        {
            // Only its front.
            if (!IsFacing())
                return 0;
            var eyes = m_Core.Rig.IsMono ? 1 : 2;
            for (var eye = 0; eye < eyes; eye++)
            {
                for (var i = 0; i < 4; i++)
                {
                    if (!m_Core.Rig.TryToScreen((Eye)eye, m_World[(i + 1) % 4], out var at))
                        return 0;
                    m_Corners[i] = new Vector2(at.x, 1f - at.y);
                }
                if (!SheetPlace.TryMap(m_Corners, m_Maps[eye]))
                    return 0;
            }
            return eyes;
        }

        bool TryLookedAt(out Vector2 at)
        {
            var eyes = m_Core.Gaze != null ? m_Core.Gaze.transform : m_Core.Head;
            return SiteScreen.TryPoint(m_Page, new Ray(eyes.position, eyes.forward), out at);
        }

        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            if (m_ByTouch)
                return true;
            if (gazeTarget == null || gazeTarget.GetComponentInParent<PageArea>() == null || !TryLookedAt(out m_PressedAt))
                return false;
            if (source != PinchSource.Hand || !m_Core.HandTracker.IsTracking)
            {
                Site.Press(m_PressedAt);
                return true;
            }
            m_Pressed = true;
            m_Scrolling = false;
            m_From = m_Core.HandTracker.PinchPoint;
            m_Sent = 0f;
            return true;
        }

        void Move(Vector3 hand)
        {
            var up = Vector3.Dot(hand - m_From, m_Core.Head.up);
            if (!m_Scrolling && Mathf.Abs(up) < SiteScreen.k_DragMeters)
                return;
            m_Scrolling = true;
            var share = up / SiteScreen.k_MetersPerView;
            if (Mathf.Abs(share - m_Sent) < 0.004f)
                return;
            Site.Scroll(share - m_Sent);
            m_Sent = share;
        }

        public void EndPinch()
        {
            if (m_Pressed && !m_Scrolling)
                Site.Press(m_PressedAt);
            m_Pressed = false;
        }

        public bool TryControllerAction(ControllerAction action)
        {
            if (m_ByTouch)
                return true;
            switch (action)
            {
                case ControllerAction.Back when m_Search.gameObject.activeSelf:
                    ShowSearch(false);
                    return true;
                case ControllerAction.Back:
                    Back();
                    return true;
                case ControllerAction.Play:
                    PlayOrPause();
                    return true;
                case ControllerAction.Extra:
                    Fill(!m_Filled);
                    return true;
                default:
                    return false;
            }
        }

        // From an episode's large picture to its page, and then to the page before.
        protected virtual void Back()
        {
            if (m_Search.gameObject.activeSelf)
                ShowSearch(false);
            else if (m_Filled)
                Fill(false);
            else
                Site.Back();
        }

        protected virtual void ShowSearch(bool shown)
        {
            m_Search.gameObject.SetActive(shown);
            m_Page.gameObject.SetActive(!shown);
        }

        void Search(string wanted)
        {
            Fill(false);
            Site.Open(SearchFor(wanted));
            ShowSearch(false);
        }

        // The site by touch takes the whole screen, with the phone in the hand, and gives it back.
        void Switch(bool byTouch)
        {
            m_ByTouch = byTouch;
            Debug.Log($"[{Name}] {(byTouch ? "By touch" : "In the window")}");
            if (!byTouch)
            {
                Uncover();
                m_Core.Apply(m_Before);
                m_Panel.gameObject.SetActive(true);
                m_Core.Demos.BringBack(this);
                return;
            }
            m_Before = m_Core.State;
            m_Pressed = false;
            m_Panel.gameObject.SetActive(false);
            m_Core.Settings.Close();
            m_Core.Settings.enabled = false;
            m_Core.Rig.enabled = false;
            m_Core.HandTracker.enabled = false;
        }

        void Uncover()
        {
            PinchRouter.End();
            m_Core.Rig.enabled = true;
            m_Core.Settings.enabled = true;
        }

        protected virtual (string icon, string label, UnityEngine.Events.UnityAction pressed)[] Buttons()
        {
            var buttons = new System.Collections.Generic.List<(string, string, UnityEngine.Events.UnityAction)>
            {
                ("arrow_back", "Back", Back),
                ("replay_10", "Back 10", () => Site.Skip(-10f)),
                ("play_arrow", "Play", PlayOrPause),
                ("forward_10", "Ahead 10", () => Site.Skip(10f)),
                ("fullscreen", "Large", () => Fill(!m_Filled)),
                ("search", "Search", () => ShowSearch(!m_Search.gameObject.activeSelf)),
                ("smartphone", "By touch", Site.Touch),
            };
            if (FillsItself)
                buttons.RemoveAt(4);
            return buttons.ToArray();
        }

        protected virtual void Build()
        {
            m_Panel = WorldUi.Panel($"{Name} Panel", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            M3.Surface("Backing", m_Panel, Vector2.zero, new Vector2(WorldUi.k_InnerWidth, WorldUi.k_InnerHeight), Color.black, WorldUi.k_Radius);
            var page = new GameObject("Page", typeof(RectTransform), typeof(RawImage), typeof(PageArea));
            m_Page = (RectTransform)page.transform;
            m_Page.SetParent(m_Panel, false);
            m_Page.sizeDelta = new Vector2(k_PageWidth, k_PageHeight);
            m_Image = page.GetComponent<RawImage>();
            m_Image.color = Color.black;
            page.GetComponent<PageArea>().Clicked = () =>
            {
                if (TryLookedAt(out var at))
                    Site.Press(at);
            };
            // Seen until the site's first picture.
            m_Words = M3.Text("Words", m_Page, SitePage.k_Available ? Name : $"{Name} only works on an iPhone.", M3Theme.Type.TitleMedium,
                Vector2.zero, new Vector2(k_PageWidth - 64f, 48f), M3Theme.OnSurfaceVariant);

            m_Search = WorldUi.CreateGroup("Search", m_Panel);
            m_Keyboard = SearchKeyboard.InWindow(m_Search, null, Name);
            m_Keyboard.Submitted += Search;
            m_Search.gameObject.SetActive(false);

            var bar = WorldUi.Bar("Buttons", m_Panel, k_ToolbarHeight + k_HintHeight);
            m_Hint = M3.Text("Hint", bar, k_Hint, M3Theme.Type.BodyMedium, new Vector2(0f, k_ToolbarHeight / 2f - 4f),
                new Vector2(k_PageWidth, k_HintHeight), M3Theme.OnSurfaceVariant);

            var buttons = Buttons();
            const float across = WorldUi.k_InnerWidth;
            var width = across / buttons.Length;
            for (var i = 0; i < buttons.Length; i++)
            {
                var (icon, label, pressed) = buttons[i];
                var made = M3.ToolbarItem(label, bar, icon, label,
                    new Vector2(-across / 2f + (i + 0.5f) * width, -k_HintHeight / 2f), width, pressed);
                if (icon == "play_arrow")
                    m_Play = made;
                else if (icon == "fullscreen")
                    m_Large = made;
            }
        }
    }
}
