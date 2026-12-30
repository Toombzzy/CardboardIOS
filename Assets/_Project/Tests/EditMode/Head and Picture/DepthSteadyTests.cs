using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo.Tests
{
    public class DepthSteadyTests
    {
        const int k_Width = 64;
        const int k_Height = 48;
        static readonly Vector4 k_Frustum = new(0f, 0f, 1.3f, 1f);

        Material m_Material;
        DepthSteady m_Steady;
        Texture2D m_Depth;

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Needs a GPU");
            m_Material = new Material(Shader.Find("CardboardXR/PassthroughFill"));
            m_Steady = new DepthSteady(m_Material);
            m_Depth = new Texture2D(k_Width, k_Height, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point };
        }

        [TearDown]
        public void TearDown()
        {
            m_Steady?.Dispose();
            Object.DestroyImmediate(m_Depth);
            Object.DestroyImmediate(m_Material);
        }

        // How far a wall 2 m ahead that turns away to the right is from a camera, along its axis, in one place of the image.
        static float Wall(int x, int y, Matrix4x4 camera)
        {
            var ray = new Vector3(((x + 0.5f) / k_Width - 0.5f) * k_Frustum.z, ((y + 0.5f) / k_Height - 0.5f) * k_Frustum.w, 1f);
            var normal = new Vector3(0.5f, 0f, 1f);
            var from = camera.MultiplyPoint3x4(Vector3.zero);
            return (2f - Vector3.Dot(from, normal)) / Vector3.Dot(camera.MultiplyVector(ray), normal);
        }

        float[] Add(System.Func<int, int, float> depth, Matrix4x4 camera)
        {
            var values = new float[k_Width * k_Height];
            for (var y = 0; y < k_Height; y++)
                for (var x = 0; x < k_Width; x++)
                    values[y * k_Width + x] = depth(x, y);
            m_Depth.SetPixelData(values, 0);
            m_Depth.Apply(false);
            var map = m_Steady.Add(m_Depth, Matrix4x4.identity, k_Frustum, camera);
            var before = RenderTexture.active;
            RenderTexture.active = map;
            var read = new Texture2D(k_Width, k_Height, TextureFormat.RGBAFloat, false, true);
            read.ReadPixels(new Rect(0, 0, k_Width, k_Height), 0, 0);
            RenderTexture.active = before;
            var pixels = read.GetPixels();
            Object.DestroyImmediate(read);
            return System.Array.ConvertAll(pixels, p => p.r);
        }

        static Matrix4x4 Moving(int image) =>
            Matrix4x4.TRS(new Vector3(0.004f * image, 0.002f * image, 0.003f * image), Quaternion.Euler(0.1f * image, 0.4f * image, 0f), Vector3.one);

        [Test]
        public void AWallIsSteadierThanTheSensorEvenAsTheHeadMoves()
        {
            Random.InitState(1);
            float raw = 0f, steady = 0f, off = 0f;
            var count = 0;
            for (var image = 0; image < 30; image++)
            {
                var camera = Moving(image);
                var noisy = new float[k_Width * k_Height];
                for (var i = 0; i < noisy.Length; i++)
                    noisy[i] = Wall(i % k_Width, i / k_Width, camera) * (1f + 0.01f * (Random.value * 2f - 1f));
                var shown = Add((x, y) => noisy[y * k_Width + x], camera);
                if (image < 15)
                    continue;
                for (var y = 6; y < k_Height - 6; y++)
                    for (var x = 6; x < k_Width - 6; x++, count++)
                    {
                        var real = Wall(x, y, camera);
                        var error = shown[y * k_Width + x] / real - 1f;
                        raw += Mathf.Pow(noisy[y * k_Width + x] / real - 1f, 2f);
                        steady += error * error;
                        off += error;
                    }
            }
            raw = Mathf.Sqrt(raw / count);
            steady = Mathf.Sqrt(steady / count);
            TestContext.WriteLine($"Sensor {raw:P2} off, steadied {steady:P2}, on average {off / count:P3}");
            Assert.Less(steady, raw * 0.35f);
            Assert.Less(Mathf.Abs(off / count), 0.001f, "no lag to one side");
        }

        [Test]
        public void AHandCountsAtOnceAndLeavesNothingBehind()
        {
            for (var image = 0; image < 12; image++)
                Add((x, y) => 2f, Matrix4x4.identity);
            bool Hand(int x) => x is >= 20 and < 40;
            var with = Add((x, y) => Hand(x) ? 0.4f : 2f, Matrix4x4.identity);
            Assert.AreEqual(0.4f, with[24 * k_Width + 30], 0.005f);
            Assert.AreEqual(0.4f, with[24 * k_Width + 20], 0.005f, "to its edge");
            Assert.AreEqual(2f, with[24 * k_Width + 41], 0.02f);
            var without = Add((x, y) => 2f, Matrix4x4.identity);
            Assert.AreEqual(2f, without[24 * k_Width + 30], 0.02f);
        }

        [Test]
        public void APlaceWithoutAReadingKeepsItsLastForAMoment()
        {
            for (var image = 0; image < 12; image++)
                Add((x, y) => 2f, Matrix4x4.identity);
            var hole = Add((x, y) => x == 30 && y == 24 ? 0f : 2f, Matrix4x4.identity);
            Assert.AreEqual(2f, hole[24 * k_Width + 30], 0.02f);
            float[] gone = null;
            for (var image = 0; image < 30; image++)
                gone = Add((x, y) => 0f, Matrix4x4.identity);
            Assert.AreEqual(0f, gone[24 * k_Width + 30]);
        }
    }
}
