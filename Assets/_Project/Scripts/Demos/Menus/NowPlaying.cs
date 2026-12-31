using System;

namespace CardboardXR.Demos
{
    // The music an app plays behind the others, for the menu's line (MusicLine).
    public static class NowPlaying
    {
        static object s_Owner;
        static Action s_Toggle;
        static Action s_Next;
        static Action s_Previous;

        public static string Title { get; private set; } = "";
        public static string Artist { get; private set; } = "";
        public static bool IsPlaying { get; private set; }
        // Whether there's a song, playing or not.
        public static bool IsThere => s_Owner != null;

        public static void Set(object owner, string title, string artist, bool isPlaying, Action toggle, Action next, Action previous)
        {
            s_Owner = owner;
            Title = title;
            Artist = artist;
            IsPlaying = isPlaying;
            s_Toggle = toggle;
            s_Next = next;
            s_Previous = previous;
        }

        public static void Clear(object owner)
        {
            if (s_Owner != owner)
                return;
            s_Owner = null;
            s_Toggle = s_Next = s_Previous = null;
            Title = Artist = "";
            IsPlaying = false;
        }

        public static void Toggle() => s_Toggle?.Invoke();
        public static void Next() => s_Next?.Invoke();
        public static void Previous() => s_Previous?.Invoke();
    }
}
