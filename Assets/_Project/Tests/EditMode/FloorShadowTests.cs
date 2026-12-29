using CardboardXR.Demos;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo.Tests
{
    public class FloorShadowTests
    {
        static readonly FloorShadow.Window k_Window = new() { Middle = new Vector3(0f, 0f, 1.6f), Right = Vector3.right, Half = 0.5f, Low = -0.3f, High = 0.3f };
        Mesh m_Mesh;

        [SetUp]
        public void SetUp() => m_Mesh = new Mesh();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Mesh);

        [Test]
        public void ItLiesOnTheFloorRightUnderTheWindow()
        {
            Assert.IsTrue(FloorShadow.Build(k_Window, Vector3.zero, (_, _) => -1.3f, m_Mesh));
            var bounds = m_Mesh.bounds;
            Assert.AreEqual(-1.3f, bounds.center.y, 0.01f);
            Assert.AreEqual(0f, bounds.size.y, 1e-4f);
            Assert.AreEqual(0f, bounds.center.x, 1e-3f);
            Assert.AreEqual(1.6f, bounds.center.z, 1e-3f);
            Assert.Greater(bounds.size.x, 1f);
        }

        [Test]
        public void OnATablePartOfItIsHigher()
        {
            Assert.IsTrue(FloorShadow.Build(k_Window, Vector3.zero, (from, _) => from.x > 0f ? -0.6f : -1.3f, m_Mesh));
            foreach (var p in m_Mesh.vertices)
                Assert.AreEqual(p.x > 0.001f ? -0.6f : p.x < -0.001f ? -1.3f : p.y, p.y, 0.01f);
            Assert.IsFalse(FloorShadow.Build(k_Window, Vector3.zero, (_, _) => null, m_Mesh), "nothing under it");
        }

        [Test]
        public void ItFallsAwayFromTheLight()
        {
            var slope = RoomLight.SlopeFrom(new Vector3(-1f, 3f, 0f).normalized);
            Assert.AreEqual(1f / 3f, slope.x, 1e-3f);
            FloorShadow.Build(k_Window, slope, (_, _) => -1.3f, m_Mesh);
            Assert.AreEqual(1.3f / 3f, m_Mesh.bounds.center.x, 0.01f);
            Assert.AreEqual(RoomLight.k_MostSlope, RoomLight.SlopeFrom(new Vector3(0f, 0.1f, 1f)).magnitude, 1e-3f, "a low lamp");
        }

        static Color Room(int x, int y, int width, int height, float yaw, float pitch, float walls = 0.35f)
        {
            float atYaw = ((x + 0.5f) / width - 0.5f) * 360f, atPitch = ((y + 0.5f) / height - 0.5f) * 180f;
            var off = Vector3.Angle(Quaternion.Euler(-atPitch, atYaw, 0f) * Vector3.forward, Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward);
            return off < 9f ? Color.white : new Color(walls, walls, walls, 1f);
        }

        // Through the GPU, as on the phone, so it's the right way up too.
        [TestCase(40f, 50f)]
        [TestCase(-120f, 25f)]
        public void TheLampIsFound(float yaw, float pitch)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsAsyncGPUReadback)
                Assert.Ignore("Needs a GPU");
            var map = new Texture2D(512, 256, TextureFormat.RGBA32, false);
            var pixels = new Color[512 * 256];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = Room(i % 512, i / 512, 512, 256, yaw, pitch);
            map.SetPixels(pixels);
            map.Apply();
            Vector3? found = null;
            var request = RoomLight.Read(map, r => found = RoomLight.Find(r.GetData<Color32>(), RoomLight.k_Width, RoomLight.k_Height));
            request.WaitForCompletion();
            Object.DestroyImmediate(map);
            Assert.IsTrue(found.HasValue);
            Assert.Less(Vector3.Angle(found.Value, Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward), 6f);
        }

        static Vector3? Find(System.Func<int, int, Color> room)
        {
            var map = new NativeArray<Color32>(RoomLight.k_Width * RoomLight.k_Height, Allocator.Temp);
            for (var i = 0; i < map.Length; i++)
                map[i] = room(i % RoomLight.k_Width, i / RoomLight.k_Width);
            var found = RoomLight.Find(map, RoomLight.k_Width, RoomLight.k_Height);
            map.Dispose();
            return found;
        }

        [Test]
        public void WithoutOneClearLightThereIsNone()
        {
            const int w = RoomLight.k_Width, h = RoomLight.k_Height;
            Assert.IsNull(Find((_, _) => new Color(0.5f, 0.5f, 0.5f, 1f)), "an even room");
            Assert.IsNull(Find((_, _) => Color.clear), "nothing seen yet");
            Assert.IsNull(Find((x, y) => Color.Lerp(Room(x, y, w, h, 0f, 30f), Room(x, y, w, h, 180f, 30f), 0.5f)), "two, across from each other");
            Assert.IsNull(Find((x, y) => Room(x, y, w, h, 0f, -40f)), "only something shiny on the floor");
        }
    }
}
