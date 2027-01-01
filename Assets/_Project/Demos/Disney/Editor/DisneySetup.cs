using CardboardXR.Demos;
using CardboardXR.Demos.Disney;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Disney+: only the demo itself and the script it shares with Crunchyroll.
    class DisneySetup : DemoSetup
    {
        // What presses and scrolls on any of these sites.
        const string k_Script = "Assets/_Project/Demos/Crunchyroll/page.txt";

        public override string Name => "Disney";
        public override int Order => 18;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "disney",
            Title = "Disney+",
            Description = "Watch Disney+ in a window in your room, with your own account. Sign in once by touch, then look and pinch.",
            Tagline = "Films and series in a window",
            Icon = "movie",
            Tint = new Color(0.07f, 0.2f, 0.55f),
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            var serialized = new SerializedObject(new GameObject("Disney Demo").AddComponent<DisneyDemo>());
            var script = AssetDatabase.LoadAssetAtPath<TextAsset>(k_Script);
            if (script == null)
                Debug.LogError($"[Disney] Missing {k_Script}");
            serialized.FindProperty("m_PageScript").objectReferenceValue = script;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
