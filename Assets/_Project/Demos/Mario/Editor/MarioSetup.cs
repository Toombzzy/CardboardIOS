using CardboardXR.Demos;
using CardboardXR.Demos.Mario;
using UnityEngine;

namespace ProjectBootstrap
{
    // Mario 64: only the demo itself. The game goes into the app after Unity's part of the build (Native/Mario64/build.py).
    class MarioSetup : DemoSetup
    {
        public override string Name => "Mario";
        // After YouTube (15), on the app library's first page.
        public override int Order => 16;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "mario",
            Title = "Mario 64",
            Description = "Play Super Mario 64 in a window or filling your view, with a Bluetooth controller. Needs your own copy of the game, a .z64 file.",
            Tagline = "The whole game, in your room",
            Icon = "sports_esports",
            Tint = new Color(0.78f, 0.12f, 0.12f),
            Requirements = new DemoRequirements(),
            PlaysGames = true,
        };

        public override void BuildScene(string folder) => new GameObject("Mario Demo").AddComponent<MarioDemo>();
    }
}
