using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace ProjectBootstrap
{
    // Links what CardboardXRHandVision.mm uses.
    class IosHandVision : IPostprocessBuildWithReport
    {
        public int callbackOrder => 3;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;
            var path = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            if (!File.Exists(path))
                return;
            var project = new PBXProject();
            project.ReadFromFile(path);
            foreach (var framework in new[] { "ARKit", "CoreVideo", "Vision" })
                project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), framework + ".framework", false);
            project.WriteToFile(path);
        }
    }
}
