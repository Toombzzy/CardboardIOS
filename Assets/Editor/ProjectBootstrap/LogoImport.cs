using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Imports the apps' logos (AppLogo) so that they're sharp up close and don't shimmer from afar: smaller copies of each to draw from, and little compression.
    class LogoImport : AssetPostprocessor
    {
        const string k_Folder = "Assets/_Project/UI/Resources/Logos/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(k_Folder))
                return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = 512,
                format = TextureImporterFormat.ASTC_4x4,
            });
        }
    }
}
