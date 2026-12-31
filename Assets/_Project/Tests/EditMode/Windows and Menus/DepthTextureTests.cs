using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo.Tests
{
    public class DepthTextureTests
    {
        static XRTextureDescriptor Of(Texture2D texture, IntPtr native) =>
            new(native, texture.width, texture.height, 1, texture.format, 0, 1, XRTextureType.Texture2D);

        // On the phone one image without depth stopped the camera's picture until the app was opened again (2026-12-31).
        [Test]
        public void AnImageWithoutDepthBreaksNothing()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("needs a graphics chip");
            var one = new Texture2D(8, 4, TextureFormat.RFloat, false);
            var two = new Texture2D(8, 4, TextureFormat.RFloat, false);
            var large = new Texture2D(16, 8, TextureFormat.RFloat, false);
            foreach (var each in new[] { one, two, large })
                each.Apply();
            var depth = new DepthTexture();
            try
            {
                // As the camera starts there's none yet.
                Assert.IsNull(depth.Take(default(XRTextureDescriptor)));
                Assert.IsNull(depth.Take((XROcclusionSubsystem)null));
                var shown = depth.Take(Of(one, one.GetNativeTexturePtr()));
                Assert.IsTrue(shown != null);
                foreach (var none in new[] { default, Of(one, IntPtr.Zero) })
                {
                    Assert.IsNull(depth.Take(none));
                    Assert.IsTrue(shown != null, "the last one is kept");
                    Assert.AreSame(shown, depth.Take(Of(two, two.GetNativeTexturePtr())), "and goes on with the next");
                }
                Assert.AreEqual(16, depth.Take(Of(large, large.GetNativeTexturePtr())).width);
                Assert.IsTrue(depth.Take(Of(one, one.GetNativeTexturePtr())) != null);
            }
            finally
            {
                depth.Dispose();
                foreach (var each in new[] { one, two, large })
                    UnityEngine.Object.DestroyImmediate(each);
            }
        }
    }
}
