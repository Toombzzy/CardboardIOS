using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace ProjectBootstrap
{
    // Links what CardboardXRPhotos.mm and CardboardXRRecorder.mm use, and says why the app adds to the user's photos, without which iOS would end it.
    class IosPhotos : IPostprocessBuildWithReport
    {
        public int callbackOrder => 5;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;
            var path = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            if (!File.Exists(path))
                return;
            var project = new PBXProject();
            project.ReadFromFile(path);
            foreach (var framework in new[] { "ARKit", "AudioToolbox", "AVFoundation", "CoreImage", "CoreMedia", "CoreVideo", "Photos", "QuartzCore", "VideoToolbox" })
                project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), framework + ".framework", false);
            project.WriteToFile(path);

            var info = Path.Combine(report.summary.outputPath, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(info);
            plist.root.SetString("NSPhotoLibraryAddUsageDescription", "Photos and screenshots you take with your hands, and videos you record, are saved to your photos.");
            plist.WriteToFile(info);
        }
    }
}
