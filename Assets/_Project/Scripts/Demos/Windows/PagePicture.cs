using System;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CardboardXR.Demos
{
    // A web page's or a video's picture, written by the phone straight into what the graphics chip is then given: 32-bit RGBA, top row first. It was once copied
    // through memory of its own, 4 MB for every picture. Ask for Pixels each time, and call Show once they're written.
    public sealed class PagePicture : IDisposable
    {
        // Its top row comes first, where Unity's textures start at the bottom.
        public static readonly Rect k_UpsideDown = new(0f, 1f, 1f, -1f);

        readonly string m_Name;

        public Texture2D Texture { get; private set; }
        // In bytes.
        public int Size => Texture.width * Texture.height * 4;

        public PagePicture(string name, int width, int height)
        {
            m_Name = name;
            Texture = Make(width, height);
        }

        Texture2D Make(int width, int height) => new(width, height, TextureFormat.RGBA32, false) { name = m_Name, wrapMode = TextureWrapMode.Clamp };

        public unsafe IntPtr Pixels => (IntPtr)NativeArrayUnsafeUtility.GetUnsafePtr(Texture.GetRawTextureData<byte>());

        // What was just written is this wide and high instead, which is as many pixels: an upright video after one lying down.
        public void Reshape(int width, int height)
        {
            if (Texture.width == width && Texture.height == height)
                return;
            var shaped = Make(width, height);
            shaped.GetRawTextureData<byte>().CopyFrom(Texture.GetRawTextureData<byte>());
            Object.Destroy(Texture);
            Texture = shaped;
        }

        public void Show() => Texture.Apply(false);

        public void Dispose()
        {
            if (Texture != null)
                Object.Destroy(Texture);
            Texture = null;
        }
    }
}
