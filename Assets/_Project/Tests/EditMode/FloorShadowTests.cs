using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;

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
            Assert.IsTrue(FloorShadow.Build(k_Window, _ => -1.3f, m_Mesh));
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
            Assert.IsTrue(FloorShadow.Build(k_Window, from => from.x > 0f ? -0.6f : -1.3f, m_Mesh));
            foreach (var p in m_Mesh.vertices)
                Assert.AreEqual(p.x > 0.001f ? -0.6f : p.x < -0.001f ? -1.3f : p.y, p.y, 0.01f);
            Assert.IsFalse(FloorShadow.Build(k_Window, _ => null, m_Mesh), "nothing under it");
        }

        [Test]
        public void ItIsPlainToSeeUnderAWindowAtEyeLevel()
        {
            Assert.IsTrue(FloorShadow.Build(k_Window, _ => -1.6f, m_Mesh));
            var shapes = new System.Collections.Generic.List<Vector4>();
            m_Mesh.GetUVs(1, shapes);
            var shape = shapes[0];
            var middle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-shape.z, shape.z, shape.y)) * shape.w;
            Assert.That(middle, Is.InRange(0.3f, 0.5f), "it was once down to a sixth, which nobody saw");
        }

        [Test]
        public void ThePictureGetsTheSameWindow()
        {
            FloorShadow.ForPicture(k_Window, 0.5f, out var place, out var shape);
            Assert.AreEqual(new Vector4(0f, 1.6f, 1f, 0f), place);
            Assert.AreEqual(0.5f, shape.x);
            Assert.AreEqual(-0.3f, shape.z);
            Assert.AreEqual(0.5f, shape.w);
        }
    }
}
