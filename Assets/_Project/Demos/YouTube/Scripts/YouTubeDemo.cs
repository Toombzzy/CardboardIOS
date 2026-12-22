using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.YouTube
{
    // YouTube on the phone itself. Its menu is a panel in the room, in passthrough, worked by looking and
    // pinching like every other: recent videos, and Browse, which opens YouTube's site for the phone in
    // the hand. A video plays in the dark on a large screen that stays in place.
    // The site and the player are web views over Unity (CardboardXRYouTube.mm), since YouTube only plays
    // in its own player. Unity keeps running under them for the hand, but draws nothing. While a
    // video plays this sends the page the hand's joints, which it draws colored by finger as
    // HandJointsView does, and the pinches, which show the video's buttons and press the one looked at.
    // iOS only. Logs [YouTube].
    public class YouTubeDemo : Demo, IPinchHandler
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
            Watching,
        }

        public const int k_MaxRecents = 3;
        const int k_IdLength = 11;
        const string k_RecentsKey = "YouTube.Recents";
        // The web views draw the video; Unity only tracks the hand.
        const int k_WatchingFrameRate = 60;
        const string k_Hint = "Look at a button and pinch. To find a new video, choose Browse and take the phone out.";

        [Tooltip("The page that shows the player once per eye (player.html).")]
        [SerializeField] TextAsset m_Page;

        CoreServices m_Core;
        RectTransform m_Panel;
        TMP_Text m_Hint;
        readonly List<(M3Button item, TMP_Text supporting)> m_Items = new();
        Recents m_Recents = new();
        State m_State = State.Menu;
        int m_FrameRate;
        bool m_HandSent;
        readonly float[] m_Joints = new float[HandGeometry.JointCount * 3];

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Recents = Load();
            BuildPanel();
            ShowRecents();
            Debug.Log($"[YouTube] Ready, {m_Recents.Videos.Count} recent videos");
        }

        public override void OnDemoExit(CoreServices core)
        {
            Native.Close();
            // Core's own state is DemoManager's to put back; this only undoes what it doesn't know of.
            if (m_State != State.Menu)
                RestoreCore();
            m_State = State.Menu;
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var state = (State)Native.State();
            if (state != m_State)
                Switch(state);
            if (m_State != State.Watching)
                return;
            SendHand();
            var playing = Native.TakePlaying();
            if (playing.Length > k_IdLength)
            {
                Remember(m_Recents.Videos, playing[..k_IdLength], playing[k_IdLength..]);
                PlayerPrefs.SetString(k_RecentsKey, JsonUtility.ToJson(m_Recents));
                PlayerPrefs.Save();
                Debug.Log("[YouTube] Playing");
            }
        }

        // Follows what the web views show.
        void Switch(State next)
        {
            Debug.Log($"[YouTube] {m_State} -> {next}");
            var previous = m_State;
            m_State = next;
            if (next == State.Menu)
            {
                RestoreCore();
                m_Core.Apply(new CoreState(true, true, true));
                var problem = Native.TakeProblem();
                m_Hint.text = problem.Length > 0 ? problem : k_Hint;
                if (problem.Length > 0)
                    Debug.LogWarning($"[YouTube] {problem}");
                ShowRecents();
                m_Panel.gameObject.SetActive(true);
                Place();
                return;
            }

            if (previous == State.Menu)
            {
                // Out of the gaze's way, which nobody can see now.
                m_Panel.gameObject.SetActive(false);
                m_Core.Settings.Close();
                m_Core.Settings.enabled = false;
                m_Core.Rig.enabled = false;
                m_FrameRate = Application.targetFrameRate;
                Application.targetFrameRate = k_WatchingFrameRate;
            }
            // The camera's picture isn't drawn, and the hand isn't needed with the phone held in one.
            m_Core.Passthrough.Choose(false);
            m_Core.HandTracker.enabled = next == State.Watching;
            PinchRouter.Handler = next == State.Watching ? this : null;
            m_HandSent = false;
        }

        void RestoreCore()
        {
            PinchRouter.Clear();
            m_Core.Rig.enabled = true;
            m_Core.Settings.enabled = true;
            Application.targetFrameRate = m_FrameRate;
        }

        // Every pinch goes to the page while a video plays: it knows what's looked at there.
        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            Native.Pinch();
            return true;
        }

        public void EndPinch() { }

        // The joints as the eyes see them: from the head, in meters.
        void SendHand()
        {
            var tracker = m_Core.HandTracker;
            if (!tracker.IsTracking)
            {
                if (m_HandSent)
                    Native.Hand(null, false);
                m_HandSent = false;
                return;
            }
            for (var i = 0; i < HandGeometry.JointCount; i++)
            {
                var joint = m_Core.Head.InverseTransformPoint(tracker.Joints[i]);
                m_Joints[i * 3] = joint.x;
                m_Joints[i * 3 + 1] = joint.y;
                m_Joints[i * 3 + 2] = joint.z;
            }
            Native.Hand(m_Joints, m_Core.HandRig.IsPinching);
            m_HandSent = true;
        }

        void Open(string video)
        {
            if (m_State != State.Menu)
                return;
            var viewer = m_Core.Rig.Viewer;
            var screen = ScreenMetrics.GetScreenSizeMeters(out _);
            Debug.Log($"[YouTube] Opening {(video.Length > 0 ? "a recent video" : "the site")}: lenses " +
                      $"{viewer.interLensDistance * 1000f:F0} mm apart, {viewer.screenToLensDistance * 1000f:F0} mm from a {screen.x * 1000f:F0} mm screen");
            Native.Open(video, m_Page != null ? m_Page.text : "", viewer.interLensDistance * 1000f,
                viewer.screenToLensDistance * 1000f, screen.x * 1000f);
            if (Native.State() == 0)
                m_Hint.text = "YouTube only works on an iPhone.";
        }

        void BuildPanel()
        {
            const float width = 480f;
            const float itemHeight = 72f;
            const float itemGap = 80f;
            var height = 200f + k_MaxRecents * itemGap;
            m_Panel = WorldUi.Panel("YouTube Panel", transform, new Vector2(width, height), M3Theme.k_PanelDistance);
            var top = height / 2f;
            m_Hint = M3.Text("Hint", m_Panel, k_Hint, M3Theme.Type.BodyLarge, new Vector2(0f, top - 60f), new Vector2(width - 48f, 72f));
            M3.Button("Browse", m_Panel, "Browse YouTube", M3Button.Variant.Filled, new Vector2(0f, top - 136f), () => Open(""), "smartphone");
            for (var i = 0; i < k_MaxRecents; i++)
            {
                var index = i;
                var y = top - 184f - itemHeight / 2f - i * itemGap;
                m_Items.Add(M3.ListItem($"Recent {i}", m_Panel, "play_arrow", new Vector2(0f, y), width - 32f, () => Open(m_Recents.Videos[index].Id)));
            }
            Place();
        }

        void Place() => WorldUi.PlaceInFront(m_Panel, m_Core.Head, M3Theme.k_PanelDistance, M3Theme.k_PanelPitch);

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

        // Plugins/iOS/CardboardXRYouTube.mm. Elsewhere it's always closed.
        static class Native
        {
#if UNITY_IOS && !UNITY_EDITOR
            public static int State() => CardboardXR_YouTubeState();
            public static void Open(string video, string page, float lensSpacing, float lensDistance, float screenLong) =>
                CardboardXR_YouTubeOpen(video, page, lensSpacing, lensDistance, screenLong);
            public static void Hand(float[] joints, bool pinching) => CardboardXR_YouTubeHand(joints, pinching ? 1 : 0);
            public static void Pinch() => CardboardXR_YouTubePinch();
            public static string TakeProblem() => CardboardXR_YouTubeTakeProblem() ?? "";
            public static string TakePlaying() => CardboardXR_YouTubeTakePlaying() ?? "";
            public static void Close() => CardboardXR_YouTubeClose();

            [DllImport("__Internal")] static extern int CardboardXR_YouTubeState();
            [DllImport("__Internal")] static extern void CardboardXR_YouTubeOpen(string video, string page, float lensSpacing, float lensDistance, float screenLong);
            [DllImport("__Internal")] static extern void CardboardXR_YouTubeHand(float[] joints, int pinching);
            [DllImport("__Internal")] static extern void CardboardXR_YouTubePinch();
            [DllImport("__Internal")] static extern string CardboardXR_YouTubeTakeProblem();
            [DllImport("__Internal")] static extern string CardboardXR_YouTubeTakePlaying();
            [DllImport("__Internal")] static extern void CardboardXR_YouTubeClose();
#else
            public static int State() => 0;
            public static void Open(string video, string page, float lensSpacing, float lensDistance, float screenLong) { }
            public static void Hand(float[] joints, bool pinching) { }
            public static void Pinch() { }
            public static string TakeProblem() => "";
            public static string TakePlaying() => "";
            public static void Close() { }
#endif
        }
    }
}
