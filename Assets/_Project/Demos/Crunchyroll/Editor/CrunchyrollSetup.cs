using CardboardXR.Demos;
using CardboardXR.Demos.Crunchyroll;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Crunchyroll: only the demo itself and its script for the site. WebKit is linked for YouTube already.
    class CrunchyrollSetup : DemoSetup
    {
        public override string Name => "Crunchyroll";
        // Right after YouTube, on the app library's first page.
        public override int Order => 16;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "crunchyroll",
            Title = "Crunchyroll",
            Description = "Watch Crunchyroll in a window in your room, with your own account. Sign in once by touch, then look and pinch.",
            Tagline = "Anime in a window in your room",
            Icon = "movie",
            Tint = new Color(0.86f, 0.4f, 0.1f),
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            var serialized = new SerializedObject(new GameObject("Crunchyroll Demo").AddComponent<CrunchyrollDemo>());
            var script = AssetDatabase.LoadAssetAtPath<TextAsset>($"{folder}/page.txt");
            if (script == null)
                Debug.LogError($"[Crunchyroll] Missing {folder}/page.txt");
            serialized.FindProperty("m_PageScript").objectReferenceValue = script;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
