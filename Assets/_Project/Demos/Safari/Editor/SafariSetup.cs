using CardboardXR.Demos;
using CardboardXR.Demos.Safari;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Safari: only the demo itself and the script it shares with Crunchyroll.
    class SafariSetup : DemoSetup
    {
        // What presses and scrolls on any of these sites.
        const string k_Script = "Assets/_Project/Demos/Crunchyroll/page.txt";

        public override string Name => "Safari";
        public override int Order => 18;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "safari",
            Title = "Safari",
            Description = "Any website in a window in your room. Search by typing or speaking, or type an address.",
            Tagline = "Any website, in your room",
            Icon = "public",
            Tint = new Color(0.1f, 0.45f, 0.85f),
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            var serialized = new SerializedObject(new GameObject("Safari Demo").AddComponent<SafariDemo>());
            var script = AssetDatabase.LoadAssetAtPath<TextAsset>(k_Script);
            if (script == null)
                Debug.LogError($"[Safari] Missing {k_Script}");
            serialized.FindProperty("m_PageScript").objectReferenceValue = script;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
