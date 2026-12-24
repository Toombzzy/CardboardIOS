using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class WindowTests
    {
        [Test]
        public void EveryMenuWithASurfaceIsAWindow()
        {
            var with = M3.Canvas("With", null, new Vector2(400f, 200f), 1.5f, M3Theme.SurfaceContainer);
            var without = M3.Canvas("Without", null, new Vector2(400f, 200f), 1.5f);
            try
            {
                Assert.IsTrue(with.TryGetComponent<M3Window>(out _));
                Assert.IsFalse(without.TryGetComponent<M3Window>(out _));
            }
            finally
            {
                Object.DestroyImmediate(with.gameObject);
                Object.DestroyImmediate(without.gameObject);
            }
        }

        [Test]
        public void ItReachesAroundTheMenuAndBehindItButLeavesItsMiddleFree()
        {
            var mesh = new Mesh();
            M3Window.Build(new Vector2(400f, 200f), 32f, mesh);
            Assert.Greater(mesh.bounds.extents.x, 230f);
            Assert.GreaterOrEqual(mesh.bounds.min.z, 0f, "nothing in front of the text");
            Assert.Greater(mesh.bounds.max.z, 20f);
            Assert.AreEqual(24, mesh.triangles.Length / 3);
            foreach (var v in mesh.vertices)
                Assert.IsFalse(Mathf.Abs(v.x) < 150f && Mathf.Abs(v.y) < 50f);
            Object.DestroyImmediate(mesh);
        }

        // The line had gaps at the toolbar's ends, where the corner's curve crossed the hole.
        [TestCase(32f)]
        [TestCase(60f)]
        public void ItsHoleStaysInsideTheCornersCurve(float radius)
        {
            var mesh = new Mesh();
            M3Window.Build(new Vector2(400f, 120f), radius, mesh);
            // The line's inner corner, the last vertex but one of the third ring.
            var corner = mesh.vertices[22];
            var fromCentre = new Vector2(corner.x - (200f - radius), corner.y - (60f - radius));
            Assert.IsTrue(fromCentre.x < 0f || fromCentre.y < 0f || fromCentre.magnitude < radius);
            Object.DestroyImmediate(mesh);
        }
    }
}
