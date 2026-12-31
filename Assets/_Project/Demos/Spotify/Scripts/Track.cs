using System.Globalization;

namespace CardboardXR.Demos.Spotify
{
    // What Spotify plays, as its page says it (music.txt): six lines.
    public readonly struct Track
    {
        public readonly string Title;
        public readonly string Artist;
        // The address of its cover, or empty.
        public readonly string Cover;
        public readonly bool IsPlaying;
        // In seconds.
        public readonly int At;
        public readonly int Length;

        Track(string title, string artist, string cover, bool isPlaying, int at, int length)
        {
            Title = title;
            Artist = artist;
            Cover = cover;
            IsPlaying = isPlaying;
            At = at;
            Length = length;
        }

        public static bool TryRead(string text, out Track track)
        {
            track = default;
            var lines = text.Split('\n');
            if (lines.Length != 6)
                return false;
            int.TryParse(lines[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var at);
            int.TryParse(lines[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var length);
            track = new Track(lines[0], lines[1], lines[2], lines[3] == "1", at, length);
            return true;
        }
    }
}
