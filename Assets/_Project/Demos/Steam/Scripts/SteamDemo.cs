using System;
using System.Collections.Generic;
using CardboardXR.Demos.YouTube;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Steam
{
    // What's opened on the user's own gaming PC, in a window: its picture and sound, and playing it. The PC itself, pairing with it and the list of what it can start are in the app library
    // (SteamHome), which opens this window with the one that was picked.
    //   Joy-Cons are an Xbox or a PlayStation controller to the PC while the window is in use. A pinch on the picture is the mouse's left button there, and on the desktop the mouse goes where the head points.
    //   Talking to the PC is a framework's work (Native/Steam), which also keeps the keys, in the iOS Keychain.
    // iOS only. Logs [Steam], without the address, the PIN or any name.
    public class SteamDemo : Demo, IControllerGame, IPinchHandler
    {
        const float k_ToolbarHeight = 84f;
        static readonly Vector2 k_Words = new(600f, 200f);

        RectTransform m_Panel;

        public override bool CanSleep => !IsStreaming;
        // The PC goes on whether anybody looks or not, so the picture does too.
        public override float BackgroundSeconds => IsStreaming ? 0f : 1f;
        public override float FullAcross => VisionSettings.GameSize.Value;
        public override float DwellSeconds => IsStreaming ? WindowFocus.k_GameDwellSeconds : base.DwellSeconds;
        public override Loudness Loudness => Loudness.Slider;

        protected override void OnVolume(float gain)
        {
            if (m_Sound != null)
                m_Sound.Gain = gain;
        }

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            core.HandTracker.enabled = true;
            BuildPanel();
            m_Sound = new GameObject("Steam Sound", typeof(AudioSource)).AddComponent<SteamSound>();
            m_Sound.transform.SetParent(transform, false);
            m_Carried = m_Quality = PlayerPrefs.GetInt(k_QualityKey, 0);
            Say(SteamWords.k_Pick);
        }

        public override void OnDemoExit(CoreServices core)
        {
            m_Closing = true;
            m_Sound.On = false;
            if (IsStreaming)
                SteamNative.Leave();
            SteamPc.IsPlaying = false;
            DropPicture();
        }

        // Picked in the app library: the one that's on its way already goes on, and anything else takes its place.
        public override void OnGame(string file)
        {
            if (IsStreaming && m_App.Value.Id == file)
                return;
            m_App = SteamPc.App(file);
            m_Carried = m_Quality;
            m_IsTooHot = m_WasTooHot = false;
            m_QualityButton.Text = Quality.Name;
            Debug.Log($"[Steam] Opening {(m_App.Value.IsDesktop ? "the desktop" : "an app")}");
            Open();
        }

        // From the start, once the PC is ready for it.
        void Open()
        {
            if (m_Closing)
                return;
            m_Sound.On = false;
            m_Tried = 0;
            m_WasOn = m_IsOn = m_HasEnded = false;
            m_TryAt = m_ChangeAt = 0f;
            m_Again.gameObject.SetActive(false);
            // The library asks the PC what it has each time it shows, which may still be going on.
            if (SteamNative.State is not (SteamState.Ready or SteamState.Looking))
                SteamPc.Look();
            m_Waits = true;
            SteamPc.IsPlaying = false;
            Say("Looking for your PC…");
            WaitForPc();
        }

        void WaitForPc()
        {
            SteamPc.Update();
            var state = SteamNative.State;
            if (state == SteamState.Looking)
                return;
            m_Waits = false;
            if (state == SteamState.Ready)
                Begin();
            else
                End(SteamWords.InWindow(state, SteamNative.Problem, SteamNative.PcName));
        }

        void Update()
        {
            // Its window fades for a moment as it closes. What began then would go on with nobody there.
            if (m_Panel == null || m_Core == null || m_Closing)
                return;
            Follow();
            if (!IsStreaming)
                return;
            if (m_Waits)
                WaitForPc();
            else
                Stream();
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Steam Window", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            BuildStream(WorldUi.Bar("Bar", m_Panel, k_ToolbarHeight));
        }

        // ---------- what runs on the PC ----------

        const string k_QualityKey = "Steam.Quality";
        const float k_PictureHeight = WorldUi.k_InnerWidth * 9f / 16f;
        const int k_Tries = 3;
        const float k_TrySeconds = 2f;
        // After so long it counts as having worked, and may be tried as often again.
        const float k_FineSeconds = 30f;
        const float k_StatsSeconds = 10f;
        const float k_ShownSeconds = 1f;
        const string k_NumbersKey = "Steam.Numbers";
        const float k_SteamSeconds = 0.15f;
        // Playing for so long without one picture, something's wrong that nobody tells.
        const float k_PictureSeconds = 12f;
        // Where the numbers of SteamNative.Stats start again from 0: megabytes that are counted in 32 bits.
        const float k_StatsAgain = 4294.967f;
        const int k_StatsCount = 18;
        // Each change of quality starts the stream again, which also unplugs the PC's controller, so it waits for the last press of several (2027-01-01: seven in a row, and the PC refused).
        const float k_ChangeSeconds = 1.5f;
        // More than this share of the pictures lost, so many times in a row, is more than the connection carries.
        const float k_CarrySeconds = 5f;
        const float k_MostLost = 0.1f;
        const int k_MostChoked = 3;
        const string k_PadKey = "Steam.Pad";
        // Long enough for a game to notice that its controller is gone.
        const float k_UnpluggedSeconds = 1f;
        // The mouse: how far the head has to turn for it to move, as a share of the picture, and how far while pinching before it's a drag and not a click that wasn't quite still.
        const float k_Move = 0.0015f;
        const float k_Drag = 0.02f;
        const float k_PointSeconds = 1f / 30f;

        CoreServices m_Core;
        SteamSound m_Sound;
        RawImage m_Picture;
        TMP_Text m_Words;
        M3Button m_Again;
        M3Button m_QualityButton;
        M3Button m_Big;
        M3Button m_Theatre;
        Texture2D m_Texture;
        readonly HalfPicture m_Half = new();
        // Since it was last asked for.
        bool m_HasPicture;
        float m_AskedAt;
        bool m_IsFull;
        // What was picked, or null.
        PcApp? m_App;
        // It's over, and the window says why.
        bool m_HasEnded;
        // Until the PC has said that it's there.
        bool m_Waits;
        int m_Quality;
        // The same, or an easier one if the connection couldn't carry it.
        int m_Carried;
        // When to ask for another quality, or 0.
        float m_ChangeAt;
        readonly float[] m_LastCarried = new float[k_StatsCount];
        float m_CarriedAt;
        int m_Choked;
        bool m_Closing;
        bool m_IsOn;
        bool m_WasOn;
        float m_OnSince;
        int m_Tried;
        // When to try again, or 0.
        float m_TryAt;
        XboxPad m_Pad;
        int m_PlayedFrame = -1;
        SteamPad m_PadKind = SteamPad.Xbox;
        M3Button m_PadButton;
        // When the PC gets its controller back, or 0.
        float m_PlugAt;
        bool m_HasPlayed;
        float m_SteamUntil;
        bool m_Pressing;
        bool m_Dragging;
        Vector2 m_Pointed;
        float m_NextPoint;
        readonly float[] m_Stats = new float[k_StatsCount];
        readonly float[] m_LastStats = new float[k_StatsCount];
        float m_StatsAt;
        TMP_Text m_Numbers;
        GameObject m_NumbersBack;
        M3Button m_NumbersButton;
        bool m_ShowsNumbers;
        readonly float[] m_LastShown = new float[k_StatsCount];
        float m_ShownAt;
        // Too hot for the chosen quality, and whether that was so before: the user may choose another after all.
        bool m_IsTooHot;
        bool m_WasTooHot;

        void Begin()
        {
            SteamPc.IsPlaying = true;
            m_TryAt = m_ChangeAt = m_PlugAt = 0f;
            m_IsOn = m_HasPicture = m_HasPlayed = false;
            m_Choked = 0;
            m_AskedAt = Time.unscaledTime;
            m_Pad = default;
            m_Pointed = -Vector2.one;
            var how = Quality;
            int.TryParse(m_App.Value.Id, out var id);
            Say(m_IsTooHot ? "Your phone is very hot, so the picture is made lighter for now…" :
                m_Carried != m_Quality ? $"Your connection can't carry {StreamQuality.At(m_Quality).Name}, so this is {how.Name} for now…" : m_WasOn ? "Reconnecting…" :
                $"Opening {m_App.Value.Title} on your PC…" + (SteamNative.IsOnWifi ? "" : $"\nOn mobile data this takes about {how.GigabytesAnHour:F0} GB an hour."));
            SteamNative.Play(id, how.Width, how.Height, StreamQuality.k_PerSecond, how.Megabits * 1000);
            Debug.Log($"[Steam] Asked for {how.Name}");
        }

        StreamQuality Quality => m_IsTooHot ? StreamQuality.Lightest : StreamQuality.At(m_Carried);

        // No longer shown. It goes on running on the PC.
        void End(string why)
        {
            m_HasEnded = true;
            m_IsOn = m_Waits = false;
            m_TryAt = m_ChangeAt = 0f;
            m_Sound.On = false;
            if (SteamPc.IsPlaying)
                SteamNative.Leave();
            SteamPc.IsPlaying = false;
            if (m_Core.Demos.IsFull(gameObject.scene))
                m_Core.Demos.ToggleFull(m_Panel);
            DropPicture();
            Say(why);
            m_Again.gameObject.SetActive(true);
        }

        // Its size and the buttons for it.
        void Follow()
        {
            var full = m_Core.Demos.IsFull(gameObject.scene);
            if (full != m_IsFull)
                LayOut(full);
            PlayerBar.Label(m_Big, full ? "fullscreen_exit" : "fullscreen", full ? "Window" : "Big screen");
            var theatre = m_Core.Demos.IsTheatre(gameObject.scene);
            if (m_Theatre.Selected != theatre)
                m_Theatre.Selected = theatre;
        }

        void Stream()
        {
            if (m_TryAt > 0f)
            {
                if (Time.unscaledTime >= m_TryAt)
                    Begin();
                return;
            }
            if (m_ChangeAt > 0f && Time.unscaledTime >= m_ChangeAt)
            {
                m_Sound.On = false;
                Begin();
                return;
            }
            switch (SteamNative.Stream)
            {
                case SteamStream.On:
                    if (!m_IsOn)
                    {
                        m_IsOn = m_WasOn = true;
                        m_OnSince = m_StatsAt = m_ShownAt = m_CarriedAt = Time.unscaledTime;
                        Array.Clear(m_LastStats, 0, m_LastStats.Length);
                        Array.Clear(m_LastShown, 0, m_LastShown.Length);
                        Array.Clear(m_LastCarried, 0, m_LastCarried.Length);
                        m_Sound.On = true;
                        SteamNative.Plug(m_PadKind);
                        Debug.Log($"[Steam] Playing with the {m_PadKind} controller, over {(SteamNative.IsOnWifi ? "Wi-Fi" : "mobile data")}");
                    }
                    if (Time.unscaledTime - m_OnSince > k_FineSeconds)
                        m_Tried = 0;
                    ShowPicture();
                    if (!m_HasPicture && Time.unscaledTime - m_OnSince > k_PictureSeconds)
                    {
                        LogStats(true);
                        Ended(SteamStreamProblem.NoVideo);
                        break;
                    }
                    if (m_PlugAt > 0f && Time.unscaledTime >= m_PlugAt)
                    {
                        m_PlugAt = 0f;
                        m_Pad = default;
                        SteamNative.Plug(m_PadKind);
                    }
                    MoveMouse();
                    // Nobody plays while a menu is open, or another window is in use. Nothing may stay held on the PC then.
                    if (m_PlayedFrame != Time.frameCount)
                        Send(new XboxPad(PadButtons.None, Vector2.zero, Vector2.zero, IsSteamHeld));
                    LogStats(false);
                    ShowNumbers();
                    Cool();
                    Ease();
                    break;
                case SteamStream.Ended:
                    Ended(SteamNative.StreamProblem);
                    break;
            }
        }

        void Ended(SteamStreamProblem problem)
        {
            Debug.LogWarning($"[Steam] The stream ended: {problem} ({SteamNative.StreamDetail}), Tailscale {(SteamNative.TailscaleIsOn ? "on" : "off")}");
            m_Sound.On = false;
            m_IsOn = false;
            if (!m_WasOn || !SteamWords.MayComeBack(problem) || m_Tried >= k_Tries)
            {
                End(SteamWords.For(problem));
                // So that the library knows by then what it has, and whether it still knows this phone.
                SteamPc.Look();
                return;
            }
            m_Tried++;
            m_TryAt = Time.unscaledTime + k_TrySeconds;
            Say("Reconnecting…");
        }

        // iOS cuts the connection soon after the app is out of sight, so it's ended properly, and taken up again after.
        void OnApplicationPause(bool paused)
        {
            if (!IsStreaming || m_Waits || m_Closing)
                return;
            if (paused)
            {
                m_Sound.On = false;
                m_IsOn = false;
                SteamNative.Leave();
                m_TryAt = float.PositiveInfinity;
                return;
            }
            m_Tried = 0;
            m_TryAt = Time.unscaledTime + 0.5f;
            Say("Reconnecting…");
        }

        void ShowPicture()
        {
            var native = SteamNative.Picture(out var width, out var height);
            if (native == IntPtr.Zero)
                return;
            if (m_Texture != null && m_Texture.width == width && m_Texture.height == height)
                m_Texture.UpdateExternalTexture(native);
            else
            {
                if (m_Texture != null)
                    Destroy(m_Texture);
                m_Texture = Texture2D.CreateExternalTexture(width, height, TextureFormat.BGRA32, false, false, native);
                m_Texture.name = "Steam Picture";
                m_Texture.wrapMode = TextureWrapMode.Clamp;
                m_Texture.filterMode = FilterMode.Bilinear;
            }
            var screen = m_Picture.rectTransform;
            var shown = m_Core.Rig.PixelsAcross(screen.rect.width * screen.lossyScale.x / Mathf.Max(0.1f, Vector3.Distance(screen.position, m_Core.Head.position)));
            var best = m_Half.Of(m_Texture, shown);
            if (m_Picture.texture != best)
                m_Picture.texture = best;
            if (m_HasPicture)
                return;
            m_HasPicture = true;
            m_Picture.color = Color.white;
            m_Words.text = "";
            SteamNative.Stats(m_Stats);
            Debug.Log($"[Steam] The first picture after {Time.unscaledTime - m_AskedAt:F1} s: {width} x {height}, {(m_Stats[11] > 0f ? "HEVC" : "H.264")}, over {shown:F0} pixels of each eye{(m_Half.IsOn ? ", halved" : "")}");
        }

        void DropPicture()
        {
            m_Picture.texture = null;
            m_Picture.color = Color.black;
            m_Half.Dispose();
            if (m_Texture != null)
                Destroy(m_Texture);
            m_Texture = null;
            DropLater();
        }

        // The graphics chip may still be drawing the last ones.
        static async void DropLater()
        {
            await Awaitable.WaitForSecondsAsync(0.5f);
            if (SteamNative.Stream is SteamStream.Off or SteamStream.Ended)
                SteamNative.DropPictures();
        }

        void Say(string words)
        {
            m_Words.text = words;
            // What was last seen, darker.
            m_Picture.color = m_Texture != null ? new Color(0.25f, 0.25f, 0.25f) : Color.black;
        }

        void LogStats(bool now)
        {
            var seconds = Time.unscaledTime - m_StatsAt;
            if (seconds < (now ? 0.1f : k_StatsSeconds))
                return;
            m_StatsAt = Time.unscaledTime;
            SteamNative.Stats(m_Stats);
            float Since(int i) => Grown(m_LastStats[i], m_Stats[i]);
            var made = Since(16);
            Debug.Log($"[Steam] {Since(0) / seconds:F0} pictures a second came, {Since(8) / seconds:F0} shown, {Since(9):F0} lost, {Since(2):F0} overtaken; late {Since(13):F0} times by the PC and {Since(14):F0} by the network; " +
                      $"the PC took {(made > 0f ? 0.1f * Since(15) / made : 0f):F1} ms for each, reading it {m_Stats[4]:F1}, and it was kept for {m_Stats[17]:F0}; {Since(3):F0} broken{(m_Stats[12] != 0f ? $" ({m_Stats[12]:F0})" : "")}; " +
                      $"{m_Stats[5]:F0} ms there and back, give or take {m_Stats[6]:F0}; {8f * Since(7) / seconds:F1} Mb/s; {Since(10):F0} gaps in the sound");
            Array.Copy(m_Stats, m_LastStats, m_Stats.Length);
        }

        // Public, for testing.
        public static float Grown(float from, float to) => to < from ? to + k_StatsAgain - from : to - from;

        // On the picture, if they're wanted.
        void ShowNumbers()
        {
            var seconds = Time.unscaledTime - m_ShownAt;
            if (!m_ShowsNumbers || seconds < k_ShownSeconds)
                return;
            m_ShownAt = Time.unscaledTime;
            SteamNative.Stats(m_Stats);
            float Since(int i) => Grown(m_LastShown[i], m_Stats[i]);
            m_Numbers.text = NumbersOf(Since(8) / seconds, m_Stats[5], 8f * Since(7) / seconds, Since(13), Since(14), Since(9));
            Array.Copy(m_Stats, m_LastShown, m_Stats.Length);
        }

        // Who was late tells where a stutter comes from: the game on the PC, or what's between them.
        static string NumbersOf(float pictures, float delay, float megabits, float there, float here, float lost) =>
            $"{pictures:F0} fps   {delay:F0} ms delay   {megabits:F1} Mb/s   late: PC {there:F0}, network {here:F0}   lost {lost:F0}";

        // A connection that's asked for more than it carries loses most pictures in busy scenes: 11 to 30 a second were left of 60 at 30 Mb, where it carried 18 (2027-01-01).
        // The next easier quality then, for this time only: it's asked for 30 Mb again when it's next opened.
        void Ease()
        {
            if (Time.unscaledTime - m_CarriedAt < k_CarrySeconds)
                return;
            m_CarriedAt = Time.unscaledTime;
            SteamNative.Stats(m_Stats);
            var came = Grown(m_LastCarried[0], m_Stats[0]);
            var lost = Grown(m_LastCarried[9], m_Stats[9]);
            Array.Copy(m_Stats, m_LastCarried, m_Stats.Length);
            m_Choked = IsChoked(came, lost) ? m_Choked + 1 : 0;
            var easier = StreamQuality.Easier(m_Carried);
            if (m_Choked < k_MostChoked || m_IsTooHot || m_ChangeAt > 0f || easier == m_Carried)
                return;
            LogStats(true);
            m_Carried = easier;
            m_QualityButton.Text = Quality.Name;
            m_Sound.On = false;
            Debug.LogWarning($"[Steam] The connection lost {lost:F0} of {came + lost:F0} pictures, so it's now {Quality.Name}");
            Begin();
        }

        // Public, for testing.
        public static bool IsChoked(float came, float lost) => lost > k_MostLost * (came + lost);

        // Only once iOS itself would slow the phone down, not before.
        void Cool()
        {
            if (m_WasTooHot || !DeviceState.IsHot || StreamQuality.At(m_Carried).Height == StreamQuality.Lightest.Height)
                return;
            m_IsTooHot = m_WasTooHot = true;
            m_QualityButton.Text = Quality.Name;
            m_Sound.On = false;
            Debug.LogWarning($"[Steam] The phone is too hot, so the picture is now {Quality.Name}");
            Begin();
        }

        void ToggleNumbers()
        {
            m_ShowsNumbers = !m_ShowsNumbers;
            PlayerPrefs.SetInt(k_NumbersKey, m_ShowsNumbers ? 1 : 0);
            PlayerPrefs.Save();
            // Counted from now.
            m_ShownAt = Time.unscaledTime;
            SteamNative.Stats(m_LastShown);
            ShowNumbersButton();
        }

        void ShowNumbersButton()
        {
            m_Numbers.text = "";
            m_NumbersBack.SetActive(m_ShowsNumbers);
            m_NumbersButton.Selected = m_ShowsNumbers;
        }

        bool IsStreaming => m_App != null && !m_HasEnded;

        public bool IsPlaying => m_IsOn && !m_Closing && IsInUse;

        // Steam has a use for it, as an Xbox controller's View button.
        public bool UsesMinus => true;

        bool IsSteamHeld => Time.unscaledTime < m_SteamUntil;

        public void Play(PadButtons buttons, Vector2 left, Vector2 right)
        {
            m_PlayedFrame = Time.frameCount;
            var pad = new XboxPad(buttons, left, right, IsSteamHeld);
            if (!m_HasPlayed && !pad.Equals(default))
            {
                m_HasPlayed = true;
                foreach (var one in Controllers.Pads)
                    Debug.Log($"[Steam] Played with {one.Status}");
            }
            Send(pad);
        }

        void Send(XboxPad pad)
        {
            if (m_PlugAt > 0f || pad.Equals(m_Pad))
                return;
            m_Pad = pad;
            SteamNative.Pad(pad);
        }

        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            if (!m_IsOn || gazeTarget != m_Picture.gameObject || GazeOnPicture() is not { } at)
                return false;
            m_Pressing = true;
            m_Dragging = false;
            Point(at);
            SteamNative.Press(true);
            return true;
        }

        public void EndPinch()
        {
            if (!m_Pressing)
                return;
            m_Pressing = false;
            SteamNative.Press(false);
        }

        void MoveMouse()
        {
            if (Time.unscaledTime < m_NextPoint || !m_Pressing && (!m_App.Value.IsDesktop || !IsInUse || m_Core.Gaze.Target != m_Picture.gameObject) || GazeOnPicture() is not { } at)
                return;
            var far = (at - m_Pointed).magnitude;
            m_Dragging |= m_Pressing && far > k_Drag;
            if (far < k_Move || m_Pressing && !m_Dragging)
                return;
            m_NextPoint = Time.unscaledTime + k_PointSeconds;
            Point(at);
        }

        void Point(Vector2 at)
        {
            m_Pointed = at;
            SteamNative.Point(at.x, at.y);
        }

        // Where the head points, 0 to 1 from the picture's top left, or null if it's away from it.
        Vector2? GazeOnPicture()
        {
            var screen = m_Picture.rectTransform;
            var head = m_Core.Gaze.transform;
            var ray = m_Core.Gaze.RayOverride ?? new Ray(head.position, head.forward);
            if (!new Plane(screen.forward, screen.position).Raycast(ray, out var distance))
                return null;
            var at = Rect.PointToNormalized(screen.rect, screen.InverseTransformPoint(ray.GetPoint(distance)));
            return new Vector2(at.x, 1f - at.y);
        }

        // An Xbox controller's button with the logo, pressed for a moment.
        void PressSteam() => m_SteamUntil = Time.unscaledTime + k_SteamSeconds;

        void ChangeQuality()
        {
            // From the one for a hot phone back to what was chosen.
            if (!m_IsTooHot)
                m_Quality = StreamQuality.Next(m_Carried);
            m_Carried = m_Quality;
            m_IsTooHot = false;
            m_Tried = 0;
            PlayerPrefs.SetInt(k_QualityKey, m_Quality);
            PlayerPrefs.Save();
            m_QualityButton.Text = StreamQuality.At(m_Quality).Name;
            // The same once more, sent differently. One that's being tried again asks for it anyway.
            if (m_TryAt <= 0f)
                m_ChangeAt = Time.unscaledTime + k_ChangeSeconds;
        }

        // Takes the PC's controller away and gives it one of the other kind. Some games only know one of them, and some only notice one that's plugged in while they run.
        void ChangePad()
        {
            m_PadKind = m_PadKind == SteamPad.Xbox ? SteamPad.PlayStation : SteamPad.Xbox;
            PlayerPrefs.SetInt(k_PadKey, (int)m_PadKind);
            PlayerPrefs.Save();
            m_PadButton.Text = PadName;
            Debug.Log($"[Steam] The {m_PadKind} controller from now on");
            if (!m_IsOn)
                return;
            SteamNative.Plug(SteamPad.None);
            m_PlugAt = Time.unscaledTime + k_UnpluggedSeconds;
        }

        string PadName => m_PadKind == SteamPad.PlayStation ? "PS pad" : "Xbox pad";

        void BuildStream(RectTransform bar)
        {
            var picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
            picture.transform.SetParent(m_Panel, false);
            picture.layer = m_Panel.gameObject.layer;
            m_Picture = picture.GetComponent<RawImage>();
            m_Picture.color = Color.black;
            m_Picture.uvRect = PagePicture.k_UpsideDown;
            m_Picture.rectTransform.sizeDelta = new Vector2(WorldUi.k_InnerWidth, k_PictureHeight);
            m_Words = M3.Text("Stream Words", m_Picture.rectTransform, "", M3Theme.Type.TitleMedium, Vector2.zero, k_Words, Color.white);

            m_Again = M3.Button("Again", m_Picture.rectTransform, "Try again", M3Button.Variant.Tonal, new Vector2(0f, -k_PictureHeight / 2f + 52f), Open, "refresh", 190f);
            m_Again.gameObject.SetActive(false);

            var buttons = M3.Group("Stream Buttons", bar, Vector2.zero, new Vector2(WorldUi.k_InnerWidth, k_ToolbarHeight));
            // Dark behind, to be read over any game.
            m_NumbersBack = M3.Surface("Numbers Back", m_Picture.rectTransform, new Vector2(0f, k_PictureHeight / 2f - 20f), new Vector2(600f, 28f), new Color(0f, 0f, 0f, 0.7f), 14f).gameObject;
            m_Numbers = M3.Text("Numbers", (RectTransform)m_NumbersBack.transform, "", M3Theme.Type.BodyMedium, Vector2.zero, new Vector2(584f, 24f), Color.white);
            const float width = WorldUi.k_InnerWidth / 7f;
            m_PadKind = PlayerPrefs.GetInt(k_PadKey, (int)SteamPad.Xbox) == (int)SteamPad.PlayStation ? SteamPad.PlayStation : SteamPad.Xbox;
            M3Button Item(int i, string icon, string label, UnityEngine.Events.UnityAction pressed) =>
                M3.ToolbarItem(label, buttons, icon, label, new Vector2(-WorldUi.k_InnerWidth / 2f + (i + 0.5f) * width, 0f), width, pressed);
            // It stays open meanwhile. Closing the window ends it.
            Item(0, "arrow_back", "Your PC", () => m_Core.Demos.ShowPage("steam"));
            Item(1, "apps", "Steam menu", PressSteam);
            m_PadButton = Item(2, "sports_esports", PadName, ChangePad);
            m_QualityButton = Item(3, "tune", StreamQuality.At(m_Quality).Name, ChangeQuality);
            m_Big = Item(4, "fullscreen", "Big screen", () => m_Core.Demos.ToggleFull(m_Panel));
            m_Theatre = Item(5, "movie", "Theatre", () => m_Core.Demos.ShowTheatre(m_Panel, !m_Core.Demos.IsTheatre(gameObject.scene)));
            m_NumbersButton = Item(6, "speed", "Numbers", ToggleNumbers);
            m_ShowsNumbers = PlayerPrefs.GetInt(k_NumbersKey, 0) != 0;
            ShowNumbersButton();
            LayOut(false);
        }

        // Full screen it has no edge.
        void LayOut(bool full)
        {
            m_IsFull = full;
            m_Panel.sizeDelta = new Vector2(WorldUi.k_InnerWidth, k_PictureHeight) + (full ? 0f : 2f * WorldUi.k_Edge) * Vector2.one;
        }
    }
}
