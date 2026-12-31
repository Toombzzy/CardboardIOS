using CardboardXR.Demos;
using CardboardXR.Demos.MyRoom;
using UnityEngine;

namespace ProjectBootstrap
{
    // My Room: only the demo, which makes everything else itself.
    class MyRoomSetup : DemoSetup
    {
        public override string Name => "MyRoom";
        public override int Order => 22;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "my-room",
            Title = "My Room",
            Description = "Scan your room by looking and walking around it, then walk around in it in VR, at its real size.",
            Tagline = "Scan your room, and walk around in it",
            Icon = "home",
            Tint = new Color(0.2f, 0.5f, 0.38f),
            Original = true,
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder) => new GameObject("My Room Demo").AddComponent<MyRoomDemo>();
    }
}
