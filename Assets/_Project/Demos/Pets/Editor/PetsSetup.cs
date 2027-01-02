using CardboardXR.Demos;
using CardboardXR.Demos.Pets;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Pets: the demo, with the shaders it draws the animals with. The animals themselves are made from numbers when one is first brought in.
    class PetsSetup : DemoSetup
    {
        public override string Name => "Pets";
        // After 3Dpencil.
        public override int Order => 26;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "pets",
            Title = "Pets",
            Description = "Animals that live in your room: Bramble, a gray and white cat, and Thistle, an African grey parrot. They get around on your furniture, nap, and come to see you.",
            Tagline = "A cat and a parrot that live in your room",
            Icon = "pets",
            Tint = new Color(0.36f, 0.44f, 0.56f),
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On, ScanSurfaces = true },
        };

        public override void BuildScene(string folder)
        {
            var demo = new SerializedObject(new GameObject("Pets Demo").AddComponent<PetsDemo>());
            foreach (var (field, shader) in new[] { ("m_Fur", "Fur"), ("m_Feather", "Feather"), ("m_Solid", "RoomObject"), ("m_Catcher", "ShadowCatcher") })
                demo.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>($"Assets/_Project/Shaders/{shader}.shader");
            demo.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
