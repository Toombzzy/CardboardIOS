using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace ProjectBootstrap
{
    // Links what CardboardXRVolume.mm uses.
    class IosVolume : IPostprocessBuildWithReport
    {
        public int callbackOrder => 4;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;
            var path = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            if (!File.Exists(path))
                return;
            var project = new PBXProject();
            project.ReadFromFile(path);
            foreach (var framework in new[] { "AVFoundation", "CoreMedia", "MediaPlayer" })
                project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), framework + ".framework", false);
            project.WriteToFile(path);
        }
    }
}
