using CardboardXR.Demos;
using CardboardXR.Demos.MyRoom;
using UnityEngine;

namespace ProjectBootstrap
{
    // Scan My Room: only the demo, which makes everything else itself.
    class ScanRoomSetup : DemoSetup
    {
        public override string Name => "ScanRoom";
        public override int Order => 21;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "scan-room",
            Title = "Scan My Room",
            Description = "Look and walk around your room, in the viewer or with the phone in your hand, to save it on this phone.",
            Tagline = "Save your room on this phone",
            Icon = "radar",
            Tint = new Color(0.3f, 0.42f, 0.62f),
            Original = true,
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On },
        };

        public override void BuildScene(string folder) => new GameObject("Scan Room Demo").AddComponent<ScanRoomDemo>();
    }
}
