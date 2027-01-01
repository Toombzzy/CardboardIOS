using System.Collections.Generic;
using CardboardXR.Demos.YouTube;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.Steam
{
    // The user's own gaming PC, which runs Sunshine, in a window. For now it finds the PC, pairs with it and shows what it can start; the picture comes next.
    //   Talking to the PC is a framework's work (Native/Steam), which also keeps the keys, in the iOS Keychain. The address is kept here.
    // iOS only. Logs [Steam], without the address, the PIN or any name.
    public class SteamDemo : Demo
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
        readonly List<(GameObject cell, TMP_Text title)> m_Cells = new();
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
        public override bool CanSleep => SteamNative.State != SteamState.Pairing;

        public override void OnDemoEnter(CoreServices core)
        {
            core.HandTracker.enabled = true;
            BuildPanel();
            m_IsReady = SteamNative.k_Available && SteamNative.IsBuilt;
            PcAddress.TryParse(PlayerPrefs.GetString(k_AddressKey, ""), out m_Address);
            Debug.Log($"[Steam] {(m_IsReady ? "Ready" : "Not in this copy of the app")}, its address: {m_Address.Kind}");
            Connect();
        }

        public override void OnDemoExit(CoreServices core) => SteamNative.Cancel();

        // Back from Settings, Tailscale, or what iOS asked about the home network.
        void OnApplicationFocus(bool focus)
        {
            if (focus && m_Panel != null && SteamWords.MayBeMended(SteamNative.State, SteamNative.Problem))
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

            // The words move up for the PIN and the list.
            var isList = state == SteamState.Ready && m_Told == null;
            m_Line.rectTransform.anchoredPosition = new Vector2(0f, pin.Length > 0 ? 66f : isList ? 92f : 0f);
            for (var i = 0; i < m_Cells.Count; i++)
            {
                var has = isList && i < apps.Count;
                m_Cells[i].cell.SetActive(has);
                if (has)
                    m_Cells[i].title.text = apps[i].Title;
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
                var cell = M3.Surface($"App {i + 1}", m_Main, at, new Vector2(k_CellWidth, k_CellHeight), M3Theme.SurfaceContainerHighest, M3Theme.k_ShapeFull);
                M3.Icon("Icon", cell.rectTransform, "sports_esports", 24f, new Vector2(-k_CellWidth / 2f + 32f, 0f), M3Theme.OnSurfaceVariant);
                var title = M3.Text("Title", cell.rectTransform, "", M3Theme.Type.TitleMedium, new Vector2(20f, 0f), new Vector2(k_CellWidth - 88f, 24f),
                    alignment: TextAlignmentOptions.Left);
                title.textWrappingMode = TextWrappingModes.NoWrap;
                m_Cells.Add((cell.gameObject, title));
            }
            m_More = M3.Text("More", m_Main, "", M3Theme.Type.BodyMedium, new Vector2(0f, -top + 50f), new Vector2(k_Words.x, 22f), M3Theme.OnSurfaceVariant);
            m_Speed = M3.Text("Speed", m_Main, "", M3Theme.Type.BodyMedium, new Vector2(0f, -top + 24f), new Vector2(WorldUi.k_InnerWidth - 48f, 22f), M3Theme.OnSurface);

            m_Typing = WorldUi.CreateGroup("Typing", m_Panel);
            m_Keyboard = SearchKeyboard.ForEntry(m_Typing, "Your PC's address, such as 100.101.102.103", "Done");
            m_Keyboard.Submitted += Typed;
            m_Typing.gameObject.SetActive(false);

            var bar = WorldUi.Bar("Buttons", m_Panel, k_ToolbarHeight);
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
        }
    }
}
