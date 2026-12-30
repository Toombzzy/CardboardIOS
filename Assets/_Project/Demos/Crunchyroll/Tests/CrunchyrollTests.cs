using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Crunchyroll.Tests
{
    public class CrunchyrollTests
    {
        static readonly Vector2[] k_Left = { new(0.1f, 0.2f), new(0.4f, 0.25f), new(0.41f, 0.7f), new(0.12f, 0.8f) };

        [Test]
        public void ThePagesCornersGoWhereTheWindowsAre()
        {
            var map = new float[9];
            Assert.IsTrue(SheetPlace.TryMap(k_Left, map));
            var page = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            for (var i = 0; i < 4; i++)
                Assert.Less(Vector2.Distance(k_Left[i], SheetPlace.At(map, page[i])), 1e-5f, $"corner {i}");
            // Straight lines stay straight: the diagonals still cross in the page's middle.
            var middle = SheetPlace.At(map, new Vector2(0.5f, 0.5f));
            Vector2 a = k_Left[2] - k_Left[0], b = middle - k_Left[0], c = k_Left[3] - k_Left[1], d = middle - k_Left[1];
            Assert.AreEqual(0f, a.x * b.y - a.y * b.x, 1e-5f);
            Assert.AreEqual(0f, c.x * d.y - c.y * d.x, 1e-5f);
        }

        [Test]
        public void AFlatShapeIsNoPlace()
        {
            var line = new[] { new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(2f, 2f), new Vector2(3f, 3f) };
            Assert.IsFalse(SheetPlace.TryMap(line, new float[9]));
        }

        static float[] Box(float left, float right)
        {
            var map = new float[9];
            SheetPlace.TryMap(new[] { new Vector2(left, 0.2f), new Vector2(right, 0.2f), new Vector2(right, 0.8f), new Vector2(left, 0.8f) }, map);
            return map;
        }

        [Test]
        public void NeitherEyesPictureReachesTheOthers()
        {
            Assert.AreEqual(4, SheetPlace.Visible(Box(0.1f, 0.4f), Box(0.6f, 0.9f)).Count);
            // Far to the right: the left eye's would cross the middle.
            var left = Box(0.3f, 0.6f);
            var cut = SheetPlace.Visible(left, Box(0.8f, 1.1f));
            Assert.Greater(cut.Count, 2);
            foreach (var corner in cut)
                Assert.LessOrEqual(SheetPlace.At(left, corner).x, 0.5001f);
            Assert.IsEmpty(SheetPlace.Visible(Box(0.6f, 0.9f), Box(1.1f, 1.4f)));
        }

        [Test]
        public void SearchesAreAnAddress() =>
            Assert.AreEqual("https://www.crunchyroll.com/search?q=one%20piece%20%26%20more", CrunchyrollDemo.SearchAddress("one piece & more"));

        // It's asked twice for every frame.
        // The Editor's own garbage is counted now and then; the code's own would be there every time.
        [Test, Retry(3)]
        public void PlacingThePageLeavesNoGarbage()
        {
            float[] left = Box(0.3f, 0.7f), right = Box(0.4f, 0.8f), map = new float[9];
            SheetPlace.Visible(left, right);
            SheetPlace.TryMap(k_Left, map);
            Assert.That(() => { SheetPlace.Visible(left, right); SheetPlace.TryMap(k_Left, map); }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
        }
    }
}
