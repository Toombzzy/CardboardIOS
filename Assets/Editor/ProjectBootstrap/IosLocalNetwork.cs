using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace ProjectBootstrap
{
    // For Steam (Assets/_Project/Demos/Steam): says why the app looks for a PC at home, without which iOS wouldn't ask the user, and lets it talk to one. A PC with Sunshine has no certificate
    // from an authority, and its address is the user's own, so it can't be listed here; the app itself checks that it's the PC that was paired (Native/Steam/pc.m).
    class IosLocalNetwork : IPostprocessBuildWithReport
    {
        public int callbackOrder => 6;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;
            var info = Path.Combine(report.summary.outputPath, "Info.plist");
            if (!File.Exists(info))
                return;
            var plist = new PlistDocument();
            plist.ReadFromFile(info);
            plist.root.SetString("NSLocalNetworkUsageDescription", "Steam finds your gaming PC on your home network, to show its games here.");
            // On its own: with one of its narrower kinds beside it, iOS doesn't count it.
            plist.root.CreateDict("NSAppTransportSecurity").SetBoolean("NSAllowsArbitraryLoads", true);
            plist.WriteToFile(info);
        }
    }
}
