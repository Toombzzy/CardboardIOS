using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // What an iPhone shows from the tap on the app until its first picture: the start's winking face (StartCover), once for each eye, instead of Unity's logo, which was
    // in two places. The launch screen is a picture iOS shows by itself before the app runs, Unity's own unless there's another; the splash came after it. Any license may
    // leave them out since Unity 6. Every build runs this: ProjectSetup only runs when a project is set up by hand, so its settings never got to the phone.
    public static class LaunchScreen
    {
        // As large as the user's iPhone's screen, 2622x1206 at 460 pixels an inch, with each face where StartCover's is through their lenses: 63 mm apart, 49 from the screen.
        const string k_Picture = "Assets/Editor/ProjectBootstrap/LaunchScreen.png";

        public static void Apply()
        {
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            if (PlayerSettings.SplashScreen.show)
                Debug.LogWarning("[Build] Unity's splash can't be turned off with this license");

            var importer = AssetImporter.GetAtPath(k_Picture) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[Build] No launch picture at {k_Picture}: the iPhone shows Unity's");
                return;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.maxTextureSize < 4096)
            {
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 4096;
                importer.SaveAndReimport();
            }
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(k_Picture);
            PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
            PlayerSettings.iOS.SetLaunchScreenImage(picture, iOSLaunchScreenImageType.iPhoneLandscapeImage);
            PlayerSettings.iOS.SetLaunchScreenImage(picture, iOSLaunchScreenImageType.iPhonePortraitImage);
            // Black around it, which Unity has no call for.
            var settings = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var color = settings.FindProperty("iOSLaunchScreenBackgroundColor");
            var fill = settings.FindProperty("iOSLaunchScreenFillPct");
            if (color == null || fill == null)
            {
                Debug.LogWarning("[Build] The launch screen's settings have other names in this Unity");
            }
            else
            {
                color.colorValue = Color.black;
                fill.floatValue = 100f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            Debug.Log($"[Build] Launch screen from {k_Picture}, splash {(PlayerSettings.SplashScreen.show ? "on" : "off")}");
        }
    }
}
