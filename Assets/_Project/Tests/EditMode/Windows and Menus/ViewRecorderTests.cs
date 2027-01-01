using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo.Tests
{
    public class ViewRecorderTests
    {
        [Test]
        public void ItCutsTheLargestPieceAroundTheMiddleOfTheView()
        {
            // A square picture, looked at right of and above its middle.
            var piece = ViewRecorder.Piece(new Vector2(1600f, 1600f), new Vector2(0.55f, 0.6f), 16f / 9f);
            Assert.AreEqual(1f, piece.width, 1e-4f);
            Assert.AreEqual(9f / 16f, piece.height, 1e-4f);
            Assert.AreEqual(0.6f, piece.center.y, 1e-4f);
            // Not over its edge.
            Assert.AreEqual(1f, ViewRecorder.Piece(new Vector2(1600f, 1600f), new Vector2(0.5f, 0.95f), 16f / 9f).yMax, 1e-4f);
            piece = ViewRecorder.Piece(new Vector2(3200f, 900f), new Vector2(0.5f, 0.5f), 16f / 9f);
            Assert.AreEqual(1f, piece.height, 1e-4f);
            Assert.AreEqual(0.5f, piece.width, 1e-4f);
        }

        // Frames come some milliseconds off: in the video they're evenly apart. A late one, or one there was no room for, costs one step and not two.
        [Test]
        public void ItsPicturesAreEvenlyApart()
        {
            var clock = new ViewRecorder.RecordClock();
            clock.Begin(10.0);
            var random = new System.Random(3);
            var last = double.NaN;
            var taken = 0;
            for (var frame = 0; frame < 600; frame++)
            {
                if (!clock.IsTime(10.0 + frame / 60.0 + 0.010 * (random.NextDouble() - 0.5), out var seconds))
                    continue;
                if (!double.IsNaN(last))
                    Assert.AreEqual(1.0 / 30.0, seconds - last, 1e-6, $"frame {frame}");
                clock.Took();
                last = seconds;
                taken++;
            }
            Assert.AreEqual(300, taken);
            Assert.IsTrue(clock.IsTime(20.0, out _), "due, but there's no room for it");
            Assert.IsTrue(clock.IsTime(20.0 + 1.0 / 60.0, out var next), "so the next frame is");
            Assert.AreEqual(last + 3.0 / 60.0, next, 1e-6);
        }

        // As the plug-in gets it: the top row first, blue before red, and no lighter or darker than it was.
        [Test]
        public void TheVideoIsTheRightWayUpAndTheRightColors()
        {
            var eye = new RenderTexture(64, 64, 24) { antiAliasing = 4 };
            var made = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (var i = 0; i < 64 * 64; i++)
                made.SetPixel(i % 64, i / 64, i / 64 >= 32 ? new Color32(200, 100, 50, 255) : new Color32(20, 40, 160, 255));
            made.Apply();
            var picture = ViewRecorder.MakePicture();
            try
            {
                Graphics.Blit(made, eye);
                ViewRecorder.Copy(eye, new Vector2(0.5f, 0.5f), picture);
                var request = AsyncGPUReadback.Request(picture, 0, TextureFormat.RGBA32);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                var pixels = request.GetData<byte>();
                Assert.AreEqual(ViewRecorder.k_Width * ViewRecorder.k_Height * 4, pixels.Length);
                void Expect(int row, byte red, byte green, byte blue)
                {
                    var at = (row * ViewRecorder.k_Width + ViewRecorder.k_Width / 2) * 4;
                    Assert.AreEqual(blue, pixels[at], 2);
                    Assert.AreEqual(green, pixels[at + 1], 2);
                    Assert.AreEqual(red, pixels[at + 2], 2);
                }
                Expect(100, 200, 100, 50);
                Expect(ViewRecorder.k_Height - 100, 20, 40, 160);
            }
            finally
            {
                eye.Release();
                picture.Release();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(picture);
                Object.DestroyImmediate(made);
            }
        }
    }
}
