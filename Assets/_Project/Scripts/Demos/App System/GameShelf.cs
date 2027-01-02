using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CardboardXR.Demos
{
    // One of the player's games, as the app library shows it.
    public class InstalledGame
    {
        // The app that plays it, by its ID in the catalog.
        public string App;
        // What that app is told to play (Demo.OnGame), or null if it only has the one.
        public string File;
        public string Title;
        // The console it's for.
        public string Console;
        public Color Tint;
        public string Icon = "sports_esports";
        // A logo to fill its tile with (AppLogo), or null for the icon and the console.
        public string Logo;

        public bool IsSame(InstalledGame other) => other != null && App == other.App && File == other.File && Title == other.Title;
    }

    // All the games the player has put on the phone, whichever app plays them. Each of those apps adds its own way of finding
    // them as the app starts, so the library needn't know about any of them.
    public static class GameShelf
    {
        static readonly Dictionary<string, Func<IEnumerable<InstalledGame>>> s_Finders = new();

        public static void Add(string app, Func<IEnumerable<InstalledGame>> find) => s_Finders[app] = find;

        public static void Remove(string app) => s_Finders.Remove(app);

        // By name. A folder that can't be read just now has none.
        public static List<InstalledGame> Find()
        {
            var games = new List<InstalledGame>();
            foreach (var find in s_Finders.Values)
            {
                try
                {
                    games.AddRange(find());
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Debug.LogWarning($"[Demos] {e.Message}");
                }
            }
            games.Sort((a, b) =>
            {
                var byTitle = string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
                return byTitle != 0 ? byTitle : string.CompareOrdinal(a.File, b.File);
            });
            return games;
        }
    }
}
