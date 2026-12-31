using CardboardXR.Demos;
using CardboardXR.Demos.Netflix;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Netflix: only the demo itself and the script it shares with Crunchyroll.
    class NetflixSetup : DemoSetup
    {
        // What presses and scrolls on any of these sites.
        const string k_Script = "Assets/_Project/Demos/Crunchyroll/page.txt";

        public override string Name => "Netflix";
        public override int Order => 16;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "netflix",
            Title = "Netflix",
            Description = "Watch Netflix in a window in your room, with your own account. Sign in once by touch, then look and pinch.",
            Tagline = "Films and series in a window",
            Icon = "movie",
            Tint = new Color(0.76f, 0.08f, 0.12f),
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            var serialized = new SerializedObject(new GameObject("Netflix Demo").AddComponent<NetflixDemo>());
            var script = AssetDatabase.LoadAssetAtPath<TextAsset>(k_Script);
            if (script == null)
                Debug.LogError($"[Netflix] Missing {k_Script}");
            serialized.FindProperty("m_PageScript").objectReferenceValue = script;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
