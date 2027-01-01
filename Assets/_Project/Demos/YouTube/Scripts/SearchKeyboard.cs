using System;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.YouTube
{
    // A keyboard in the room, for searching: look at a key and pinch. The line above it shows what's
    // typed, or heard while the microphone is on. Fills an area of 704 by 380 dp.
    public class SearchKeyboard
    {
        public const int k_MaxLength = 80;
        const float k_Width = 704f;
        const float k_Height = 5f * k_RowPitch + k_KeyHeight + 12f - M3Theme.k_TargetGap;
        const float k_KeyHeight = M3Theme.k_Target;
        const float k_Pitch = k_Width / 10f;
        const float k_Gap = 6f;
        const float k_RowPitch = k_KeyHeight + M3Theme.k_TargetGap;
        const float k_InWindow = 0.88f;
        static readonly string[] k_Rows = { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm-" };

        readonly TMP_Text m_Line;
        readonly M3Button m_Speak;
        // What the line says while nothing is typed.
        readonly string m_Prompt;
        string m_Text = "";

        // Search was pressed, with something to search for.
        public event Action<string> Submitted;

        public string Text
        {
            get => m_Text;
            set
            {
                m_Text = value.Length > k_MaxLength ? value[..k_MaxLength] : value;
                ShowText();
            }
        }

        // Fits it in a window. The page is for it alone.
        public static SearchKeyboard InWindow(RectTransform page, Action onSpeak, string place = "YouTube")
        {
            page.localScale = Vector3.one * k_InWindow;
            return new SearchKeyboard(page, k_Height / 2f, onSpeak, place);
        }

        // The same for typing something else than a search, without a microphone. enter: what the button that's done says.
        public static SearchKeyboard ForEntry(RectTransform page, string prompt, string enter)
        {
            page.localScale = Vector3.one * k_InWindow;
            return new SearchKeyboard(page, k_Height / 2f, null, prompt, enter, "check");
        }

        // onSpeak: the microphone was pressed; null for a keyboard without one. place: where it searches.
        public SearchKeyboard(RectTransform parent, float top, Action onSpeak, string place = "YouTube") : this(parent, top, onSpeak, $"Search {place}", "Search", "search") { }

        SearchKeyboard(RectTransform parent, float top, Action onSpeak, string prompt, string enter, string enterIcon)
        {
            m_Prompt = prompt;
            var field = M3.Surface("Field", parent, new Vector2(0f, top - k_KeyHeight / 2f), new Vector2(k_Width, k_KeyHeight),
                M3Theme.SurfaceContainerHighest, M3Theme.k_ShapeFull);
            m_Line = M3.Text("Line", field.rectTransform, "", M3Theme.Type.TitleLarge, Vector2.zero, new Vector2(k_Width - 48f, k_KeyHeight),
                alignment: TextAlignmentOptions.Left);
            m_Line.textWrappingMode = TextWrappingModes.NoWrap;

            var y = top - k_KeyHeight - 12f - k_KeyHeight / 2f;
            for (var row = 0; row < k_Rows.Length; row++)
            {
                for (var i = 0; i < k_Rows[row].Length; i++)
                {
                    var key = k_Rows[row][i].ToString();
                    Place(M3.Button($"Key {key}", parent, key.ToUpperInvariant(), M3Button.Variant.Tonal, At(i, 1), () => Type(key), width: k_Pitch - k_Gap));
                }
                if (row == k_Rows.Length - 1)
                    Place(M3.IconButton("Backspace", parent, "backspace", M3Button.Variant.Tonal, At(8, 2), Backspace));
                y -= k_RowPitch;
            }
            M3.Button("Clear", parent, "Clear", M3Button.Variant.Tonal, At(0, 2), () => Text = "", width: 2 * k_Pitch - k_Gap);
            M3.Button("Space", parent, "Space", M3Button.Variant.Tonal, At(2, 3), () => Type(" "), width: 3 * k_Pitch - k_Gap);
            Place(M3.Button("Key .", parent, ".", M3Button.Variant.Tonal, At(5, 1), () => Type("."), width: k_Pitch - k_Gap));
            m_Speak = M3.Button("Speak", parent, "Speak", M3Button.Variant.Tonal, At(6, 2), () => onSpeak?.Invoke(), "mic", 2 * k_Pitch - k_Gap);
            m_Speak.gameObject.SetActive(onSpeak != null);
            M3.Button("Search", parent, enter, M3Button.Variant.Filled, At(8, 2), Submit, enterIcon, 2 * k_Pitch - k_Gap);
            ShowText();

            // The middle of a key covering columns from one on, in this row.
            Vector2 At(int column, int columns) => new(-k_Width / 2f + (column + columns / 2f) * k_Pitch, y);
            static void Place(M3Button key)
            {
                if (key.Label != null)
                    key.Label.overflowMode = TextOverflowModes.Overflow;
            }
        }

        public void Type(string key) => Text = m_Text + key;

        public void Backspace()
        {
            if (m_Text.Length > 0)
                Text = m_Text[..^1];
        }

        public void Submit()
        {
            var wanted = m_Text.Trim();
            if (wanted.Length > 0)
                Submitted?.Invoke(wanted);
        }

        // What's been heard so far, or null once the microphone is off.
        public void ShowListening(string heard)
        {
            m_Speak.Selected = heard != null;
            m_Speak.Text = heard != null ? "Stop" : "Speak";
            if (heard == null)
                ShowText();
            else
                Show(heard.Length > 0 ? heard : "Listening. Say what to search for", heard.Length > 0);
        }

        // Something to tell the user, until they next type.
        public void ShowMessage(string message) => Show(message, false);

        void ShowText() => Show(m_Text.Length > 0 ? m_Text + "|" : m_Prompt, m_Text.Length > 0);

        void Show(string line, bool typed)
        {
            m_Line.text = line;
            m_Line.color = typed ? M3Theme.OnSurface : M3Theme.OnSurfaceVariant;
        }
    }
}
