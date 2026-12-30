using CardboardXR.Demos;
using CardboardXR.Demos.Maps;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Maps: only the demo itself and its page. WebKit is linked for YouTube already.
    class MapsSetup : DemoSetup
    {
        public override string Name => "Maps";
        // Right after Crunchyroll, on the app library's first page.
        public override int Order => 17;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "maps",
            Title = "Maps",
            Description = "Google Maps in a window. Pinch twice on a place to stand there in Street View and look around.",
            Tagline = "Pinch twice on a place to stand there",
            Icon = "map",
            Tint = new Color(0.16f, 0.55f, 0.33f),
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            var serialized = new SerializedObject(new GameObject("Maps Demo").AddComponent<MapsDemo>());
            var page = AssetDatabase.LoadAssetAtPath<TextAsset>($"{folder}/page.html");
            if (page == null)
                Debug.LogError($"[Maps] Missing {folder}/page.html");
            serialized.FindProperty("m_PageText").objectReferenceValue = page;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
