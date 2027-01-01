using CardboardXR.Demos;
using CardboardXR.Demos.Bramble;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Bramble: the demo, with the shaders it draws the animal with. The animal itself is made from numbers when the app opens.
    class BrambleSetup : DemoSetup
    {
        public override string Name => "Bramble";
        // After 3Dpencil.
        public override int Order => 26;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "bramble",
            Title = "Bramble",
            Description = "A pink creature that lives in your room like a cat: it walks around, jumps on the furniture, naps, and comes to sit with you.",
            Tagline = "A creature that lives in your room",
            Icon = "pets",
            Tint = new Color(0.85f, 0.12f, 0.45f),
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On, ScanSurfaces = true },
        };

        public override void BuildScene(string folder)
        {
            var demo = new SerializedObject(new GameObject("Bramble Demo").AddComponent<BrambleDemo>());
            foreach (var (field, shader) in new[] { ("m_Fur", "Fur"), ("m_Solid", "RoomObject"), ("m_Catcher", "ShadowCatcher") })
                demo.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>($"Assets/_Project/Shaders/{shader}.shader");
            demo.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
