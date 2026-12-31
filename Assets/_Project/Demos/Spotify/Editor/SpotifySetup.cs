using CardboardXR.Demos;
using CardboardXR.Demos.Spotify;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Spotify: the demo itself, the script it shares with Crunchyroll, and its own for the music.
    class SpotifySetup : DemoSetup
    {
        // What presses and scrolls on any of these sites.
        const string k_Script = "Assets/_Project/Demos/Crunchyroll/page.txt";

        public override string Name => "Spotify";
        public override int Order => 17;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "spotify",
            Title = "Spotify",
            Description = "Your own Spotify, in a small player. While a song plays, its controls are also under the menu you open with your palm.",
            Tagline = "Music while you do other things",
            Icon = "music_note",
            Tint = new Color(0.1f, 0.62f, 0.3f),
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            var serialized = new SerializedObject(new GameObject("Spotify Demo").AddComponent<SpotifyDemo>());
            var script = AssetDatabase.LoadAssetAtPath<TextAsset>(k_Script);
            if (script == null)
                Debug.LogError($"[Spotify] Missing {k_Script}");
            serialized.FindProperty("m_PageScript").objectReferenceValue = script;
            var music = AssetDatabase.LoadAssetAtPath<TextAsset>($"{folder}/music.txt");
            if (music == null)
                Debug.LogError($"[Spotify] Missing {folder}/music.txt");
            serialized.FindProperty("m_MusicScript").objectReferenceValue = music;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
