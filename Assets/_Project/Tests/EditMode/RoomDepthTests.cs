using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo.Tests
{
    public class RoomDepthTests
    {
        const int k_Width = 256;
        const int k_Height = 192;
        static readonly Vector4 k_Frustum = new(0f, 0f, 1.5f, 1.125f);
        // How far an eye is from the camera, in meters.
        const float k_Eye = 0.09f;

        Material m_Material;
        RoomDepth m_Room;
        Texture2D m_Depth;

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Needs a GPU");
            m_Material = new Material(Shader.Find("CardboardXR/PassthroughFill"));
            m_Room = new RoomDepth(m_Material);
            m_Depth = new Texture2D(k_Width, k_Height, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point };
        }

        [TearDown]
        public void TearDown()
        {
            m_Room?.Dispose();
            Object.DestroyImmediate(m_Depth);
            Object.DestroyImmediate(m_Material);
        }

        // One over the depth, across the middle row of the map.
        float[] Add(System.Func<int, int, float> depth, float time, Matrix4x4? camera = null)
        {
            var values = new float[k_Width * k_Height];
            for (var i = 0; i < values.Length; i++)
                values[i] = depth(i % k_Width, i / k_Width);
            m_Depth.SetPixelData(values, 0);
            m_Depth.Apply(false);
            var before = RenderTexture.active;
            RenderTexture.active = m_Room.Add(m_Depth, Matrix4x4.identity, k_Frustum, camera ?? Matrix4x4.identity, 1f / 3f, time);
            var read = new Texture2D(RoomDepth.k_Width, RoomDepth.k_Height, TextureFormat.RGBAFloat, false, true);
            read.ReadPixels(new Rect(0, 0, RoomDepth.k_Width, RoomDepth.k_Height), 0, 0);
            RenderTexture.active = before;
            var row = System.Array.ConvertAll(read.GetPixels(0, RoomDepth.k_Height / 2, RoomDepth.k_Width, 1), p => p.r);
            Object.DestroyImmediate(read);
            return row;
        }

        // The most a line bends within a couple of degrees, in degrees as an eye sees it: how much the shift changes from one place to the next.
        static float Bend(float[] nearness)
        {
            var most = 0f;
            for (var x = 4; x < nearness.Length - 5; x++)
                most = Mathf.Max(most, Mathf.Abs(nearness[x + 1] - nearness[x]) * k_Eye * Mathf.Rad2Deg);
            return most;
        }

        // A curtain 2 m away, whose folds the sensor has 10% off, with the window's glass beside it, read as 8 m.
        static float Curtain(int x, int y) => x > 170 ? 8f : 2f * (1f + 0.1f * Mathf.Sin(x * 0.6f)) * (1f + 0.01f * (Mathf.PerlinNoise(x * 0.9f, y * 0.9f) - 0.5f));

        [Test]
        public void ACurtainsEdgesStayStraight()
        {
            var raw = new float[RoomDepth.k_Width];
            for (var i = 0; i < raw.Length; i++)
                raw[i] = 1f / Curtain(i * 4 + 2, 96);
            float before = Bend(raw), now = Bend(Add(Curtain, 0f));
            TestContext.WriteLine($"Bends by {before:F2} degrees by its own depth, {now:F2} by the room's");
            Assert.Greater(before, 1f);
            Assert.Less(now, 0.15f);
        }

        [Test]
        public void AWallIsAsFarAsItIsAndAHandIsNoPartOfIt()
        {
            foreach (var nearness in Add((_, _) => 2f, 0f))
                Assert.AreEqual(0.5f, nearness, 0.005f);
            m_Room.Reset();
            foreach (var nearness in Add((x, _) => x is > 100 and < 150 ? 0.4f : 2f, 0f))
                Assert.AreEqual(0.5f, nearness, 0.01f);
        }

        [Test]
        public void ItChangesLittleByLittleAndComesAlongWithTheHead()
        {
            Add((_, _) => 2f, 0f);
            Assert.AreEqual(0.5f, Add((_, _) => 3f, 0.016f)[32], 0.02f, "not at once");
            for (var i = 0; i < 200; i++)
                Add((_, _) => 3f, 0.016f * (i + 2));
            Assert.AreEqual(1f / 3f, Add((_, _) => 3f, 4f)[32], 0.005f);
            // Half a meter nearer to the same wall.
            m_Room.Reset();
            Add((_, _) => 3f, 0f);
            Assert.AreEqual(0.4f, Add((_, _) => 2.5f, 0.016f, Matrix4x4.Translate(new Vector3(0f, 0f, 0.5f)))[32], 0.005f);
        }
    }
}
