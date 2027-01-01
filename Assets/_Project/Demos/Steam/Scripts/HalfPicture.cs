using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CardboardXR.Demos.Steam
{
    // The PC's picture at half its size, each pixel made of four. In a small window an eye has far fewer pixels for it than it has itself, and skipping the rest makes small words
    // sparkle with every move of the head. Full screen shows all of it.
    public sealed class HalfPicture : IDisposable
    {
        // How many of the picture's pixels there are for each of the eye's, from which it's halved, and under which it no longer is: apart, so that it doesn't go back and forth.
        const float k_From = 2f;
        const float k_Until = 1.75f;

        RenderTexture m_Half;

        public bool IsOn { get; private set; }

        // Whether it's better halved. shown: how many of the eye's pixels it's across, or 0 if that isn't known. Pure, for testing.
        public static bool IsBetter(int width, float shown, bool was) => shown > 0f && width > shown * (was ? k_Until : k_From);

        // With each new picture: what to show of it.
        public Texture Of(Texture picture, float shown)
        {
            IsOn = IsBetter(picture.width, shown, IsOn);
            if (!IsOn)
                return picture;
            var size = new Vector2Int(picture.width / 2, picture.height / 2);
            if (m_Half == null || m_Half.width != size.x || m_Half.height != size.y)
            {
                Dispose();
                IsOn = true;
                m_Half = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Steam Half", wrapMode = TextureWrapMode.Clamp };
            }
            var before = RenderTexture.active;
            // Right between four of its pixels each time, so that the graphics chip mixes them by itself.
            Graphics.Blit(picture, m_Half);
            RenderTexture.active = before;
            return m_Half;
        }

        public void Dispose()
        {
            IsOn = false;
            if (m_Half == null)
                return;
            m_Half.Release();
            if (Application.isPlaying)
                Object.Destroy(m_Half);
            else
                Object.DestroyImmediate(m_Half);
            m_Half = null;
        }
    }
}
