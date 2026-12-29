using System.Collections.Generic;
using CardboardXR.Demos;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class AppWindowTests
    {
        const float k_Frame = 1f / 60f;
        static readonly object k_A = new();
        static readonly object k_B = new();
        static readonly object k_C = new();

        // How long it was looked at before it came into use, or -1.
        static float Look(WindowFocus focus, object at, object inUse, float seconds)
        {
            for (var t = k_Frame; t <= seconds; t += k_Frame)
            {
                if (focus.Update(at, inUse, k_Frame) == at && at != null)
                    return t;
            }
            return -1f;
        }

        [Test]
        public void LookingForAMomentAndAHalfMovesOn()
        {
            var focus = new WindowFocus();
            Assert.That(Look(focus, k_B, k_A, 3f), Is.EqualTo(1.5f).Within(0.04f));
            Assert.IsNull(focus.On);
        }

        [Test]
        public void AGlanceOrTheOneInUseDoesNothing()
        {
            var focus = new WindowFocus();
            Assert.AreEqual(-1f, Look(focus, k_B, k_A, 1.3f));
            Assert.That(focus.Progress, Is.InRange(0.8f, 0.9f));
            Look(focus, k_A, k_A, 0.1f);
            Assert.AreEqual(0f, focus.Progress);
            Assert.AreEqual(-1f, Look(focus, k_A, k_A, 5f));
            // From the start again.
            Assert.AreEqual(-1f, Look(focus, k_B, k_A, 1.3f));
            Assert.AreEqual(-1f, Look(focus, k_C, k_A, 1.3f));
        }

        [Test]
        public void SlippingOffForAnInstantDoesntCount()
        {
            var focus = new WindowFocus();
            Look(focus, k_B, k_A, 1f);
            Look(focus, null, k_A, 0.15f);
            Assert.That(Look(focus, k_B, k_A, 3f), Is.InRange(0.4f, 0.6f));
            Look(focus, k_B, k_A, 1f);
            Look(focus, null, k_A, 0.4f);
            Assert.That(Look(focus, k_B, k_A, 3f), Is.EqualTo(1.5f).Within(0.04f));
        }

        [Test]
        public void WindowsOpenBesideEachOtherWithoutTouching()
        {
            var taken = new List<Rect>();
            var sizes = new[] { new Vector2(1.6f, 1.2f), new Vector2(1.4f, 1.2f), new Vector2(1f, 0.8f), new Vector2(1.1f, 1.1f), new Vector2(1.1f, 0.6f), new Vector2(0.9f, 0.4f), new Vector2(1f, 0.45f) };
            foreach (var size in sizes)
            {
                var spot = WindowRow.Around(WindowRow.FreeSpot(size, taken), size);
                foreach (var other in taken)
                    Assert.IsFalse(spot.Overlaps(other), $"{spot} on {other}");
                taken.Add(spot);
                Assert.Less(Mathf.Abs(spot.center.x), 1.9f, "near enough ahead to read");
                Assert.Less(Mathf.Abs(spot.center.y), 1.3f);
            }
            Assert.AreEqual(Vector2.zero, taken[0].center);
            Assert.AreEqual(1.58f, taken[1].center.x, 1e-3f, "the first beside it goes to the right");
            Assert.AreEqual(0f, taken[1].center.y);
        }

        [Test]
        public void AClosedWindowsSpotIsUsedAgain()
        {
            var one = Vector2.one;
            var taken = new List<Rect> { WindowRow.Around(new Vector2(1.08f, 0f), one), WindowRow.Around(new Vector2(-1.08f, 0f), one) };
            Assert.Less(WindowRow.FreeSpot(one, taken).magnitude, 1e-3f);
            Assert.Greater(WindowRow.FreeSpot(new Vector2(1.4f, 1f), taken).magnitude, 1f, "too wide for the gap");
        }

        [Test]
        public void WindowsAreParallelUntilTheUserTurnsAway()
        {
            var row = new WindowRow();
            var head = new Vector3(0.3f, 1.6f, -0.2f);
            row.Face(head, 40f);
            var first = row.Place(Vector2.one, new (Vector3, Vector2)[0]);
            // The head has turned a little to look at it.
            row.Face(head, 70f);
            var second = row.Place(Vector2.one, new[] { (first.position, Vector2.one) });
            Assert.AreEqual(0f, Quaternion.Angle(first.rotation, second.rotation), 0.01f);
            Assert.AreEqual(first.position.y, second.position.y, 1e-4f);
            Assert.AreEqual(1.08f, Vector3.Dot(second.position - first.position, first.rotation * Vector3.right), 1e-3f);
            Assert.AreEqual(0f, Vector3.Dot(second.position - first.position, first.rotation * Vector3.forward), 1e-3f);
            // Turned right around: in front there, not beside those.
            row.Face(head, 220f);
            var third = row.Place(Vector2.one, new[] { (first.position, Vector2.one), (second.position, Vector2.one) });
            Assert.Greater(Vector3.Dot(third.position - head, Quaternion.Euler(0f, 220f, 0f) * Vector3.forward), 1.5f);
        }

        static Rect[] Windows(params (float x, float y, float width)[] windows) =>
            System.Array.ConvertAll(windows, w => WindowRow.Around(new Vector2(w.x, w.y), new Vector2(w.width, 1f)));

        [Test]
        public void WindowsOpenToTheSidesOfTheMenu()
        {
            var row = new WindowRow();
            row.Aim(Vector3.zero, 0f);
            var size = new Vector2(1.6f, 1.2f);
            var first = row.Place(size, new (Vector3, Vector2)[0], 1.4f);
            var second = row.Place(size, new[] { (first.position, size) }, 1.4f);
            Assert.AreEqual(0.7f + WindowRow.k_Gap + 0.8f, first.position.x, 1e-3f);
            Assert.AreEqual(-first.position.x, second.position.x, 1e-3f);
            Assert.AreEqual(first.position.y, second.position.y, 1e-3f);
        }

        [Test]
        public void OnceTheMenuClosesTheyMeetInTheMiddle()
        {
            var to = WindowRow.Arrange(Windows((1.58f, 0f, 1.6f), (-1.3f, 0f, 1f)), 0f, new Rect[0]);
            Assert.AreEqual(WindowRow.k_Gap, to[0].x - 0.8f - (to[1].x + 0.5f), 1e-3f, "side by side");
            Assert.AreEqual(0f, to[0].x + 0.8f + (to[1].x - 0.5f), 1e-3f, "and centered");
            Assert.Greater(to[0].x, to[1].x, "each on the side it was");
            Assert.AreEqual(Vector2.zero, WindowRow.Arrange(Windows((1.58f, 0f, 1.6f)), 0f, new Rect[0])[0]);
        }

        [Test]
        public void AMenuPartsTheWindows()
        {
            var windows = Windows((-0.6f, 0f, 1f), (0.6f, 0f, 1f), (0f, 1.2f, 1f));
            var to = WindowRow.Arrange(windows, 1.4f, new Rect[0]);
            Assert.AreEqual(-1.28f, to[0].x, 1e-3f);
            Assert.AreEqual(1.28f, to[1].x, 1e-3f);
            var menu = new Rect(-0.7f, -5f, 1.4f, 10f);
            for (var i = 0; i < to.Length; i++)
            {
                Assert.IsFalse(WindowRow.Around(to[i], windows[i].size).Overlaps(menu));
                for (var j = 0; j < i; j++)
                    Assert.IsFalse(WindowRow.Around(to[i], windows[i].size).Overlaps(WindowRow.Around(to[j], windows[j].size)));
            }
        }

        [Test]
        public void TheyDontMeetOnAWindowTheUserPutThere()
        {
            var kept = WindowRow.Around(Vector2.zero, Vector2.one);
            var windows = Windows((1.3f, 0f, 1f), (-1.3f, 0f, 1f));
            var to = WindowRow.Arrange(windows, 0f, new[] { kept });
            foreach (var at in to)
                Assert.IsFalse(WindowRow.Around(at, Vector2.one).Overlaps(kept));
            Assert.AreEqual(2.16f, Mathf.Abs(to[0].x - to[1].x), 1e-3f);
        }

        [Test]
        public void FullScreenFillsTheViewAndNoMore()
        {
            foreach (var size in new[] { new Vector2(1.6f, 1.2f), new Vector2(1f, 0.4f), new Vector2(1f, 1.1f) })
            {
                var full = size * DemoManager.FullScale(size);
                var across = 2f * Mathf.Atan(full.x / 2f / M3Theme.k_PanelDistance) * Mathf.Rad2Deg;
                var up = 2f * Mathf.Atan(full.y / 2f / M3Theme.k_PanelDistance) * Mathf.Rad2Deg;
                Assert.LessOrEqual(across, 76.1f);
                Assert.LessOrEqual(up, 56.1f);
                Assert.IsTrue(across > 75f || up > 55f);
            }
            Assert.AreEqual(1f, DemoManager.FullScale(new Vector2(4f, 3f)), "never smaller");
        }

        [Test]
        public void AWindowTurnsNothingOff()
        {
            var video = new DemoRequirements { Passthrough = Need.Off, Hands = Need.Off, SixDof = Need.Off };
            var room = new CoreState(true, true, true);
            Assert.AreEqual(room, CoreState.Resolve(room, video.InWindow));
            Assert.IsFalse(CoreState.Resolve(room, video).Passthrough);
            var paint = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On };
            Assert.AreEqual(room, CoreState.Resolve(default, paint.InWindow));
        }

        [Test]
        public void AFailureStillPutsBackWhatWasChanged()
        {
            var held = false;
            System.Collections.IEnumerator Fails()
            {
                yield return null;
                throw new System.InvalidOperationException("no scene");
            }
            System.Collections.IEnumerator Holds()
            {
                held = true;
                try
                {
                    yield return Fails();
                }
                finally
                {
                    held = false;
                }
            }
            System.Exception caught = null;
            var run = DemoManager.Safely(Holds(), e => caught = e);
            while (run.MoveNext())
                Assert.IsTrue(held);
            Assert.IsNotNull(caught);
            Assert.IsFalse(held);
        }

        [Test]
        public void EveryPanelHasItsCirclesOverItsCorner()
        {
            var panel = WorldUi.Panel("Test", null, new Vector2(400f, 200f), M3Theme.k_PanelDistance);
            try
            {
                var badges = panel.GetComponentsInChildren<WindowBadge>();
                Assert.AreEqual(2, badges.Length);
                Assert.IsFalse(badges[0].IsFullScreen, "the one that closes is found first");
                var close = (RectTransform)badges[0].transform;
                var badge = (RectTransform)badges[1].transform;
                Assert.AreEqual(48f, badge.anchoredPosition.x - close.anchoredPosition.x, 1e-3f, "full screen at the corner, close to its left");
                Assert.AreEqual(badge.anchoredPosition.y, close.anchoredPosition.y);
                foreach (var size in new[] { new Vector2(400f, 200f), new Vector2(600f, 500f) })
                {
                    panel.sizeDelta = size;
                    var at = panel.InverseTransformPoint(badge.position);
                    Assert.That(at.x, Is.InRange(size.x / 2f - 30f, size.x / 2f));
                    Assert.That(at.y - badge.rect.height / 2f, Is.GreaterThan(size.y / 2f), "clear of the window");
                    Assert.AreEqual(0f, at.z, 1e-3f);
                    Assert.AreEqual(0f, Quaternion.Angle(panel.rotation, badge.rotation), 1e-3f);
                }
                Assert.IsFalse(PanelGrab.IsEmptyPart(badge.gameObject, panel));
            }
            finally
            {
                Object.DestroyImmediate(panel.gameObject);
            }
        }
    }
}
