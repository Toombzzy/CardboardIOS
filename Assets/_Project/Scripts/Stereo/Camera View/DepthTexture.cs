using System;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo
{
    // The depth ARKit measured for its newest image, as a texture. AR Foundation has one too (AROcclusionManager.TryGetEnvironmentDepthTexture), but a single
    // image without depth, as when the camera starts or is shaken, breaks that for good: it destroys its texture before it finds there's no new one, and
    // from then on throws each time it's asked, which took the camera's picture, the hands and the room with it. This keeps its texture through such an image.
    public sealed class DepthTexture : IDisposable
    {
        Texture2D m_Texture;
        XRTextureDescriptor m_Shown;

        // Null when there's none for now.
        public Texture2D Take(XROcclusionSubsystem subsystem) =>
            subsystem != null && subsystem.running && subsystem.TryGetEnvironmentDepth(out var newest) ? Take(newest) : null;

        // Public, for testing.
        public Texture2D Take(XRTextureDescriptor newest)
        {
            if (!newest.valid || newest.textureType != XRTextureType.Texture2D)
                return null;
            if (m_Texture != null && m_Shown.hasIdenticalTextureMetadata(newest))
            {
                if (m_Shown.nativeTexture != newest.nativeTexture)
                    m_Texture.UpdateExternalTexture(newest.nativeTexture);
            }
            else
            {
                Dispose();
                m_Texture = Texture2D.CreateExternalTexture(newest.width, newest.height, newest.format, newest.mipmapCount > 1, false, newest.nativeTexture);
                m_Texture.name = "Measured Depth";
                m_Texture.wrapMode = TextureWrapMode.Clamp;
                m_Texture.filterMode = FilterMode.Bilinear;
                m_Texture.hideFlags = HideFlags.HideAndDontSave;
            }
            m_Shown = newest;
            return m_Texture;
        }

        public void Dispose()
        {
            if (m_Texture != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(m_Texture);
                else
                    UnityEngine.Object.DestroyImmediate(m_Texture);
            }
            m_Texture = null;
            m_Shown = default;
        }
    }
}
