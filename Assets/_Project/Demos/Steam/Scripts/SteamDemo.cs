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
    // The user's own gaming PC, which runs Sunshine, in a window: it finds the PC, pairs with it, and shows and plays what's opened on it.
    //   Joy-Cons are an Xbox controller to the PC while the window is in use. A pinch on the picture is the mouse's left button there, and on the desktop the mouse goes where the head points.
    //   Talking to the PC is a framework's work (Native/Steam), which also keeps the keys, in the iOS Keychain. The address is kept here.
    // iOS only. Logs [Steam], without the address, the PIN or any name.
    public class SteamDemo : Demo, IControllerGame, IPinchHandler
    {
        const string k_AddressKey = "Steam.Address";
        const float k_ToolbarHeight = 84f;
        const float k_LookSeconds = 0.1f;
        const float k_ConfirmSeconds = 4f;
        const int k_Columns = 2;
        const int k_Rows = 3;
        const float k_CellWidth = 320f;
        const float k_CellHeight = 56f;
        const float k_CellGap = 12f;
        static readonly Vector2 k_Words = new(600f, 200f);

        RectTransform m_Panel;
        RectTransform m_Main;
        RectTransform m_Typing;
        SearchKeyboard m_Keyboard;
        TMP_Text m_Where;
        TMP_Text m_Line;
        TMP_Text m_Pin;
        TMP_Text m_More;
        TMP_Text m_Speed;
        readonly List<M3Button> m_Cells = new();
        List<PcApp> m_Apps = new();
        M3Button m_Connect;
        M3Button m_Pair;
        M3Button m_Forget;

        PcAddress m_Address;
        bool m_IsReady;
        float m_NextLook;
        float m_ForgetUntil;
        // What's shown, so that it's only laid out again when it changes.
        (SteamState state, SteamProblem problem, bool hasPin, int delay)? m_Shown;
        // Something about the address, until the next thing that's done.
        string m_Told;

        // The PIN stays readable while the user looks at the PC.
        public override bool CanSleep => m_App == null && SteamNative.State != SteamState.Pairing;
        // The PC goes on whether anybody looks or not, so the picture does too.
        public override float BackgroundSeconds => m_App != null ? 0f : 1f;
        public override float FullAcross => VisionSettings.GameSize.Value;
        public override float DwellSeconds => m_App != null ? WindowFocus.k_GameDwellSeconds : base.DwellSeconds;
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
            m_Quality = PlayerPrefs.GetInt(k_QualityKey, 0);
            m_IsReady = SteamNative.k_Available && SteamNative.IsBuilt;
            PcAddress.TryParse(PlayerPrefs.GetString(k_AddressKey, ""), out m_Address);
            Debug.Log($"[Steam] {(m_IsReady ? "Ready" : "Not in this copy of the app")}, its address: {m_Address.Kind}");
            Connect();
        }

        public override void OnDemoExit(CoreServices core)
        {
            m_Closing = true;
            m_Sound.On = false;
            SteamNative.Cancel();
            DropPicture();
        }

        // Back from Settings, Tailscale, or what iOS asked about the home network.
        void OnApplicationFocus(bool focus)
        {
            if (focus && m_App == null && m_Panel != null && SteamWords.MayBeMended(SteamNative.State, SteamNative.Problem))
                Connect();
        }

        void Connect()
        {
            m_Told = null;
            if (m_IsReady && m_Address.IsSet)
                SteamNative.Look(m_Address.Host, m_Address.Port);
            Refresh(true);
        }

        // Pairs, or stops that.
        void PairOrStop()
        {
            m_Told = null;
            if (SteamNative.State == SteamState.Pairing)
            {
                Connect();
                return;
            }
            SteamNative.Pair();
            Refresh(true);
        }

        void Type()
        {
            var open = !m_Typing.gameObject.activeSelf;
            m_Typing.gameObject.SetActive(open);
            m_Main.gameObject.SetActive(!open);
            if (open)
                m_Keyboard.Text = m_Address.ToString();
        }

        void Typed(string text)
        {
            if (!PcAddress.TryParse(text, out var address))
            {
                m_Keyboard.ShowMessage(SteamWords.k_BadAddress);
                return;
            }
            Type();
            Use(address);
        }

        // iOS asks the user whether to allow it.
        void Paste()
        {
            if (m_Typing.gameObject.activeSelf)
                Type();
            if (PcAddress.TryParse(GUIUtility.systemCopyBuffer, out var address))
            {
                Use(address);
                return;
            }
            m_Told = SteamWords.k_BadPaste;
            Refresh(true);
        }

        void Use(PcAddress address)
        {
            m_Address = address;
            PlayerPrefs.SetString(k_AddressKey, address.ToString());
            PlayerPrefs.Save();
            Debug.Log($"[Steam] A new address: {address.Kind}");
            Connect();
        }

        // Pressed twice, as it means typing a PIN in again.
        void Forget()
        {
            if (Time.unscaledTime >= m_ForgetUntil)
            {
                m_ForgetUntil = Time.unscaledTime + k_ConfirmSeconds;
                return;
            }
            m_ForgetUntil = 0f;
            m_Told = null;
            SteamNative.Forget();
            m_Address = default;
            PlayerPrefs.DeleteKey(k_AddressKey);
            PlayerPrefs.Save();
            Debug.Log("[Steam] Forgot the PC and the keys");
            Refresh(true);
        }

        void Update()
        {
            if (m_App != null)
            {
                Stream();
                return;
            }
            if (m_Panel == null || Time.unscaledTime < m_NextLook)
                return;
            m_NextLook = Time.unscaledTime + k_LookSeconds;
            Refresh(false);
            m_Forget.Text = Time.unscaledTime < m_ForgetUntil ? "Sure?" : "Forget";
        }

        void Refresh(bool anyway)
        {
            var state = SteamNative.State;
            var problem = SteamNative.Problem;
            var pin = state == SteamState.Pairing ? SteamNative.Pin : "";
            var now = (state, problem, pin.Length > 0, SteamNative.Delay);
            if (!anyway && m_Shown.Equals(now))
                return;
            if (m_Shown?.state != state || m_Shown?.problem != problem)
                Log(state, problem);
            if (now.Delay > 0 && m_Shown?.delay != now.Delay)
                Debug.Log($"[Steam] The PC answers in {now.Delay} ms, {SteamNative.WorstDelay} at worst, over {(SteamNative.IsOnWifi ? "Wi-Fi" : "mobile data")}. HEVC: {(SteamNative.HasHevc ? "yes" : "no")}");
            m_Shown = now;
            Show(state, problem, pin, SteamNative.PcName, state == SteamState.Ready ? PcApp.Parse(SteamNative.Apps) : new List<PcApp>());
            m_Speed.text = state == SteamState.Ready && m_Told == null ? SteamWords.Speed(now.Delay, SteamNative.WorstDelay) : "";
        }

        static void Log(SteamState state, SteamProblem problem)
        {
            if (state == SteamState.Failed)
                Debug.LogWarning($"[Steam] Failed: {problem} ({SteamNative.Detail}), Tailscale {(SteamNative.TailscaleIsOn ? "on" : "off")}");
            else if (state != SteamState.Off)
                Debug.Log($"[Steam] {state}{(problem != SteamProblem.None ? $", {problem}" : "")}, Tailscale {(SteamNative.TailscaleIsOn ? "on" : "off")}");
        }

        void Show(SteamState state, SteamProblem problem, string pin, string pc, List<PcApp> apps)
        {
            m_Where.text = m_Address.IsSet ? m_Address.ToString() : "No address yet";
            m_Line.text = m_Told ?? (!SteamNative.k_Available && !Application.isEditor ? "Steam only works on an iPhone."
                : !m_IsReady && !Application.isEditor ? "This copy of the app was made without PC streaming in it."
                : !m_Address.IsSet ? SteamWords.k_NoAddress
                : SteamWords.For(state, problem, pin.Length > 0, pc));
            // Spaced, so that it's read one digit at a time.
            m_Pin.text = string.Join(" ", pin.ToCharArray());

            m_Apps = apps;
            // The words move up for the PIN and the list.
            var isList = state == SteamState.Ready && m_Told == null;
            m_Line.rectTransform.anchoredPosition = new Vector2(0f, pin.Length > 0 ? 66f : isList ? 92f : 0f);
            for (var i = 0; i < m_Cells.Count; i++)
            {
                var has = isList && i < apps.Count;
                m_Cells[i].gameObject.SetActive(has);
                if (has)
                    m_Cells[i].Text = apps[i].Title;
            }
            m_More.text = !isList ? "" : apps.Count == 0 ? "Nothing yet. Add something in Sunshine on the PC."
                : apps.Count > m_Cells.Count ? $"and {apps.Count - m_Cells.Count} more" : "";

            m_Connect.Interactable = m_IsReady && m_Address.IsSet && state is not (SteamState.Looking or SteamState.Pairing);
            m_Pair.Interactable = m_IsReady && m_Address.IsSet && (state == SteamState.Pairing || SteamWords.CanPair(state, problem));
            m_Pair.Text = state == SteamState.Pairing ? "Stop" : "Pair";
            m_Pair.Icon = state == SteamState.Pairing ? "close" : "lock_open";
            m_Forget.Interactable = m_IsReady && m_Address.IsSet;
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Steam Window", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            m_Main = WorldUi.CreateGroup("Main", m_Panel);
            var top = WorldUi.k_InnerHeight / 2f;
            M3.Text("Title", m_Main, "Your gaming PC", M3Theme.Type.TitleLarge, new Vector2(0f, top - 30f), new Vector2(k_Words.x, 30f));
            m_Where = M3.Text("Address", m_Main, "", M3Theme.Type.BodyMedium, new Vector2(0f, top - 56f), new Vector2(k_Words.x, 22f), M3Theme.OnSurfaceVariant);
            m_Line = M3.Text("Words", m_Main, "", M3Theme.Type.BodyLarge, Vector2.zero, k_Words);
            m_Pin = M3.Text("PIN", m_Main, "", M3Theme.Type.HeadlineSmall, new Vector2(0f, -36f), new Vector2(k_Words.x, 110f), M3Theme.Primary);
            m_Pin.fontSize = 88f;
            // Whole, whatever its size: cut short to fit, it would be a different number.
            m_Pin.textWrappingMode = TextWrappingModes.NoWrap;
            m_Pin.overflowMode = TextOverflowModes.Overflow;

            for (var i = 0; i < k_Columns * k_Rows; i++)
            {
                var at = new Vector2((i % k_Columns - (k_Columns - 1) / 2f) * (k_CellWidth + k_CellGap), 34f - i / k_Columns * (k_CellHeight + k_CellGap));
                var which = i;
                var cell = M3.Button($"App {i + 1}", m_Main, "App", M3Button.Variant.Tonal, at, () => Open(which), "play_arrow", k_CellWidth);
                cell.Label.textWrappingMode = TextWrappingModes.NoWrap;
                cell.Label.overflowMode = TextOverflowModes.Ellipsis;
                m_Cells.Add(cell);
            }
            m_More = M3.Text("More", m_Main, "", M3Theme.Type.BodyMedium, new Vector2(0f, -top + 50f), new Vector2(k_Words.x, 22f), M3Theme.OnSurfaceVariant);
            m_Speed = M3.Text("Speed", m_Main, "", M3Theme.Type.BodyMedium, new Vector2(0f, -top + 24f), new Vector2(WorldUi.k_InnerWidth - 48f, 22f), M3Theme.OnSurface);

            m_Typing = WorldUi.CreateGroup("Typing", m_Panel);
            m_Keyboard = SearchKeyboard.ForEntry(m_Typing, "Your PC's address, such as 100.101.102.103", "Done");
            m_Keyboard.Submitted += Typed;
            m_Typing.gameObject.SetActive(false);

            var bar = m_Buttons = M3.Group("Buttons", WorldUi.Bar("Bar", m_Panel, k_ToolbarHeight), Vector2.zero, new Vector2(WorldUi.k_InnerWidth, k_ToolbarHeight));
            var places = new (string icon, string label, UnityEngine.Events.UnityAction pressed)[]
            {
                ("bolt", "Connect", Connect), ("lock_open", "Pair", PairOrStop), ("keyboard", "Address", Type), ("add", "Paste", Paste), ("delete", "Forget", Forget),
            };
            const float across = WorldUi.k_InnerWidth;
            var width = across / places.Length;
            M3Button Item(int i) => M3.ToolbarItem(places[i].label, bar, places[i].icon, places[i].label, new Vector2(-across / 2f + (i + 0.5f) * width, 0f), width, places[i].pressed);
            m_Connect = Item(0);
            m_Pair = Item(1);
            Item(2);
            Item(3);
            m_Forget = Item(4);
            BuildStream((RectTransform)bar.parent);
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
        const int k_StatsCount = 13;
        // The mouse: how far the head has to turn for it to move, as a share of the picture, and how far while pinching before it's a drag and not a click that wasn't quite still.
        const float k_Move = 0.0015f;
        const float k_Drag = 0.02f;
        const float k_PointSeconds = 1f / 30f;

        CoreServices m_Core;
        SteamSound m_Sound;
        RectTransform m_Buttons;
        RectTransform m_StreamButtons;
        RawImage m_Picture;
        TMP_Text m_Words;
        M3Button m_QualityButton;
        M3Button m_Big;
        M3Button m_Theatre;
        Texture2D m_Texture;
        readonly HalfPicture m_Half = new();
        // Since it was last asked for.
        bool m_HasPicture;
        float m_AskedAt;
        bool m_IsFull;
        // What's open on the PC, or null.
        PcApp? m_App;
        int m_Quality;
        bool m_Closing;
        bool m_IsOn;
        bool m_WasOn;
        float m_OnSince;
        int m_Tried;
        // When to try again, or 0.
        float m_TryAt;
        XboxPad m_Pad;
        int m_PlayedFrame = -1;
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

        void Open(int which)
        {
            if (which >= m_Apps.Count || SteamNative.State != SteamState.Ready)
                return;
            m_App = m_Apps[which];
            m_Tried = 0;
            m_WasOn = m_IsTooHot = m_WasTooHot = false;
            Debug.Log($"[Steam] Opening {(m_App.Value.IsDesktop ? "the desktop" : "an app")}");
            ShowStream(true);
            Begin();
        }

        void Begin()
        {
            m_TryAt = 0f;
            m_IsOn = m_HasPicture = false;
            m_AskedAt = Time.unscaledTime;
            m_Pad = default;
            m_Pointed = -Vector2.one;
            var how = Quality;
            int.TryParse(m_App.Value.Id, out var id);
            Say(m_IsTooHot ? "Your phone is very hot, so the picture is made lighter for now…" : m_WasOn ? "Reconnecting…" :
                $"Opening {m_App.Value.Title} on your PC…" + (SteamNative.IsOnWifi ? "" : $"\nOn mobile data this takes about {how.GigabytesAnHour:F0} GB an hour."));
            SteamNative.Play(id, how.Width, how.Height, StreamQuality.k_PerSecond, how.Megabits * 1000);
            Debug.Log($"[Steam] Asked for {how.Name}");
        }

        StreamQuality Quality => m_IsTooHot ? StreamQuality.Lightest : StreamQuality.At(m_Quality);

        // Back to the list. It goes on running on the PC. told: why, or null if the user wanted to.
        void Leave(string told)
        {
            m_App = null;
            m_IsOn = false;
            m_TryAt = 0f;
            m_Sound.On = false;
            if (m_Core.Demos.IsFull(gameObject.scene))
                m_Core.Demos.ToggleFull(m_Panel);
            SteamNative.Leave();
            DropPicture();
            ShowStream(false);
            Connect();
            m_Told = told;
            Refresh(true);
        }

        void Stream()
        {
            var full = m_Core.Demos.IsFull(gameObject.scene);
            if (full != m_IsFull)
                LayOut(full);
            PlayerBar.Label(m_Big, full ? "fullscreen_exit" : "fullscreen", full ? "Window" : "Big screen");
            var theatre = m_Core.Demos.IsTheatre(gameObject.scene);
            if (m_Theatre.Selected != theatre)
                m_Theatre.Selected = theatre;
            if (m_TryAt > 0f)
            {
                if (Time.unscaledTime >= m_TryAt)
                    Begin();
                return;
            }
            switch (SteamNative.Stream)
            {
                case SteamStream.On:
                    if (!m_IsOn)
                    {
                        m_IsOn = m_WasOn = true;
                        m_OnSince = m_StatsAt = m_ShownAt = Time.unscaledTime;
                        Array.Clear(m_LastStats, 0, m_LastStats.Length);
                        Array.Clear(m_LastShown, 0, m_LastShown.Length);
                        m_Sound.On = true;
                        Debug.Log($"[Steam] Playing, over {(SteamNative.IsOnWifi ? "Wi-Fi" : "mobile data")}");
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
                    MoveMouse();
                    // Nobody plays while a menu is open, or another window is in use. Nothing may stay held on the PC then.
                    if (m_PlayedFrame != Time.frameCount)
                        Send(new XboxPad(PadButtons.None, Vector2.zero, Vector2.zero, IsSteamHeld));
                    LogStats(false);
                    ShowNumbers();
                    Cool();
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
                Leave(SteamWords.For(problem));
                return;
            }
            m_Tried++;
            m_TryAt = Time.unscaledTime + k_TrySeconds;
            Say("Reconnecting…");
        }

        // iOS cuts the connection soon after the app is out of sight, so it's ended properly, and taken up again after.
        void OnApplicationPause(bool paused)
        {
            if (m_App == null || m_Closing)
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
            Debug.Log($"[Steam] {Since(0) / seconds:F0} pictures a second came, {Since(1) / seconds:F0} read in {m_Stats[4]:F1} ms each, {Since(2) / seconds:F0} overtaken, {Since(3):F0} broken{(m_Stats[12] != 0f ? $" ({m_Stats[12]:F0})" : "")}; " +
                      $"{m_Stats[5]:F0} ms there and back, give or take {m_Stats[6]:F0}; {8f * Since(7) / seconds:F1} Mb/s; packets {Since(8):F0} made good, {Since(9):F0} lost; {Since(10):F0} gaps in the sound");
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
            m_Numbers.text = NumbersOf(Since(1) / seconds, m_Stats[5], m_Stats[4], Since(9), 8f * Since(7) / seconds);
            Array.Copy(m_Stats, m_LastShown, m_Stats.Length);
        }

        static string NumbersOf(float pictures, float delay, float read, float lost, float megabits) =>
            $"{pictures:F0} fps   {delay:F0} ms delay   {read:F0} ms to read   {lost:F0} lost   {megabits:F1} Mb/s";

        // Only once iOS itself would slow the phone down, not before.
        void Cool()
        {
            if (m_WasTooHot || !DeviceState.IsHot || StreamQuality.At(m_Quality).Height == StreamQuality.Lightest.Height)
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

        public bool IsPlaying => m_IsOn && !m_Closing && IsInUse;

        // Steam has a use for it, as an Xbox controller's View button.
        public bool UsesMinus => true;

        bool IsSteamHeld => Time.unscaledTime < m_SteamUntil;

        public void Play(PadButtons buttons, Vector2 left, Vector2 right)
        {
            m_PlayedFrame = Time.frameCount;
            Send(new XboxPad(buttons, left, right, IsSteamHeld));
        }

        void Send(XboxPad pad)
        {
            if (pad.Equals(m_Pad))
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
                m_Quality = StreamQuality.Next(m_Quality);
            m_IsTooHot = false;
            PlayerPrefs.SetInt(k_QualityKey, m_Quality);
            PlayerPrefs.Save();
            m_QualityButton.Text = StreamQuality.At(m_Quality).Name;
            // The same once more, sent differently.
            m_Sound.On = false;
            Begin();
        }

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

            m_StreamButtons = M3.Group("Stream Buttons", bar, Vector2.zero, new Vector2(WorldUi.k_InnerWidth, k_ToolbarHeight));
            // Dark behind, to be read over any game.
            m_NumbersBack = M3.Surface("Numbers Back", m_Picture.rectTransform, new Vector2(0f, k_PictureHeight / 2f - 20f), new Vector2(520f, 28f), new Color(0f, 0f, 0f, 0.7f), 14f).gameObject;
            m_Numbers = M3.Text("Numbers", (RectTransform)m_NumbersBack.transform, "", M3Theme.Type.BodyMedium, Vector2.zero, new Vector2(500f, 24f), Color.white);
            const float width = WorldUi.k_InnerWidth / 6f;
            M3Button Item(int i, string icon, string label, UnityEngine.Events.UnityAction pressed) =>
                M3.ToolbarItem(label, m_StreamButtons, icon, label, new Vector2(-WorldUi.k_InnerWidth / 2f + (i + 0.5f) * width, 0f), width, pressed);
            Item(0, "arrow_back", "Leave", () => Leave(null));
            Item(1, "sports_esports", "Steam menu", PressSteam);
            m_QualityButton = Item(2, "tune", StreamQuality.At(m_Quality).Name, ChangeQuality);
            m_Big = Item(3, "fullscreen", "Big screen", () => m_Core.Demos.ToggleFull(m_Panel));
            m_Theatre = Item(4, "movie", "Theatre", () => m_Core.Demos.ShowTheatre(m_Panel, !m_Core.Demos.IsTheatre(gameObject.scene)));
            m_NumbersButton = Item(5, "speed", "Numbers", ToggleNumbers);
            m_ShowsNumbers = PlayerPrefs.GetInt(k_NumbersKey, 0) != 0;
            ShowNumbersButton();
            ShowStream(false);
        }

        // The window for the picture, or for the list.
        void ShowStream(bool on)
        {
            m_Picture.gameObject.SetActive(on);
            m_StreamButtons.gameObject.SetActive(on);
            m_Buttons.gameObject.SetActive(!on);
            m_Typing.gameObject.SetActive(false);
            m_Main.gameObject.SetActive(!on);
            m_QualityButton.Text = Quality.Name;
            if (on)
                LayOut(false);
            else
                m_Panel.sizeDelta = WorldUi.WindowSize;
        }

        // Full screen it has no edge.
        void LayOut(bool full)
        {
            m_IsFull = full;
            m_Panel.sizeDelta = new Vector2(WorldUi.k_InnerWidth, k_PictureHeight) + (full ? 0f : 2f * WorldUi.k_Edge) * Vector2.one;
        }
    }
}
