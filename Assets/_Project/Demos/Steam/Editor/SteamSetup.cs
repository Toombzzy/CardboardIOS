using CardboardXR.Demos;
using CardboardXR.Demos.Steam;
using UnityEngine;

namespace ProjectBootstrap
{
    // Steam: only the demo itself, which makes its window. What it opens is picked on its page in the app library (SteamHome).
    class SteamSetup : DemoSetup
    {
        public override string Name => "Steam";
        public override int Order => 27;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "steam",
            Title = "Steam",
            Description = "Your own gaming PC in a window in your room, over Tailscale. It needs Sunshine on the PC.",
            Tagline = "Play from your gaming PC",
            Icon = "sports_esports",
            Tint = new Color(0.1f, 0.3f, 0.42f),
            PlaysGames = true,
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder) => new GameObject("Steam Demo").AddComponent<SteamDemo>();
    }
}
