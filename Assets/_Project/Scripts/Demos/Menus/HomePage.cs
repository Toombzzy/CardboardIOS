using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos
{
    // An app's own page in the app library, as Steam has for the gaming PC: a round button with the app's logo, beside the games' one, shows it. On it are games to pick, as tiles like the
    // player's own, or something of the app's own, such as how to connect, while there are none or when it's asked for. The app adds its page as the app starts, so the library needn't
    // know about any of them.
    public abstract class HomePage
    {
        static readonly Dictionary<string, Func<HomePage>> s_Makers = new();

        public static void Add(string app, Func<HomePage> make) => s_Makers[app] = make;
        public static void Remove(string app) => s_Makers.Remove(app);
        // The page of this app, by its ID in the catalog, or null.
        public static HomePage Make(string app) => app != null && s_Makers.TryGetValue(app, out var make) ? make() : null;

        // How wide and tall what's its own may be, in dp: as much as a page of tiles.
        public static readonly Vector2 Size = new(680f, AppLibrary.k_CellHeight);

        // What can be picked, or nothing.
        public abstract IReadOnlyList<InstalledGame> Games { get; }
        // At the bottom while nothing is looked at.
        public abstract string Prompt { get; }
        // Under the button that shows what's its own instead of the games, and the button's icon.
        public abstract string OwnName { get; }
        public abstract string OwnIcon { get; }
        // It's been asked for.
        public bool WantsOwn { get; set; }
        public bool ShowsOwn => WantsOwn || Games.Count == 0;
        // It needs all of the library for itself, to type something.
        public virtual bool IsWhole => false;

        // own: an area of Size for what's its own. whole: all of the library, which only shows while IsWhole.
        public abstract void Build(RectTransform own, RectTransform whole);
        // The library shows it, or no longer.
        public abstract void OnShown(bool shown);
        // Every frame while it shows.
        public abstract void Update();
    }
}
