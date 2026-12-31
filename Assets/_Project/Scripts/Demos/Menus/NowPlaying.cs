using System;
using System.Collections.Generic;

namespace CardboardXR.Demos
{
    // What the apps play, music or videos, for the menu's line (MusicLine). Each app says what it has on; the line shows the one that plays, or else the one
    // it showed last, or else one whose window has been put away (DemoManager.Minimise).
    public static class NowPlaying
    {
        public sealed class Player
        {
            public object Owner;
            // Its app's, in the catalog.
            public string App = "";
            public string Title = "";
            public string Artist = "";
            public bool IsPlaying;
            // For a video, next and previous go on and back a little instead.
            public bool IsVideo;
            public Action Toggle;
            public Action Next;
            public Action Previous;
            // The last one to start is what the user wants.
            internal int Started;
        }

        static readonly List<Player> s_Players = new();
        static Player s_Shown;
        static int s_Starts;

        // Whether an app's window has been put away. Set by DemoManager.
        public static Func<object, bool> IsAside { get; set; }

        public static Player Current
        {
            get
            {
                Player best = null;
                foreach (var player in s_Players)
                {
                    if (player.IsPlaying && (best == null || player.Started > best.Started))
                        best = player;
                }
                if (best != null)
                    return s_Shown = best;
                if (s_Shown != null && s_Players.Contains(s_Shown))
                    return s_Shown;
                foreach (var player in s_Players)
                {
                    if (best == null || Aside(player) && !Aside(best))
                        best = player;
                }
                return best;
            }
        }

        static bool Aside(Player player) => player != null && IsAside != null && IsAside(player.Owner);

        public static string App => Current?.App ?? "";
        public static string Title => Current?.Title ?? "";
        public static string Artist => Current?.Artist ?? "";
        public static bool IsPlaying => Current?.IsPlaying ?? false;
        public static bool IsVideo => Current?.IsVideo ?? false;
        // Whether there's something, playing or not.
        public static bool IsThere => s_Players.Count > 0;
        // Whether what's shown has no window now, so this is the only way back to it.
        public static bool IsPutAway => Aside(Current);

        public static void Set(object owner, string title, string artist, bool isPlaying, Action toggle, Action next, Action previous, string app = "", bool isVideo = false)
        {
            var at = IndexOf(owner);
            var player = at < 0 ? null : s_Players[at];
            if (player == null)
                s_Players.Add(player = new Player { Owner = owner });
            if (isPlaying && !player.IsPlaying)
                player.Started = ++s_Starts;
            player.App = app;
            player.Title = title;
            player.Artist = artist;
            player.IsPlaying = isPlaying;
            player.IsVideo = isVideo;
            player.Toggle = toggle;
            player.Next = next;
            player.Previous = previous;
        }

        // Asked every frame, so without the garbage List.Find would leave.
        static int IndexOf(object owner)
        {
            for (var i = 0; i < s_Players.Count; i++)
            {
                if (s_Players[i].Owner == owner)
                    return i;
            }
            return -1;
        }

        public static void Clear(object owner)
        {
            if (IndexOf(owner) is var at and >= 0)
                s_Players.RemoveAt(at);
            if (s_Shown != null && s_Shown.Owner == owner)
                s_Shown = null;
        }

        public static void Toggle() => Current?.Toggle?.Invoke();
        public static void Next() => Current?.Next?.Invoke();
        public static void Previous() => Current?.Previous?.Invoke();
    }
}
