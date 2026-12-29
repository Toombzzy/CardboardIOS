using System.IO;
using CardboardXR.Demos;
using CardboardXR.Demos.YouTube;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace ProjectBootstrap
{
    // YouTube: only the demo itself, with the page it shows and the scripts for its web views. Its panel is made as it runs.
    class YouTubeSetup : DemoSetup
    {
        public override string Name => "YouTube";
        // After Cube Sandbox (10), on the app library's first page.
        public override int Order => 15;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "youtube",
            Title = "YouTube",
            Description = "Watch YouTube in a window or on a big screen. Search by typing or speaking, or browse the site, all by looking and pinching.",
            Tagline = "YouTube in a window in your room",
            Icon = "play_arrow",
            Tint = new Color(0.72f, 0.16f, 0.16f),
            // Whatever is on already: starting the camera's tracking for it was most of the wait.
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            var demo = new GameObject("YouTube Demo").AddComponent<YouTubeDemo>();
            var serialized = new SerializedObject(demo);
            foreach (var (field, file) in new[] { ("m_Page", "player.html"), ("m_Eyes", "eyes.txt"), ("m_Site", "site.txt") })
            {
                var text = AssetDatabase.LoadAssetAtPath<TextAsset>($"{folder}/{file}");
                if (text == null)
                    Debug.LogError($"[YouTube] Missing {folder}/{file}");
                serialized.FindProperty(field).objectReferenceValue = text;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // Links what CardboardXRYouTube.mm uses and Unity doesn't, and says why the app wants the microphone:
    // iOS closes an app that asks without saying.
    class YouTubeIosBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 1;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;
            var path = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            if (!File.Exists(path))
                return;
            var project = new PBXProject();
            project.ReadFromFile(path);
            foreach (var framework in new[] { "WebKit", "Speech", "AVFoundation", "CoreMotion", "ImageIO" })
                project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), framework + ".framework", false);
            project.WriteToFile(path);

            var plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSMicrophoneUsageDescription", "The microphone hears what you say when you search YouTube by voice.");
            plist.root.SetString("NSSpeechRecognitionUsageDescription", "Speech recognition turns what you say into a YouTube search.");
            plist.WriteToFile(plistPath);
            Debug.Log("[YouTube] WebKit, Speech and AVFoundation linked; microphone and speech recognition explained");
        }
    }
}
