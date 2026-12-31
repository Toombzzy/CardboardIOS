using System;
using System.Collections.Generic;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.YouTube
{
    // YouTube on the phone itself. Its menu is a panel in the room, worked by looking and pinching like
    // every other: recent videos, YouTube's own site, and a keyboard or the microphone to search with. A
    // video plays in the same window, filling it over a row of buttons (VideoScreen). Big screen there puts it on a large screen in the
    // dark or the camera's view, Theatre in a cinema, and a 360 one goes all around the user, which takes the whole view, drawn with the same lens and
    // picture settings as everything else (YouTubeSettings).
    // The site and the player are web views (CardboardXRYouTube.mm), since YouTube only plays in its own
    // player. The site stays out of sight and its picture is shown on the panel (SiteScreen); it can also
    // be used by touch, with the phone in the hand. So does the player, but in Theatre it covers Unity, which keeps running under it
    // for the hand but draws nothing: this sends the page the hand's joints and the pinches. Only with the camera's view
    // behind the video, which leaves the page clear around it, do other apps' windows show under it. Both are
    // loaded on entering, and whichever of 3DoF and 6DoF is on stays on, so that starting is quick.
    // iOS only. Logs [YouTube].
    public class YouTubeDemo : Demo, IPinchHandler, IControllerHandler
    {
        [Serializable]
        public class Video
        {
            public string Id;
            public string Title;
        }

        [Serializable]
        class Recents
        {
            public List<Video> Videos = new();
        }

        enum State
        {
            Menu,
            Browsing,
            // Theatre.
            Watching,
            InWindow,
        }

        // What the menu shows above its buttons.
        public enum Page
        {
            Recent,
            Site,
            Keyboard,
            Player,
        }

        public const int k_MaxRecents = 5;
        const int k_IdLength = 11;
        const string k_RecentsKey = "YouTube.Recents";
        // The web views draw the video; Unity only tracks the hand.
        const int k_WatchingFrameRate = 60;
        // How long to wait for the camera's picture; how long the page takes to cover it again, and more; and
        // how long the camera then stays ready, if 6DoF was only turned on for it, before it's let go.
        const float k_CameraWaitSeconds = 14f;
        // No picture for this long and AR is started again, once; and how long it's then off.
        const float k_CameraRestartSeconds = 5f;
        const float k_CameraOffSeconds = 0.5f;
        // From the top of the neck to between the eyes, in the head's axes, in meters. The same as NECK in player.html.
        static readonly Vector3 k_NeckToEyes = new(0f, 0.075f, 0.08f);
        const float k_CameraFadeSeconds = 0.6f;
        const float k_CameraKeptSeconds = 30f;
        const string k_Hint = "Look at a button and pinch";
        const string k_OnlyIPhone = "YouTube only works on an iPhone.";

        // The site's picture, in dp, keeps its web view's shape, with the buttons to scroll it beside it.
        const float k_SiteWidth = WorldUi.k_InnerHeight * YouTubeNative.k_PictureWidth / YouTubeNative.k_PictureHeight;
        const float k_ToolbarHeight = PlayerBar.k_ToolbarHeight;
        // The video, as high as the window.
        const float k_VideoHeight = WorldUi.k_InnerHeight;
        const float k_VideoWidth = k_VideoHeight * YouTubeNative.k_VideoWidth / YouTubeNative.k_VideoHeight;

        [Tooltip("The page with the player (player.html).")]
        [SerializeField] TextAsset m_Page;
        [Tooltip("Draws the player's video for both eyes (eyes.txt).")]
        [SerializeField] TextAsset m_Eyes;
        [Tooltip("Presses and scrolls YouTube's site (site.txt).")]
        [SerializeField] TextAsset m_Site;

        CoreServices m_Core;
        RectTransform m_Panel;
        TMP_Text m_Hint;
        readonly List<(M3Button item, TMP_Text supporting)> m_Items = new();
        readonly Dictionary<Page, RectTransform> m_Pages = new();
        readonly Dictionary<Page, M3Button> m_Tabs = new();
        Page m_Shown;
        // The one a video was picked on, to go back to.
        Page m_Menu;
        SiteScreen m_SiteScreen;
        RectTransform m_TabBar;
        PlayerBar m_PlayerBar;
        // For an upright video, such as a Short, the window is upright too, and has these instead.
        ShortsBar m_ShortsBar;
        bool m_IsUpright;
        RectTransform m_Backing;
        const string k_ShortMark = "/short";
        // Before what the page has to say to the user.
        const string k_Say = "say:";
        // A flick of the hand on an upright video goes to the next one, or the one before.
        readonly ShortsFlick m_Flick = new();
        VideoScreen m_Video;
        TMP_Text m_VideoWords;
        readonly float[] m_Status = new float[4];
        SearchKeyboard m_Keyboard;
        VoiceState m_Voice;
        Recents m_Recents = new();
        State m_State = State.Menu;
        // What was on in Core before the web views covered it.
        CoreState m_Before;
        int m_FrameRate;
        bool m_HandSent;
        // The camera's view behind the player: whether it's wanted, since when, and if the page has been told.
        bool m_CameraWanted;
        bool m_CameraTold;
        float m_CameraSince;
        bool m_CameraRestarted;
        float m_CameraBackAt;
        readonly float[] m_Place = new float[4];
        // The player's screen, as the page tells of it (screenAt in player.html), and whether this video's has been put
        // back where the user left it in the saved room.
        const string k_ScreenName = "YouTube screen";
        readonly float[] m_ScreenAt = new float[6];
        bool m_VideoStarted;
        bool m_ScreenReturned;
        // Between the thumb's and index finger's tips, and when it was last sent.
        readonly float[] m_Fingers = new float[3];
        float m_HandSentAt;
        bool m_WasPinching;
        const float k_HandSeconds = 0.1f;
        const float k_VolumeSeconds = 0.033f;
        bool m_VolumeShown;
        float m_VolumeSentAt;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Recents = Load();
            // Pinches in 6DoF come from hand tracking, which only runs there, so it's also ready if the
            // user switches to it.
            core.HandTracker.enabled = true;
            BuildPanel();
            ShowRecents();
            YouTubeNative.Prepare(Text(m_Page), Text(m_Eyes), Text(m_Site), Settings());
            Debug.Log($"[YouTube] Ready, {m_Recents.Videos.Count} recent videos");
        }

        public override void OnDemoExit(CoreServices core)
        {
            OnePlayer.Leave(this);
            NowPlaying.Clear(this);
            YouTubeNative.Shutdown();
            // Core's own state is DemoManager's to put back; this only undoes what it doesn't know of.
            if (Covers(m_State))
                RestoreCore();
            m_State = State.Menu;
        }

        static string Text(TextAsset asset) => asset != null ? asset.text : "";

        // As they are now: they may have been changed since the last video.
        string Settings(bool cinema = false)
        {
            var settings = YouTubeSettings.For(m_Core.Rig.Viewer, ScreenMetrics.GetScreenSizeMeters(out _), m_Core.Rig.IsMono);
            settings.room = m_Core.State.Passthrough;
            settings.cinema = cinema;
            return JsonUtility.ToJson(settings);
        }

        // Whether the room shows around the video, with the other windows in it.
        bool ShowsRoom => m_State == State.Watching && m_CameraWanted && m_CameraTold && m_Core.Passthrough.IsLive;

        // The web views are over Unity's picture.
        static bool Covers(State state) => state is State.Browsing or State.Watching;

        public override AppView View => !Covers(m_State) || ShowsRoom ? AppView.Window : AppView.Alone;

        // A video needs to know where the head and the hand are all the time.
        public override float BackgroundSeconds => m_State == State.Menu ? 1f : 0f;

        // Inside a video that goes all around, nothing else plays.
        public override bool StopsOthers => m_State == State.Watching && IsRound(m_Status[3]);

        // Of the ways a video is laid out, flat is 0 and flat 3D is 6 (VIEWS in player.html). Public, for testing.
        public static bool IsRound(float view) => view is > 0f and < 6f;

        public override bool IsOnTop => m_State == State.Watching;

        public override bool HasGaze => YouTubeNative.HasGaze();

        public override void OnUseChanged(bool inUse) => m_SiteScreen.IsInUse = inUse;

        public override bool CanSleep => !Covers(m_State);

        public override bool CanMinimise => m_State == State.InWindow;

        PlaysOn m_PlaysOn;

        public override void OnSleep(bool asleep)
        {
            m_SiteScreen.IsAsleep = asleep;
            if (asleep)
            {
                StopVoice();
                m_PlaysOn.Sleep(m_State == State.InWindow && m_Status[0] > 0f);
                OnePlayer.Rest(this);
            }
            YouTubeNative.Sleep(asleep);
            if (!asleep)
                m_PlaysOn.Wake(Time.unscaledTime);
        }

        public override Loudness Loudness => m_State is State.Watching or State.InWindow ? Loudness.Switch : Loudness.None;
        protected override void OnVolume(float gain) => YouTubeNative.Button(gain > 0f ? "Loud" : "Quiet");

        const float k_QuietSeconds = 1f;
        float m_NextQuiet;

        void Update()
        {
            if (m_Core == null)
                return;
            // A player that has only just opened doesn't know yet.
            if (Volume <= 0f && Time.unscaledTime >= m_NextQuiet)
            {
                m_NextQuiet = Time.unscaledTime + k_QuietSeconds;
                OnVolume(0f);
            }
            var state = (State)YouTubeNative.State();
            if (state != m_State)
                Switch(state);
            var note = YouTubeNative.TakeNote();
            if (TryReadScreenNote(note, out var what, out var how))
            {
                TryReadScreenPlace(ref how, m_ScreenAt, out var placed);
                Stability.Report(what, 0f, $"the YouTube screen, by {how}");
                KeepScreen(what, placed);
            }
            else if (note.StartsWith(k_Say, StringComparison.Ordinal))
                m_Core.Photos?.Say(note[k_Say.Length..]);
            else if (note.Length > 0)
                Debug.LogWarning($"[YouTube] {note}");
            if (m_State == State.Menu)
                UpdateMenu();
            if (m_State is State.Watching or State.InWindow)
                NotePlaying();
            ReportPlaying();
            if (m_State == State.InWindow)
                UpdatePlayer();
            if (m_State != State.Watching)
                return;
            YouTubeNative.Status(m_Status);
            SendPlace();
            ReturnScreen();
            SendHand();
            SendJoints();
            SendWords();
            SendVolume();
            UpdateCamera();
        }

        Action m_StopForOther;
        Action m_PlayPressed;
        Action m_AheadPressed;
        Action m_BackPressed;

        // For the rule that one plays at a time (OnePlayer).
        void ReportPlaying()
        {
            var open = m_State is State.Watching or State.InWindow;
            if (open)
                YouTubeNative.Status(m_Status);
            OnePlayer.Report(this, open && m_Status[0] > 0f, m_StopForOther ??= StopForOther, Time.unscaledTime);
            if (m_State == State.InWindow && m_Recents.Videos.Count > 0)
                NowPlaying.Set(this, m_Recents.Videos[0].Title, "YouTube", m_Status[0] > 0f, m_PlayPressed ??= Play, m_AheadPressed ??= () => YouTubeNative.Button("Right"),
                    m_BackPressed ??= () => YouTubeNative.Button("Left"), "youtube", isVideo: true);
            else
                NowPlaying.Clear(this);
        }

        void StopForOther()
        {
            m_PlaysOn.Cancel();
            YouTubeNative.Button("Hold");
        }

        void NotePlaying()
        {
            var playing = YouTubeNative.TakePlaying();
            if (playing.Length > k_IdLength)
            {
                Remember(m_Recents.Videos, playing[..k_IdLength], playing[k_IdLength..]);
                PlayerPrefs.SetString(k_RecentsKey, JsonUtility.ToJson(m_Recents));
                PlayerPrefs.Save();
                Debug.Log("[YouTube] Playing");
            }
        }

        // The page's word that its screen moved, "screen:" with what happened and how (tellMoved in player.html).
        public static bool TryReadScreenNote(string note, out StabilityEvent what, out string how)
        {
            what = StabilityEvent.ScreenMoved;
            how = "";
            var parts = note.Split(new[] { ':' }, 3);
            if (parts.Length < 3 || parts[0] != "screen")
                return false;
            what = parts[1] switch
            {
                "size" => StabilityEvent.ScreenResized,
                "center" => StabilityEvent.Recentered,
                _ => StabilityEvent.ScreenMoved,
            };
            how = parts[2];
            return true;
        }

        // Takes the screen's place, which may follow a "|", off the end of a note.
        public static void TryReadScreenPlace(ref string how, float[] at, out bool placed)
        {
            placed = false;
            var bar = how.LastIndexOf('|');
            if (bar < 0)
                return;
            var numbers = how[(bar + 1)..].Split(',');
            how = how[..bar];
            if (numbers.Length != at.Length)
                return;
            placed = true;
            for (var i = 0; i < at.Length; i++)
                placed &= float.TryParse(numbers[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out at[i]);
        }

        // Between the page's axes and Unity's: the page's back is Unity's forward, and it turns the other way.
        public static Pose ScreenToWorld(float[] at) => new(new Vector3(at[0], at[1], -at[2]),
            Quaternion.Euler(-at[4] * Mathf.Rad2Deg, -at[3] * Mathf.Rad2Deg, 0f));

        public static void ScreenToPage(Pose world, float size, float[] at)
        {
            var forward = world.rotation * Vector3.forward;
            at[0] = world.position.x;
            at[1] = world.position.y;
            at[2] = -world.position.z;
            at[3] = -Mathf.Atan2(forward.x, forward.z);
            at[4] = Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f));
            at[5] = size;
        }

        // In a known room, where the user puts the screen is kept. Centering it means they want it in front instead.
        void KeepScreen(StabilityEvent what, bool placed)
        {
            var started = !m_VideoStarted;
            m_VideoStarted = true;
            if (m_Core.Room == null || started && what == StabilityEvent.Recentered)
                return;
            m_ScreenReturned = true;
            if (what == StabilityEvent.Recentered)
                m_Core.Room.ForgetScreen(k_ScreenName);
            else if (placed)
                m_Core.Room.KeepScreen(k_ScreenName, ScreenToWorld(m_ScreenAt), m_ScreenAt[5]);
        }

        void ReturnScreen()
        {
            if (!m_VideoStarted || m_ScreenReturned || m_Core.Room == null || !m_Core.Room.IsKnown || !m_Before.SixDof)
                return;
            m_ScreenReturned = true;
            if (!m_Core.Room.TryGetScreen(k_ScreenName, out var world, out var size))
                return;
            ScreenToPage(world, size, m_ScreenAt);
            YouTubeNative.Screen(m_ScreenAt);
            Stability.Report(StabilityEvent.ScreenMoved, 0f, "the YouTube screen, put back in the saved room");
        }

        void UpdateMenu()
        {
            var picked = YouTubeNative.TakePicked();
            if (picked.Length > 0)
            {
                m_IsUpright = picked.EndsWith(k_ShortMark, StringComparison.Ordinal);
                Watch(m_IsUpright ? picked[..^k_ShortMark.Length] : picked);
                return;
            }
            if (YouTubeNative.TakeTyping())
                ShowPage(Page.Keyboard);
            if (m_Core.HandRig.IsPinching && m_Core.HandTracker.IsTracking)
                m_SiteScreen.Move(m_Core.HandTracker.PinchPoint);
            UpdateVoice();
        }

        // Follows what the web views show.
        void Switch(State next)
        {
            Debug.Log($"[YouTube] {m_State} -> {next}");
            var previous = m_State;
            m_State = next;
            if (!Covers(next) && Covers(previous))
            {
                RestoreCore();
                m_Core.Apply(m_Before);
                m_Panel.gameObject.SetActive(true);
                m_Core.Demos.BringBack(this);
            }
            if (next == State.InWindow)
            {
                StopVoice();
                Array.Clear(m_Status, 0, m_Status.Length);
                m_Video.Clear();
                ShowPage(Page.Player);
                return;
            }
            if (next == State.Menu)
            {
                var problem = YouTubeNative.TakeProblem();
                ShowPage(m_Menu);
                ShowRecents();
                m_Hint.text = problem.Length > 0 ? problem : k_Hint;
                if (problem.Length > 0)
                {
                    Debug.LogWarning($"[YouTube] {problem}");
                    ShowPage(Page.Recent);
                }
                return;
            }

            if (!Covers(previous))
            {
                StopVoice();
                m_Before = m_Core.State;
                m_VideoStarted = m_ScreenReturned = false;
                // Out of the gaze's way, which nobody can see now.
                m_Panel.gameObject.SetActive(false);
                m_Core.Settings.Close();
                m_Core.Settings.enabled = false;
                m_Core.Rig.enabled = false;
                m_FrameRate = Application.targetFrameRate;
                Application.targetFrameRate = k_WatchingFrameRate;
            }
            // The camera's picture isn't drawn. With 6DoF on it's kept coming during a video, so it's there at once when it's
            // wanted: started then, it sometimes never came. The hand isn't needed with the phone held in one.
            m_Core.Passthrough.Choose(next == State.Watching && m_Before.SixDof);
            m_Core.HandTracker.enabled = next == State.Watching && m_Before.Hands;
            m_HandSent = false;
            HandJointsView.DrawnElsewhere = next == State.Watching;
            m_Messages = m_Core.Photos != null ? m_Core.Photos.Messages : 0;
        }

        // The video in the window, and its buttons.
        void UpdatePlayer()
        {
            YouTubeNative.Status(m_Status);
            var (playing, time, length) = (m_Status[0] > 0f, m_Status[1], m_Status[2]);
            if (m_PlaysOn.Needs(playing, Time.unscaledTime))
                YouTubeNative.Button("Play");
            var words = m_Video.HasPicture ? "" : "Loading your video";
            if (m_VideoWords.text != words)
                m_VideoWords.text = words;
            // One that goes all around can only be looked around in there.
            var isRound = IsRound(m_Status[3]);
            PlayerBar.Label(m_PlayerBar.Theatre, isRound ? "360" : "movie", isRound ? "Look around" : "Theatre");
            if (m_PlayerBar.Big.gameObject.activeSelf == isRound)
                m_PlayerBar.Big.gameObject.SetActive(!isRound);
            m_PlayerBar.Show(playing, time, length);
            m_ShortsBar.Show(playing, time, length);
            if (m_IsUpright)
                UpdateFlick();
            if (m_Video.HasPicture && m_Video.IsUpright != m_IsUpright)
            {
                m_IsUpright = m_Video.IsUpright;
                ShapeWindow();
            }
        }

        void UpdateFlick()
        {
            var tracker = m_Core.HandTracker;
            if (!tracker.isActiveAndEnabled || !tracker.IsTracking || !m_Core.HandRig.IsPinching || m_Core.Settings.IsOpen)
                return;
            var by = m_Flick.Move(tracker.PinchPoint, m_Core.Head, Time.unscaledTime);
            if (by != 0)
                YouTubeNative.Button(by > 0 ? "Down" : "Up");
        }

        // Public, for testing.
        public static string Clock(float seconds)
        {
            var whole = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return whole < 3600 ? $"{whole / 60}:{whole % 60:00}" : $"{whole / 3600}:{whole / 60 % 60:00}:{whole % 60:00}";
        }

        void Theatre() => Cover(true);

        // A video only leaves its window when the user presses one of the two.
        void BigScreen() => Cover(false);

        void Cover(bool cinema)
        {
            var settings = Settings(cinema);
            Debug.Log($"[YouTube] {(cinema ? "Theatre" : "Big screen")}, drawn with {settings}");
            YouTubeNative.Cover(settings);
        }

        // The page shows the camera's view of the room behind the video, by its Camera button or while the
        // user looks at the floor. Unity draws that view, and only that, under the page, which leaves itself
        // clear there once it's told there's a picture.
        void UpdateCamera()
        {
            var now = Time.unscaledTime;
            var wanted = YouTubeNative.WantsCamera();
            if (wanted != m_CameraWanted)
            {
                m_CameraWanted = wanted;
                m_CameraTold = false;
                m_CameraSince = now;
                m_CameraRestarted = false;
                m_CameraBackAt = 0f;
                Debug.Log($"[YouTube] Camera view {(wanted ? "wanted" : "no longer wanted")}");
                if (wanted)
                {
                    m_Core.Rig.OnlyPassthrough = true;
                    m_Core.Rig.enabled = true;
                    m_Core.Passthrough.Choose(true);
                    // The rig sets its own as it starts.
                    Application.targetFrameRate = k_WatchingFrameRate;
                }
            }
            var elapsed = now - m_CameraSince;
            var alone = !ShowsRoom || m_Core.Demos.OpenCount < 2;
            if (wanted && m_Core.Rig.OnlyPassthrough != alone)
                m_Core.Rig.OnlyPassthrough = alone;
            if (wanted)
            {
                if (m_CameraTold)
                    return;
                if (!m_Core.Passthrough.IsLive && elapsed < k_CameraWaitSeconds)
                {
                    RestartCamera(now, elapsed);
                    return;
                }
                m_CameraTold = true;
                Debug.Log($"[YouTube] Camera view {(m_Core.Passthrough.IsLive ? "showing" : "never came")} after {elapsed:F1} s");
                if (!m_Core.Passthrough.IsLive)
                    Debug.LogWarning($"[YouTube] The camera didn't start: {m_Core.Passthrough.CameraState}");
                YouTubeNative.Camera(m_Core.Passthrough.IsLive ? 1 : Application.HasUserAuthorization(UserAuthorization.WebCam) ? -1 : -2);
                return;
            }
            if (m_Core.Rig.enabled && elapsed > k_CameraFadeSeconds)
            {
                if (!m_Before.SixDof)
                    m_Core.Passthrough.Choose(false);
                m_Core.Rig.enabled = false;
            }
            if (!m_Before.SixDof && m_Core.State.SixDof && elapsed > k_CameraKeptSeconds)
                m_Core.Fusion.SetMode(HeadPoseFusion.Mode.ThreeDof);
        }

        // Off and on again. The page keeps the screen where it's seen, since the world starts over (RecenteredFrame).
        void RestartCamera(float now, float elapsed)
        {
            if (!m_CameraRestarted && elapsed > k_CameraRestartSeconds)
            {
                m_CameraRestarted = true;
                m_CameraBackAt = now + k_CameraOffSeconds;
                Debug.LogWarning($"[YouTube] No camera picture after {elapsed:F1} s, starting AR again: {m_Core.Passthrough.CameraState}");
                m_Core.Passthrough.Choose(false);
                m_Core.Fusion.SetMode(HeadPoseFusion.Mode.ThreeDof);
            }
            else if (m_CameraBackAt > 0f && now >= m_CameraBackAt)
            {
                m_CameraBackAt = 0f;
                m_Core.Passthrough.Choose(true);
            }
        }

        void RestoreCore()
        {
            PinchRouter.End();
            HandJointsView.DrawnElsewhere = false;
            m_CameraWanted = false;
            m_Core.Rig.OnlyPassthrough = false;
            m_Core.Rig.enabled = true;
            m_Core.Settings.enabled = true;
            Application.targetFrameRate = m_FrameRate;
        }

        // While a video plays, every pinch goes to the page, which knows what's looked at there. In the
        // menu, those on the site's picture are for the site; buttons have had theirs already.
        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            if (m_State == State.Watching && source == PinchSource.Controller)
                YouTubeNative.Button("Press");
            else if (m_State == State.Watching)
                YouTubeNative.Pinch();
            if (Covers(m_State))
                return true;
            // The window's buttons have had theirs. On an upright video the hand flicks through them, and only the bar moves the window.
            if (m_State == State.InWindow)
            {
                if (!m_IsUpright || gazeTarget == null || !gazeTarget.transform.IsChildOf(m_Pages[Page.Player]))
                    return false;
                if (source == PinchSource.Hand && m_Core.HandTracker.IsTracking)
                    m_Flick.Begin(m_Core.HandTracker.PinchPoint, Time.unscaledTime);
                return true;
            }
            if (gazeTarget == null || gazeTarget.GetComponentInParent<SiteScreen>() == null)
                return false;
            if (source == PinchSource.Controller && m_SiteScreen.TryPressChosen())
                return true;
            var hand = source == PinchSource.Hand && m_Core.HandTracker.IsTracking;
            m_SiteScreen.Begin(hand ? m_Core.HandTracker.PinchPoint : null);
            return true;
        }

        public void EndPinch()
        {
            m_Flick.End();
            if (m_State == State.Menu)
                m_SiteScreen.End();
        }

        // A game controller. In a video the page has a use for every button; in the menu, B goes back, X
        // searches and Y listens, and the directions step between buttons, and links on the site, as everywhere.
        public bool TryControllerAction(ControllerAction action)
        {
            if (m_State == State.InWindow)
            {
                if (action == ControllerAction.Back)
                    YouTubeNative.Close();
                else if (action == ControllerAction.Play)
                    YouTubeNative.Button("Play");
                else if (action == ControllerAction.Extra)
                    Theatre();
                else
                    return false;
                return true;
            }
            if (m_State != State.Menu)
            {
                if (m_State == State.Watching)
                    YouTubeNative.Button(action.ToString());
                return true;
            }
            switch (action)
            {
                case ControllerAction.Back when m_Shown == Page.Site:
                    YouTubeNative.SiteBack();
                    return true;
                case ControllerAction.Back when m_Shown == Page.Keyboard && m_Keyboard.Text.Length > 0:
                    m_Keyboard.Backspace();
                    return true;
                case ControllerAction.Back when m_Shown == Page.Keyboard:
                    ShowPage(Page.Recent);
                    return true;
                case ControllerAction.Play:
                    ShowPage(Page.Keyboard);
                    return true;
                case ControllerAction.Extra:
                    Speak();
                    return true;
                default:
                    return false;
            }
        }

        // Where the head is, for the video's screen to stay at one place in the room. Only if the user had 6DoF on: the
        // camera's view behind the video turns it on for itself.
        void SendPlace()
        {
            if (!m_Before.SixDof || m_Core.Fusion.CurrentMode != HeadPoseFusion.Mode.SixDof)
                return;
            // The user's own eyes, wherever passthrough has the view drawn from, or the screen would shift with the camera's view.
            var neck = m_Core.Fusion.TrueEyes - m_Core.Head.rotation * k_NeckToEyes;
            ToPage(neck, m_Core.Head.forward, m_Place);
            YouTubeNative.Place(m_Place, m_Core.Fusion.RecenteredFrame, m_Core.Fusion.PoseTime);
        }

        // In the page's axes: right, up and back in meters, then the heading in radians to the left. Public, for testing.
        public static void ToPage(Vector3 position, Vector3 forward, float[] place)
        {
            place[0] = position.x;
            place[1] = position.y;
            place[2] = -position.z;
            place[3] = -Mathf.Atan2(forward.x, forward.z);
        }

        // Where the fingers pinch, from the head, in meters: the page moves the screen by it. Each frame during a pinch, and
        // otherwise only often enough to say there's a hand. Without joints, as in 3DoF, whether the camera sees a hand.
        void SendHand()
        {
            var tracker = m_Core.HandTracker;
            if (!tracker.isActiveAndEnabled || !tracker.IsTracking)
            {
                var seen = PinchInput.HandSeen;
                if (m_HandSent != seen)
                    YouTubeNative.Hand(null, seen);
                m_HandSent = seen;
                return;
            }
            var pinching = m_Core.HandRig.IsPinching;
            if (!pinching && !m_WasPinching && Time.unscaledTime - m_HandSentAt < k_HandSeconds)
                return;
            m_WasPinching = pinching;
            m_HandSentAt = Time.unscaledTime;
            var between = (tracker.Joints[HandGeometry.ThumbTip] + tracker.Joints[HandGeometry.IndexTip]) / 2f;
            var fingers = m_Core.Head.InverseTransformPoint(between);
            m_Fingers[0] = fingers.x;
            m_Fingers[1] = fingers.y;
            m_Fingers[2] = fingers.z;
            YouTubeNative.Hand(m_Fingers, pinching);
            m_HandSent = true;
        }

        readonly float[] m_JointsSent = new float[HandGeometry.JointCount * 3];
        bool m_JointsShown;
        int m_Messages;

        // The hand's skeleton, which the player draws over the video, for every frame.
        void SendJoints()
        {
            var tracker = m_Core.HandTracker;
            if (!VisionSettings.HandJoints.On || !tracker.isActiveAndEnabled || !tracker.IsTracking)
            {
                if (m_JointsShown)
                    YouTubeNative.Joints(m_JointsSent, 0, false);
                m_JointsShown = false;
                return;
            }
            m_JointsShown = true;
            // Over the real hand where the camera's view shows it, which is drawn from another place than the eyes'.
            var from = ShowsRoom ? m_Core.Head.position : m_Core.Fusion.TrueEyes;
            var turn = Quaternion.Inverse(m_Core.Head.rotation);
            for (var i = 0; i < HandGeometry.JointCount; i++)
            {
                var at = turn * (tracker.Joints[i] - from);
                m_JointsSent[i * 3] = at.x;
                m_JointsSent[i * 3 + 1] = at.y;
                m_JointsSent[i * 3 + 2] = at.z;
            }
            YouTubeNative.Joints(m_JointsSent, HandGeometry.JointCount, m_Core.HandRig.IsPinching);
        }

        // What a photo or screenshot has to say, which Unity's own notice would say under the player.
        void SendWords()
        {
            var photos = m_Core.Photos;
            if (photos == null || photos.Messages == m_Messages)
                return;
            m_Messages = photos.Messages;
            YouTubeNative.Button("Say:" + photos.Message);
        }

        // The volume wheel, which the player draws beside the hand, as it covers Unity's.
        void SendVolume()
        {
            var volume = m_Core.Volume;
            if (volume == null || !volume.IsShown)
            {
                if (m_VolumeShown)
                    YouTubeNative.Button("Volume");
                m_VolumeShown = false;
                return;
            }
            if (m_VolumeShown && Time.unscaledTime - m_VolumeSentAt < k_VolumeSeconds)
                return;
            m_VolumeShown = true;
            m_VolumeSentAt = Time.unscaledTime;
            YouTubeNative.Button(VolumeNote(volume.Level, Quaternion.Inverse(m_Core.Head.rotation) * (volume.Place - m_Core.Fusion.TrueEyes)));
        }

        // "Volume", how loud from 0 to 1, and where the wheel goes from the eyes: right, up and ahead, in meters. Public, for testing.
        public static string VolumeNote(float level, Vector3 at) =>
            FormattableString.Invariant($"Volume:{level:F2}:{at.x:F3}:{at.y:F3}:{at.z:F3}");

        // One seen before says its shape with its first picture.
        void WatchAgain(string video)
        {
            m_IsUpright = false;
            Watch(video);
        }

        void Watch(string video)
        {
            if (m_State != State.Menu || !Available())
                return;
            StopVoice();
            var settings = Settings();
            Debug.Log("[YouTube] Opening a video");
            YouTubeNative.Watch(video, settings);
        }

        // The site by touch, for signing in and anything else that's easier with a finger.
        void Browse()
        {
            if (m_State == State.Menu && Available())
                YouTubeNative.Browse(Settings());
        }

        void Search(string wanted)
        {
            StopVoice();
            if (!Available())
                return;
            YouTubeNative.SiteOpen(SearchAddress(wanted));
            ShowPage(Page.Site);
        }

        public static string SearchAddress(string wanted) =>
            "https://m.youtube.com/results?search_query=" + Uri.EscapeDataString(wanted);

        bool Available()
        {
            if (YouTubeNative.k_Available)
                return true;
            m_Hint.text = k_OnlyIPhone;
            ShowPage(Page.Recent);
            return false;
        }

        // Starts listening, or stops.
        void Speak()
        {
            if (m_Voice == VoiceState.Listening)
            {
                StopVoice();
                return;
            }
            if (!Available())
                return;
            ShowPage(Page.Keyboard);
            m_Voice = VoiceState.Listening;
            YouTubeNative.VoiceStart();
            m_Keyboard.ShowListening("");
        }

        void UpdateVoice()
        {
            if (m_Voice != VoiceState.Listening)
                return;
            var state = YouTubeNative.Voice();
            var text = YouTubeNative.VoiceText();
            if (state == VoiceState.Listening)
            {
                m_Keyboard.ShowListening(text);
                return;
            }
            StopVoice();
            if (state == VoiceState.Done)
            {
                m_Keyboard.Text = text;
                Search(m_Keyboard.Text);
            }
            else if (text.Length > 0)
            {
                m_Keyboard.ShowMessage(text);
            }
        }

        void StopVoice()
        {
            if (m_Voice != VoiceState.Listening)
                return;
            m_Voice = VoiceState.Off;
            YouTubeNative.VoiceStop();
            m_Keyboard.ShowListening(null);
        }

        void BuildPanel()
        {
            const float itemPitch = 66f;
            m_Panel = WorldUi.Panel("YouTube Panel", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            const float top = WorldUi.k_InnerHeight / 2f;
            foreach (Page page in Enum.GetValues(typeof(Page)))
                m_Pages[page] = WorldUi.CreateGroup($"{page} Page", m_Panel);

            var recent = m_Pages[Page.Recent];
            m_Hint = M3.Text("Hint", recent, k_Hint, M3Theme.Type.BodyLarge, new Vector2(0f, top - 21f), new Vector2(WorldUi.k_InnerWidth - 64f, 32f));
            for (var i = 0; i < k_MaxRecents; i++)
            {
                var index = i;
                var y = top - 42f - itemPitch / 2f - i * itemPitch;
                m_Items.Add(M3.ListItem($"Recent {i}", recent, "play_arrow", new Vector2(0f, y), WorldUi.k_InnerWidth - 24f,
                    () => WatchAgain(m_Recents.Videos[index].Id)));
            }

            // The site, with what a finger would do to it down its right.
            var site = m_Pages[Page.Site];
            const float left = -WorldUi.k_InnerWidth / 2f;
            var picture = new GameObject("Site", typeof(RectTransform), typeof(RawImage), typeof(SiteScreen));
            var pictureRect = (RectTransform)picture.transform;
            pictureRect.SetParent(site, false);
            pictureRect.anchoredPosition = new Vector2(left + k_SiteWidth / 2f, 0f);
            pictureRect.sizeDelta = new Vector2(k_SiteWidth, WorldUi.k_InnerHeight);
            m_SiteScreen = picture.GetComponent<SiteScreen>();
            m_SiteScreen.Initialize(m_Core.Gaze != null ? m_Core.Gaze.transform : m_Core.Head);
            const float side = WorldUi.k_InnerWidth / 2f - M3Theme.k_Target / 2f - 2f;
            M3.IconButton("Back", site, "arrow_back", M3Button.Variant.Tonal, new Vector2(side, top - M3Theme.k_Target / 2f - 4f), () => YouTubeNative.SiteBack());
            M3.IconButton("Up", site, "keyboard_arrow_up", M3Button.Variant.Tonal, new Vector2(side, 34f), () => YouTubeNative.SiteScroll(-0.7f, true));
            M3.IconButton("Down", site, "keyboard_arrow_down", M3Button.Variant.Tonal, new Vector2(side, -34f), () => YouTubeNative.SiteScroll(0.7f, true));

            BuildPlayer(m_Pages[Page.Player]);
            m_TabBar = WorldUi.Bar("Tabs", m_Panel, k_ToolbarHeight);

            m_Keyboard = SearchKeyboard.InWindow(m_Pages[Page.Keyboard], Speak);
            m_Keyboard.Submitted += Search;

            var tabs = new (string icon, string label, Page? page, UnityEngine.Events.UnityAction pressed)[]
            {
                ("history", "Recent", Page.Recent, () => ShowPage(Page.Recent)),
                ("video_library", "Browse", Page.Site, () => ShowPage(Page.Site)),
                ("search", "Search", Page.Keyboard, () => ShowPage(Page.Keyboard)),
                ("mic", "Speak", null, Speak),
                ("smartphone", "By touch", null, Browse),
            };
            var width = WorldUi.k_InnerWidth / tabs.Length;
            for (var i = 0; i < tabs.Length; i++)
            {
                var (icon, label, page, pressed) = tabs[i];
                var tab = M3.ToolbarItem(label, m_TabBar, icon, label,
                    new Vector2(left + (i + 0.5f) * width, 0f), width, pressed);
                if (page.HasValue)
                    m_Tabs[page.Value] = tab;
            }
            ShowPage(FirstPage(YouTubeNative.k_Available));
        }

        void BuildPlayer(RectTransform page)
        {
            m_Backing = M3.Surface("Backing", page, Vector2.zero, new Vector2(WorldUi.k_InnerWidth, WorldUi.k_InnerHeight), Color.black, WorldUi.k_Radius).rectTransform;
            var video = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(VideoScreen));
            var rect = (RectTransform)video.transform;
            rect.SetParent(page, false);
            rect.sizeDelta = new Vector2(k_VideoWidth, k_VideoHeight);
            m_Video = video.GetComponent<VideoScreen>();
            m_VideoWords = M3.Text("Words", page, "", M3Theme.Type.TitleMedium, Vector2.zero, new Vector2(k_VideoWidth - 64f, 48f));

            m_PlayerBar = new PlayerBar(m_Panel, new PlayerBar.Actions
            {
                Videos = YouTubeNative.Close,
                Previous = () => YouTubeNative.Button("Previous"),
                Back = () => YouTubeNative.Button("Left"),
                Play = Play,
                Ahead = () => YouTubeNative.Button("Right"),
                Next = Next,
                BigScreen = BigScreen,
                Theatre = Theatre,
                Seek = YouTubeNative.Seek,
            });
            m_ShortsBar = new ShortsBar(m_Panel, new ShortsBar.Actions
            {
                Videos = YouTubeNative.Close,
                Previous = () => YouTubeNative.Button("Up"),
                Play = Play,
                Next = () => YouTubeNative.Button("Down"),
                BigScreen = BigScreen,
                Theatre = Theatre,
                Seek = YouTubeNative.Seek,
            });
        }

        // The window in the shape of what's in it: upright only for an upright video.
        void ShapeWindow()
        {
            var isPlayer = m_Shown == Page.Player;
            var upright = isPlayer && m_IsUpright;
            m_Panel.sizeDelta = upright ? ShortsBar.WindowSize : WorldUi.WindowSize;
            m_Backing.sizeDelta = m_Panel.sizeDelta - 2f * WorldUi.k_Edge * Vector2.one;
            ((RectTransform)m_Video.transform).sizeDelta = upright ? new Vector2(ShortsBar.k_VideoWidth, ShortsBar.k_VideoHeight) : new Vector2(k_VideoWidth, k_VideoHeight);
            m_VideoWords.rectTransform.sizeDelta = new Vector2(m_Backing.sizeDelta.x - 32f, 48f);
            m_PlayerBar.Root.gameObject.SetActive(isPlayer && !upright);
            m_ShortsBar.IsShown = upright;
            var grab = m_Panel.GetComponent<PanelGrab>();
            grab.OnlyByBar = upright;
            grab.Lift.Refresh();
            if (!upright)
                m_Flick.End();
        }

        static void Play() => YouTubeNative.Button("Play");
        static void Next() => YouTubeNative.Button("Next");

        // YouTube's own site, as Browse shows it, wherever there is one. Public, for testing.
        public static Page FirstPage(bool available) => available ? Page.Site : Page.Recent;

        void ShowPage(Page page)
        {
            if (page != Page.Player)
                m_Menu = page;
            m_TabBar.gameObject.SetActive(page != Page.Player);
            if (page != Page.Keyboard)
                StopVoice();
            m_Shown = page;
            ShapeWindow();
            foreach (var (each, group) in m_Pages)
                group.gameObject.SetActive(each == page);
            foreach (var (each, tab) in m_Tabs)
                tab.Selected = each == page;
        }

        void ShowRecents()
        {
            for (var i = 0; i < m_Items.Count; i++)
            {
                var (item, supporting) = m_Items[i];
                var shown = i < m_Recents.Videos.Count;
                item.gameObject.SetActive(shown);
                if (!shown)
                    continue;
                var title = m_Recents.Videos[i].Title;
                item.Text = string.IsNullOrEmpty(title) ? m_Recents.Videos[i].Id : title;
                supporting.text = "Watched recently";
            }
        }

        // The newest first, each once.
        public static void Remember(List<Video> videos, string id, string title)
        {
            videos.RemoveAll(video => video.Id == id);
            videos.Insert(0, new Video { Id = id, Title = title });
            if (videos.Count > k_MaxRecents)
                videos.RemoveRange(k_MaxRecents, videos.Count - k_MaxRecents);
        }

        static Recents Load()
        {
            var saved = PlayerPrefs.GetString(k_RecentsKey, "");
            return string.IsNullOrEmpty(saved) ? new Recents() : JsonUtility.FromJson<Recents>(saved) ?? new Recents();
        }
    }
}
