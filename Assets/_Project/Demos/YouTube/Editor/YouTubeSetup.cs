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
    // YouTube: only the demo itself, with the page it shows. Its panel is made as it runs, and the rest is in web views.
    class YouTubeSetup : DemoSetup
    {
        public override string Name => "YouTube";
        // After Cube Sandbox (10), on the app library's first page.
        public override int Order => 15;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "youtube",
            Title = "YouTube",
            Description = "Watch YouTube on a big screen. Pick a recent video by looking and pinching, or take the phone out to find a new one.",
            Tagline = "YouTube on a big screen in front of you",
            Icon = "play_arrow",
            Tint = new Color(0.72f, 0.16f, 0.16f),
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var page = AssetDatabase.LoadAssetAtPath<TextAsset>($"{folder}/player.html");
            if (page == null)
                Debug.LogError($"[YouTube] Missing {folder}/player.html");
            var demo = new GameObject("YouTube Demo").AddComponent<YouTubeDemo>();
            var serialized = new SerializedObject(demo);
            serialized.FindProperty("m_Page").objectReferenceValue = page;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // Links WebKit, which CardboardXRYouTube.mm uses and Unity doesn't.
    class YouTubeLinkWebKit : IPostprocessBuildWithReport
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
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "WebKit.framework", false);
            project.WriteToFile(path);
            Debug.Log("[YouTube] WebKit linked");
        }
    }
}
