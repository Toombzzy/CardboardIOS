using System.Collections.Generic;
using System.Text;
using TMPro;

namespace CardboardXR.UI
{
    // Leaves out of a text what its font has no sign for, such as the emoji in a video's title. TextMesh Pro would look for each in every other font it has, and draw a box: a pair of scissors
    // in a title once stopped the picture for half a second, just as the menu opened (2026-12-31). M3.Text gives every text one of these.
    public sealed class M3Readable : ITextPreprocessor
    {
        static readonly Dictionary<TMP_FontAsset, M3Readable> s_All = new();

        readonly TMP_FontAsset m_Font;
        // What has been asked of the font before.
        readonly Dictionary<char, bool> m_Known = new();
        readonly StringBuilder m_Text = new();

        M3Readable(TMP_FontAsset font) => m_Font = font;

        public static M3Readable For(TMP_FontAsset font)
        {
            if (font == null)
                return null;
            if (!s_All.TryGetValue(font, out var readable))
                s_All[font] = readable = new M3Readable(font);
            return readable;
        }

        public string PreprocessText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            // Nearly always all of it can be shown, and it's given back as it is.
            var i = 0;
            while (i < text.Length && Shows(text[i]))
                i++;
            if (i == text.Length)
                return text;
            m_Text.Clear();
            m_Text.Append(text, 0, i);
            for (; i < text.Length; i++)
            {
                if (!Shows(text[i]))
                    continue;
                // No gap where something was left out.
                if (text[i] == ' ' && (m_Text.Length == 0 || m_Text[^1] == ' '))
                    continue;
                m_Text.Append(text[i]);
            }
            return m_Text.ToString().TrimEnd(' ');
        }

        bool Shows(char sign)
        {
            // Plain letters, and a space that doesn't break.
            if (sign < 127 || sign == '\u00A0')
                return true;
            // Halves of what's beyond the font anyway, and what only joins or changes other signs.
            if (char.IsSurrogate(sign) || sign is >= '\u200B' and <= '\u200F' or '\u2060' or >= '\uFE00' and <= '\uFE0F' or '\uFEFF')
                return false;
            if (!m_Known.TryGetValue(sign, out var shows))
                m_Known[sign] = shows = m_Font != null && m_Font.HasCharacter(sign, searchFallbacks: false, tryAddCharacter: true);
            return shows;
        }
    }
}
