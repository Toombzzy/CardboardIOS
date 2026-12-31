using System;
using System.Collections.Generic;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The settings menu: every VisionSettings setting, a page at a time, in the app library's place above
    // the settings panel, which its Settings button shows and hides. Only one of the two shows. Pages
    // are down the left; each setting is a row with minus and plus buttons for a step and a slider to
    // jump along, or an on/off button. Changes show at once and are saved. Looking at a row says what
    // it does, along the bottom, beside the buttons that put the page or everything back (the last is
    // pressed twice). Rows are made from the list as each page is first opened, so a new setting needs
    // only its line in VisionSettings. Lives on the Demos object, as AppLibrary does. Logs [Settings].
    public class VisionPanel : MonoBehaviour
    {
        // In dp. As tall as the apps' windows: what doesn't fit is scrolled to (MenuScroll), the pages at the left and the settings each by themselves.
        public const float k_Width = 800f;
        public const float k_Height = WorldUi.k_WindowHeight;
        const float k_InnerHeight = k_Height - 2f * WorldUi.k_Edge;
        const float k_Padding = 10f;
        // Under it, as an app's buttons are.
        const float k_FooterHeight = 60f;
        // More settings than this on a page are too many to look through.
        public const int k_MaxRows = 8;
        // The buttons in the rows are made this much smaller, which keeps them clear of each other; what's written beside them isn't.
        const float k_ButtonScale = 0.78f;
        const float k_RowButton = M3Theme.k_Target * k_ButtonScale;
        // Neither goes into the window's height evenly, so where there's more, some of it always shows. And there's a gap between buttons, so the gaze doesn't rest on two.
        const float k_RowHeight = 54f;
        const float k_TabHeight = 50f;
        const float k_RailWidth = 152f;
        const float k_RowsWidth = k_Width - 2f * k_Padding - k_RailWidth - k_Padding;
        const float k_TitleWidth = 148f;
        const float k_ValueWidth = 72f;
        const float k_SliderWidth = k_RowsWidth - k_TitleWidth - k_ValueWidth - 2f * k_RowButton - 4f * 8f;
        const string k_Prompt = "Look at a setting to see what it does";
        // Presses this soon after the menu appears are ignored, as in the app library: it opens where
        // the user is looking, under the pinch that opened it.
        const float k_PressGuardSeconds = 0.8f;
        const float k_ConfirmSeconds = 4f;

        [SerializeField] SettingsSummoner m_Settings;
        [SerializeField] AppLibrary m_Library;
        [Tooltip("The settings panel's Settings button, shown selected while the menu shows.")]
        [SerializeField] M3Button m_MenuButton;
        [Tooltip("The menu's surface, under the settings panel, shown and hidden.")]
        [SerializeField] RectTransform m_Root;

        class Row
        {
            public VisionSetting Setting;
            public TMP_Text Value;
            public M3Slider Slider;
            public M3Button Minus;
            public M3Button Plus;
            public M3Button Toggle;
        }

        readonly Dictionary<VisionPage, MenuScroll> m_Pages = new();
        readonly Dictionary<VisionPage, M3Button> m_Tabs = new();
        readonly List<Row> m_Rows = new();
        MenuScroll m_Rail;
        TMP_Text m_Hint;
        // Whether the hand and its pinches are seen, under the Controls settings.
        TMP_Text m_HandCheck;
        // How often each hand model finds the hand and how far behind it runs, under that.
        TMP_Text m_ModelCheck;
        // How AR is doing, and what has moved lately, under the Room settings.
        TMP_Text m_TrackingNow;
        TMP_Text m_TrackingLately;
        TMP_Text m_SavedRoom;
        float m_NextRoomCheck;
        const float k_RoomCheckSeconds = 0.5f;
        // What's connected and how to connect it, under the Controllers settings.
        TMP_Text m_PadTitle;
        TMP_Text m_PadText;
        M3Button m_PadSettings;
        const float k_PinchShownSeconds = 0.6f;
        M3Button m_ResetAll;
        VisionPage m_Page;
        bool m_Built;
        float m_ShownAt = float.NegativeInfinity;
        float m_ConfirmUntil = float.NegativeInfinity;

        // The menu appeared.
        public event Action Shown;

        public bool IsShown => m_Root != null && M3Fade.IsShown(m_Root.gameObject);

        void Awake()
        {
            VisionSettings.Changed += OnSettingChanged;
            if (m_Settings != null)
                m_Settings.OpenChanged += OnSettingsOpenChanged;
            if (m_Library != null)
                m_Library.Shown += OnLibraryShown;
        }

        void OnDestroy()
        {
            VisionSettings.Changed -= OnSettingChanged;
            if (m_Settings != null)
                m_Settings.OpenChanged -= OnSettingsOpenChanged;
            if (m_Library != null)
                m_Library.Shown -= OnLibraryShown;
        }

        void Update()
        {
            if (m_ConfirmUntil > 0f && Time.unscaledTime > m_ConfirmUntil)
                StopConfirming();
            if (m_PadTitle != null && m_PadTitle.isActiveAndEnabled)
                ShowControllers(Controllers.Pads);
            if (m_TrackingNow != null && m_TrackingNow.isActiveAndEnabled && Time.unscaledTime >= m_NextRoomCheck)
                ShowStability();
            if (m_HandCheck == null || !m_HandCheck.isActiveAndEnabled)
                return;
            var models = HandTracker.Summary.Length > 0 ? HandTracker.Summary : "Hold your hand up";
            if (m_ModelCheck.text != models)
                m_ModelCheck.text = models;
            var pinched = Time.unscaledTime - PinchRouter.LastPinch < k_PinchShownSeconds;
            var text = pinched ? "Pinch!" : PinchInput.HandSeen ? "Hand in view" : "No hand in view";
            if (m_HandCheck.text == text)
                return;
            m_HandCheck.text = text;
            m_HandCheck.color = pinched || PinchInput.HandSeen ? M3Theme.Primary : M3Theme.OnSurfaceVariant;
        }

        // The Settings button.
        public void Toggle() => Show(!IsShown);

        public void Show(bool show)
        {
            if (show)
            {
                Build();
                if (m_Library != null && m_Library.IsShown)
                    m_Library.Show(false);
                if (!IsShown)
                    m_ShownAt = Time.unscaledTime;
                ShowPage(m_Page);
            }
            StopConfirming();
            M3Fade.SetShown(m_Root.gameObject, show);
            if (m_MenuButton != null)
                m_MenuButton.Selected = show;
            if (show)
                Shown?.Invoke();
        }

        // Closed with the panel, so it opens next time as the panel alone.
        void OnSettingsOpenChanged(bool open)
        {
            if (!open && IsShown)
                Show(false);
        }

        void OnLibraryShown()
        {
            if (IsShown)
                Show(false);
        }

        void Build()
        {
            if (m_Built)
                return;
            m_Built = true;
            var pages = Enum.GetValues(typeof(VisionPage));
            var railHeight = pages.Length * k_TabHeight;
            m_Rail = MenuScroll.Add("Pages", m_Root, new Vector2(-k_Width / 2f + k_Padding + k_RailWidth / 2f, 0f), new Vector2(k_RailWidth, k_InnerHeight), railHeight);
            var index = 0;
            foreach (VisionPage page in pages)
            {
                var y = railHeight / 2f - k_TabHeight / 2f - index++ * k_TabHeight;
                m_Tabs[page] = M3.Button($"Page {page}", m_Rail.Content, VisionSettings.PageTitle(page), M3Button.Variant.Segment, new Vector2(0f, y),
                    () => Press(() => ShowPage(page)), VisionSettings.PageIcon(page), k_RailWidth / k_ButtonScale);
                Shrink(m_Tabs[page]);
            }

            const float resetWidth = 132f;
            const float gap = 8f;
            var footer = WorldUi.Bar("Footer", m_Root, k_FooterHeight, k_Width);
            var right = k_Width / 2f - k_Padding;
            m_ResetAll = M3.Button("Reset All", footer, "Reset all", M3Button.Variant.Tonal, new Vector2(right - resetWidth / 2f, 0f),
                () => Press(PressResetAll), null, resetWidth);
            M3.Button("Reset Page", footer, "Reset page", M3Button.Variant.Tonal, new Vector2(right - resetWidth * 1.5f - gap, 0f),
                () => Press(() => VisionSettings.ResetPage(m_Page)), null, resetWidth);
            var hintWidth = k_Width - 2f * k_Padding - 2f * (resetWidth + gap) - 8f;
            m_Hint = M3.Text("Hint", footer, k_Prompt, M3Theme.Type.BodyMedium,
                new Vector2(-k_Width / 2f + k_Padding + 8f + hintWidth / 2f, 0f), new Vector2(hintWidth, M3Theme.k_Target),
                M3Theme.OnSurfaceVariant, TextAlignmentOptions.Left);
        }

        public void ShowPage(VisionPage page)
        {
            m_Page = page;
            if (!m_Pages.ContainsKey(page))
                m_Pages[page] = BuildPage(page);
            foreach (var pair in m_Pages)
                pair.Value.gameObject.SetActive(pair.Key == page);
            foreach (var pair in m_Tabs)
                pair.Value.Selected = pair.Key == page;
            m_Rail.BringIntoView((RectTransform)m_Tabs[page].transform, atOnce: !IsShown);
            m_Hint.text = k_Prompt;
            // The lenses' defaults change with the viewer.
            foreach (var row in m_Rows)
                Refresh(row);
        }

        MenuScroll BuildPage(VisionPage page)
        {
            var settings = VisionSettings.OnPage(page);
            // With what's below the settings on some.
            var rows = page switch { VisionPage.Controls => settings.Count + 2, VisionPage.Room => settings.Count + 3, VisionPage.Controllers => k_MaxRows, _ => settings.Count };
            var size = new Vector2(k_RowsWidth, Mathf.Max(rows * k_RowHeight, k_InnerHeight));
            var scroll = MenuScroll.Add($"{page} Settings", m_Root, new Vector2(k_Width / 2f - k_Padding - k_RowsWidth / 2f, 0f), new Vector2(k_RowsWidth, k_InnerHeight), size.y);
            var group = scroll.Content;
            for (var i = 0; i < settings.Count; i++)
                m_Rows.Add(BuildRow(group, settings[i], size.y / 2f - k_RowHeight / 2f - i * k_RowHeight));
            if (page == VisionPage.Controls)
            {
                var y = size.y / 2f - k_RowHeight / 2f - settings.Count * k_RowHeight;
                m_HandCheck = BuildCheck(group, "Hand check", "No hand in view", y);
                m_ModelCheck = BuildCheck(group, "Hand models", "", y - k_RowHeight);
            }
            if (page == VisionPage.Room)
            {
                var y = size.y / 2f - k_RowHeight / 2f - settings.Count * k_RowHeight;
                m_TrackingNow = BuildCheck(group, "Now", "", y);
                m_TrackingLately = BuildCheck(group, "Last 5 minutes", "", y - k_RowHeight);
                m_SavedRoom = BuildCheck(group, "Saved room", "", y - 2f * k_RowHeight);
                ShowStability();
            }
            if (page == VisionPage.Controllers)
                BuildControllers(group, size.y / 2f - settings.Count * k_RowHeight, (k_MaxRows - settings.Count) * k_RowHeight);
            return scroll;
        }

        // A live row: for finding where to hold the hand and trying the sensitivity, or comparing the hand
        // models (HandTracker.Summary).
        static TMP_Text BuildCheck(RectTransform page, string title, string text, float y)
        {
            var x = -k_RowsWidth / 2f;
            M3.Text($"{title} Title", page, title, M3Theme.Type.LabelLarge, new Vector2(x + k_TitleWidth / 2f, y),
                new Vector2(k_TitleWidth, k_RowHeight), alignment: TextAlignmentOptions.Left);
            const float width = k_RowsWidth - k_TitleWidth - 8f;
            return M3.Text(title, page, text, M3Theme.Type.LabelLarge, new Vector2(x + k_TitleWidth + 8f + width / 2f, y),
                new Vector2(width, k_RowHeight), M3Theme.OnSurfaceVariant, TextAlignmentOptions.Left);
        }

        void ShowStability()
        {
            m_NextRoomCheck = Time.unscaledTime + k_RoomCheckSeconds;
            m_TrackingNow.text = Stability.Now;
            m_TrackingLately.text = Stability.Tracking;
            var core = CoreServices.Instance;
            m_SavedRoom.text = core != null && core.Room != null ? core.Room.Summary : "None";
        }

        void BuildControllers(RectTransform page, float top, float height)
        {
            const float titleHeight = 44f;
            const float buttonWidth = 200f;
            m_PadTitle = M3.Text("Controllers Title", page, "", M3Theme.Type.TitleLarge, new Vector2(0f, top - titleHeight / 2f),
                new Vector2(k_RowsWidth, titleHeight), alignment: TextAlignmentOptions.Left);
            var textHeight = height - titleHeight - k_RowHeight;
            m_PadText = M3.Text("Controllers Text", page, "", M3Theme.Type.BodyLarge, new Vector2(0f, top - titleHeight - textHeight / 2f),
                new Vector2(k_RowsWidth, textHeight), M3Theme.OnSurfaceVariant, TextAlignmentOptions.TopLeft);
            // As near as an app may go: iOS has no way straight to its Bluetooth page.
            m_PadSettings = M3.Button("iPhone Settings", page, "iPhone Settings", M3Button.Variant.Tonal,
                new Vector2(-k_RowsWidth / 2f + buttonWidth / 2f, top - height + k_RowHeight / 2f),
                () => Press(() => Application.OpenURL("app-settings:")), "smartphone", buttonWidth);
            Shrink(m_PadSettings);
            ShowControllers(Controllers.Pads);
        }

        // Which controllers are connected, their batteries and a live test of their buttons, or how to
        // connect one.
        public void ShowControllers(IReadOnlyList<Pad> pads)
        {
            var title = pads.Count switch { 0 => "No controller connected", 1 => "Controller connected", _ => $"{pads.Count} controllers connected" };
            string text;
            if (pads.Count == 0)
            {
                text = "1. Take the phone out and open Settings, then Bluetooth\n" +
                       "2. Hold the controller's small sync button until its lights run\n" +
                       "3. Tap its name under Other Devices, then come back here\n" +
                       "For a Joy-Con pair, do both. Needs iOS 16 or later";
            }
            else
            {
                var lines = new System.Text.StringBuilder();
                var pressed = "";
                for (var i = 0; i < pads.Count; i++)
                {
                    // Room for two; any more still work.
                    if (i < 2)
                        lines.Append(pads[i].Status).Append('\n');
                    if (pads[i].Pressed.Length > 0)
                        pressed += (pressed.Length > 0 ? ", " : "") + pads[i].Pressed;
                }
                lines.Append(pressed.Length > 0 ? $"<color=#{ColorUtility.ToHtmlStringRGB(M3Theme.Primary)}>Pressed: {pressed}</color>" : "Press any button to test it");
                lines.Append("\n\nThe arrows or stick move between buttons and A presses. Or look at one and press A. B goes back, + opens this panel, - recenters, Home opens your apps and pauses a game");
                text = lines.ToString();
            }
            if (m_PadTitle.text != title)
            {
                m_PadTitle.text = title;
                m_PadTitle.color = pads.Count > 0 ? M3Theme.Primary : M3Theme.OnSurface;
            }
            if (m_PadText.text != text)
                m_PadText.text = text;
            if (m_PadSettings.gameObject.activeSelf != (pads.Count == 0))
                m_PadSettings.gameObject.SetActive(pads.Count == 0);
        }

        // Title | minus, slider, plus | value; or the title and an on/off button.
        Row BuildRow(RectTransform page, VisionSetting setting, float y)
        {
            const float gap = 8f;
            // Clear, but it takes the gaze, so the hint shows anywhere along the row.
            var row = M3.Surface(setting.Title, page, new Vector2(0f, y), new Vector2(k_RowsWidth, k_RowHeight), Color.clear, 0f,
                raycastTarget: true).rectTransform;
            row.gameObject.AddComponent<AppTileGaze>().Initialize(m_Hint, setting.Hint, k_Prompt);
            var x = -k_RowsWidth / 2f;
            M3.Text("Title", row, setting.Title, M3Theme.Type.LabelLarge, new Vector2(x + k_TitleWidth / 2f, 0f),
                new Vector2(k_TitleWidth, k_RowHeight), alignment: TextAlignmentOptions.Left);
            x += k_TitleWidth + gap;
            var built = new Row { Setting = setting };
            if (setting.IsToggle)
            {
                const float width = 112f;
                built.Toggle = M3.Button("Switch", row, "On", M3Button.Variant.Tonal, new Vector2(x + width / 2f, 0f),
                    () => Press(() => setting.Value = setting.On ? 0f : 1f), null, width);
                Shrink(built.Toggle);
                return built;
            }
            built.Minus = M3.IconButton("Less", row, "remove", M3Button.Variant.Tonal, new Vector2(x + k_RowButton / 2f, 0f),
                () => Press(() => setting.Value = setting.Stepped(-1)));
            x += k_RowButton + gap;
            built.Slider = M3.Slider("Slider", row, new Vector2(x + k_SliderWidth / 2f, 0f), k_SliderWidth);
            built.Slider.Clicked += fraction => Press(() => setting.SetFraction(fraction));
            x += k_SliderWidth + gap;
            built.Plus = M3.IconButton("More", row, "add", M3Button.Variant.Tonal, new Vector2(x + k_RowButton / 2f, 0f),
                () => Press(() => setting.Value = setting.Stepped(1)));
            x += k_RowButton + gap;
            Shrink(built.Minus);
            Shrink(built.Plus);
            built.Value = M3.Text("Value", row, "", M3Theme.Type.LabelLarge, new Vector2(x + k_ValueWidth / 2f, 0f),
                new Vector2(k_ValueWidth, k_RowHeight), alignment: TextAlignmentOptions.Right);
            built.Value.textWrappingMode = TextWrappingModes.NoWrap;
            return built;
        }

        static void Shrink(M3Button button) => button.transform.localScale = Vector3.one * k_ButtonScale;

        static void Refresh(Row row)
        {
            var setting = row.Setting;
            if (row.Toggle != null)
            {
                row.Toggle.Text = setting.Text;
                row.Toggle.Selected = setting.On;
                return;
            }
            row.Value.text = setting.Text;
            row.Slider.Value = setting.Fraction;
            // A default can lie outside the range, where a step still brings it back in.
            row.Minus.Interactable = setting.Value > setting.Min + 1e-3f;
            row.Plus.Interactable = setting.Value < setting.Max - 1e-3f;
        }

        void OnSettingChanged(VisionSetting setting)
        {
            foreach (var row in m_Rows)
            {
                if (row.Setting == setting)
                    Refresh(row);
            }
        }

        void Press(Action action)
        {
            if (Time.unscaledTime - m_ShownAt >= k_PressGuardSeconds)
                action();
        }

        void PressResetAll()
        {
            if (Time.unscaledTime > m_ConfirmUntil)
            {
                m_ConfirmUntil = Time.unscaledTime + k_ConfirmSeconds;
                m_ResetAll.Text = "Press again";
                m_ResetAll.Selected = true;
                return;
            }
            StopConfirming();
            VisionSettings.ResetAll();
        }

        void StopConfirming()
        {
            m_ConfirmUntil = float.NegativeInfinity;
            if (m_ResetAll == null)
                return;
            m_ResetAll.Text = "Reset all";
            m_ResetAll.Selected = false;
        }
    }
}
