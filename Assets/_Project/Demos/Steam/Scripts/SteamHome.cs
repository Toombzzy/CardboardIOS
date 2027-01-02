using System.Collections.Generic;
using CardboardXR.Demos.YouTube;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.Steam
{
    // Steam's page in the app library: what the user's gaming PC can start, as tiles like their own games', each of which opens in Steam's window (SteamDemo). Until the PC is paired, and when
    // it doesn't answer, it says what to do and has the buttons for it. Logs [Steam], without the address, the PIN or any name.
    public sealed class SteamHome : HomePage
    {
        const float k_LookSeconds = 0.1f;
        const float k_ConfirmSeconds = 4f;
        static readonly Color k_Blue = new(0.1f, 0.3f, 0.42f);
        static readonly Color k_Slate = new(0.22f, 0.27f, 0.36f);

        readonly List<InstalledGame> m_Games = new();
        int m_SeenChanges = -1;
        SearchKeyboard m_Keyboard;
        TMP_Text m_Where;
        TMP_Text m_Line;
        TMP_Text m_Pin;
        M3Button m_Connect;
        M3Button m_Pair;
        M3Button m_Forget;
        float m_NextLook;
        float m_ForgetUntil;
        bool m_IsTyping;
        // What's shown, so that it's only laid out again when it changes.
        (SteamState state, SteamProblem problem, bool hasPin, int delay, bool isPlaying)? m_Shown;
        // Something about the address, until the next thing that's done.
        string m_Told;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Shelve() => Add("steam", () => new SteamHome());

        public override IReadOnlyList<InstalledGame> Games
        {
            get
            {
                if (m_SeenChanges == SteamPc.Changes)
                    return m_Games;
                m_SeenChanges = SteamPc.Changes;
                m_Games.Clear();
                foreach (var app in SteamPc.Apps)
                    m_Games.Add(new InstalledGame { App = "steam", File = app.Id, Title = app.Title, Console = "On your PC", Icon = app.IsDesktop ? "aspect_ratio" : "sports_esports", Logo = app.IsBigPicture ? "steam" : null,
                        Tint = app.IsDesktop ? k_Slate : k_Blue });
                return m_Games;
            }
        }

        public override string Prompt => m_Prompt;
        string m_Prompt = "";
        public override string OwnName => "Your PC";
        public override string OwnIcon => "settings";
        public override bool IsWhole => m_IsTyping;

        public override void Build(RectTransform own, RectTransform whole)
        {
            var words = Size.x - 24f;
            m_Where = M3.Text("Address", own, "", M3Theme.Type.BodyMedium, new Vector2(0f, 79f), new Vector2(words, 22f), M3Theme.OnSurfaceVariant);
            m_Line = M3.Text("Words", own, "", M3Theme.Type.BodyLarge, Vector2.zero, Vector2.zero);
            m_Pin = M3.Text("PIN", own, "", M3Theme.Type.HeadlineSmall, new Vector2(Size.x / 4f, 30f), new Vector2(Size.x / 2f - 12f, 84f), M3Theme.Primary);
            m_Pin.fontSize = 76f;
            // Whole, whatever its size: cut short to fit, it would be a different number.
            m_Pin.textWrappingMode = TextWrappingModes.NoWrap;
            m_Pin.overflowMode = TextOverflowModes.Overflow;

            var items = new (string icon, string label, UnityEngine.Events.UnityAction pressed)[]
            {
                ("bolt", "Connect", Connect), ("lock_open", "Pair", PairOrStop), ("keyboard", "Address", Type), ("add", "Paste", Paste), ("delete", "Forget", Forget),
            };
            var width = Size.x / items.Length;
            M3Button Item(int i) => M3.ToolbarItem(items[i].label, own, items[i].icon, items[i].label, new Vector2(-Size.x / 2f + (i + 0.5f) * width, -52f), width, items[i].pressed);
            m_Connect = Item(0);
            m_Pair = Item(1);
            Item(2);
            Item(3);
            m_Forget = Item(4);

            m_Keyboard = SearchKeyboard.ForEntry(M3.Group("Typing", whole, Vector2.zero, whole.sizeDelta), "Your PC's address, such as 100.101.102.103", "Done");
            m_Keyboard.Submitted += Typed;
            M3.IconButton("Back", whole, "close", M3Button.Variant.Tonal, new Vector2(whole.sizeDelta.x / 2f - 30f, whole.sizeDelta.y / 2f - 30f), () => m_IsTyping = false, 44f);
            Refresh(true);
        }

        public override void OnShown(bool shown)
        {
            Application.focusChanged -= OnFocus;
            if (!shown)
            {
                m_IsTyping = WantsOwn = false;
                m_ForgetUntil = 0f;
                return;
            }
            Application.focusChanged += OnFocus;
            Debug.Log($"[Steam] {(SteamPc.IsBuilt ? "Ready" : "Not in this copy of the app")}, its address: {SteamPc.Address.Kind}");
            Connect();
        }

        // Back from Settings, Tailscale, or what iOS asked about the home network.
        void OnFocus(bool focus)
        {
            if (focus && SteamWords.MayBeMended(SteamNative.State, SteamNative.Problem))
                Connect();
        }

        public override void Update()
        {
            if (Time.unscaledTime < m_NextLook)
                return;
            m_NextLook = Time.unscaledTime + k_LookSeconds;
            SteamPc.Update();
            Refresh(false);
            var forget = Time.unscaledTime < m_ForgetUntil ? "Sure?" : "Forget";
            if (m_Forget.Text != forget)
                m_Forget.Text = forget;
        }

        void Connect()
        {
            m_Told = null;
            SteamPc.Look();
            Refresh(true);
        }

        // Pairs, or stops that.
        void PairOrStop()
        {
            m_Told = null;
            if (SteamNative.State == SteamState.Pairing)
            {
                SteamNative.Cancel();
                Connect();
                return;
            }
            SteamNative.Pair();
            Refresh(true);
        }

        void Type()
        {
            m_Keyboard.Text = SteamPc.Address.ToString();
            m_IsTyping = true;
        }

        void Typed(string text)
        {
            if (!PcAddress.TryParse(text, out var address))
            {
                m_Keyboard.ShowMessage(SteamWords.k_BadAddress);
                return;
            }
            m_IsTyping = false;
            Use(address);
        }

        // iOS asks the user whether to allow it.
        void Paste()
        {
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
            // What it was still asking the last one is over.
            if (!SteamPc.IsPlaying)
                SteamNative.Cancel();
            SteamPc.Address = address;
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
            SteamPc.Forget();
            Refresh(true);
        }

        void Refresh(bool anyway)
        {
            var state = SteamNative.State;
            var problem = SteamNative.Problem;
            var pin = state == SteamState.Pairing ? SteamNative.Pin : "";
            var now = (state, problem, pin.Length > 0, SteamNative.Delay, SteamPc.IsPlaying);
            if (!anyway && m_Shown.Equals(now))
                return;
            if (now.Delay > 0 && m_Shown?.delay != now.Delay)
                Debug.Log($"[Steam] The PC answers in {now.Delay} ms, {SteamNative.WorstDelay} at worst, over {(SteamNative.IsOnWifi ? "Wi-Fi" : "mobile data")}. HEVC: {(SteamNative.HasHevc ? "yes" : "no")}");
            m_Shown = now;
            Show(state, problem, pin, SteamNative.PcName, now.Delay, SteamNative.WorstDelay, SteamPc.IsBuilt || Application.isEditor);
        }

        void Show(SteamState state, SteamProblem problem, string pin, string pc, int delay, int worst, bool isBuilt)
        {
            var address = SteamPc.Address;
            var speed = state == SteamState.Ready ? SteamWords.Speed(delay, worst) : "";
            m_Where.text = address.IsSet ? address.ToString() : "No address yet";
            m_Line.text = m_Told ?? (!SteamNative.k_Available && !Application.isEditor ? "Steam only works on an iPhone."
                : !isBuilt ? "This copy of the app was made without PC streaming in it."
                : !address.IsSet ? SteamWords.k_NoAddress
                : SteamPc.IsPlaying ? "Something from your PC is open."
                : SteamWords.For(state, problem, pin.Length > 0, pc) + (state != SteamState.Ready ? "" : "\n" + (SteamPc.Apps.Count == 0 ? "There's nothing on its list yet. Add something in Sunshine on the PC." : speed)));
            m_Prompt = SteamPc.IsPlaying || state != SteamState.Ready ? "Look at one to see what it is" : SteamWords.Usual(delay);
            // Spaced, so that it's read one digit at a time. The words make room for it.
            m_Pin.text = string.Join(" ", pin.ToCharArray());
            m_Line.rectTransform.anchoredPosition = new Vector2(pin.Length > 0 ? -Size.x / 4f : 0f, 29f);
            m_Line.rectTransform.sizeDelta = new Vector2(pin.Length > 0 ? Size.x / 2f - 24f : Size.x - 24f, 78f);

            var isFree = isBuilt && address.IsSet && !SteamPc.IsPlaying;
            m_Connect.Interactable = isFree && state is not (SteamState.Looking or SteamState.Pairing);
            m_Pair.Interactable = isFree && (state == SteamState.Pairing || SteamWords.CanPair(state, problem));
            m_Pair.Text = state == SteamState.Pairing ? "Stop" : "Pair";
            m_Pair.Icon = state == SteamState.Pairing ? "close" : "lock_open";
            m_Forget.Interactable = isFree;
        }
    }
}
