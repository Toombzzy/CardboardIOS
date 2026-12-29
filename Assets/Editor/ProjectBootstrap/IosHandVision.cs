using System.IO;
using CardboardXR.Hands;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace ProjectBootstrap
{
    // Links what CardboardXRHandVision.mm and CardboardXRHandLandmarker.mm use, and puts the latter's model among the
    // app's streaming assets. It isn't in Assets/StreamingAssets, which would put it in the Android app too.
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
            foreach (var framework in new[] { "ARKit", "CoreML", "CoreVideo", "Vision" })
                project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), framework + ".framework", false);
            project.WriteToFile(path);

            const string model = "Assets/_Project/Hands/Models/" + HandLandmarkerCoreMl.FileName;
            if (!File.Exists(model))
            {
                Debug.LogError($"[Bootstrap] Missing {model}; the hand model will run on the CPU (Tools/make_coreml_hand_model.py makes it)");
                return;
            }
            var folder = Path.Combine(report.summary.outputPath, "Data", "Raw");
            Directory.CreateDirectory(folder);
            File.Copy(model, Path.Combine(folder, HandLandmarkerCoreMl.FileName), true);
        }
    }
}
