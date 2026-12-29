using CardboardXR.Demos;
using CardboardXR.Demos.Games;
using UnityEngine;

namespace ProjectBootstrap
{
    // Console games: only the demo itself. The emulators go into the app after Unity's part of the build
    // (Native/Consoles/build.py).
    class GamesSetup : DemoSetup
    {
        public override string Name => "Games";
        // After YouTube, on the app library's first page.
        public override int Order => 12;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "games",
            Title = "Games",
            Description = "Play your own console games in a window or all around you, with a Bluetooth controller: Nintendo DS, Game Boy, NES, Super Nintendo, PlayStation and more.",
            Tagline = "Your own console games, from Nintendo DS to PlayStation",
            Icon = "apps",
            Tint = new Color(0.45f, 0.3f, 0.75f),
            Requirements = new DemoRequirements(),
            PlaysGames = true,
        };

        public override void BuildScene(string folder) => new GameObject("Games Demo").AddComponent<GamesDemo>();
    }
}
