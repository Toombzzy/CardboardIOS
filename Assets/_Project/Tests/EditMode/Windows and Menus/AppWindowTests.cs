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
        public void AGameGoesOnSoonerThanAnotherApp()
        {
            var focus = new WindowFocus();
            var game = new object();
            var looked = 0f;
            while (looked < 3f && focus.Update(game, null, 1f / 60f, WindowFocus.k_GameDwellSeconds) != game)
                looked += 1f / 60f;
            Assert.AreEqual(0.8f, looked, 0.05f);
        }

        [Test]
        public void AGameGoesOnForThreeSecondsAfterALookAwayAndWaitsUntilItsLookedAt()
        {
            var away = new LookAway();
            var now = 50f;
            bool For(bool on, float seconds)
            {
                for (var i = 0; i < Mathf.RoundToInt(seconds * 60f); i++)
                    away.Update(on, now += 1f / 60f);
                return away.GoesOn;
            }
            Assert.IsTrue(For(true, 1f));
            Assert.IsTrue(For(false, 2.9f), "not yet");
            Assert.IsTrue(For(true, 0.1f));
            Assert.IsTrue(For(false, 2.9f), "counted anew");
            Assert.IsFalse(For(false, 0.2f), "three seconds");
            Assert.IsFalse(For(true, 0.05f), "a glance across it");
            For(false, 1f);
            Assert.IsTrue(For(true, 0.3f));
            For(false, 4f);
            // While it waits it's only asked now and then.
            away.Update(true, now += 0.1f);
            Assert.IsFalse(away.GoesOn);
            Assert.IsTrue(away.Update(true, now += 0.1f));
            Assert.IsTrue(away.Update(false, now += 500f), "it slept: that's not looking away");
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
                Assert.Less(Mathf.Abs(spot.center.x), 2.7f, "no farther around than the user's side");
                Assert.Less(Mathf.Abs(spot.center.y), 1.3f);
            }
            Assert.AreEqual(Vector2.zero, taken[0].center);
            Assert.AreEqual(1.5f + WindowRow.k_Gap, taken[1].center.x, 1e-3f, "the first beside it goes to the right");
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
        public void WindowsCurveAroundTheUserUntilTheyTurnAway()
        {
            var row = new WindowRow();
            var head = new Vector3(0.3f, 1.6f, -0.2f);
            row.Face(head, 40f);
            var first = row.Place(Vector2.one, new (Vector3, Vector2)[0]);
            // The head has turned a little to look at it.
            row.Face(head, 70f);
            var second = row.Place(Vector2.one, new[] { (first.position, Vector2.one) });
            foreach (var window in new[] { first, second })
            {
                Assert.AreEqual(first.position.y, window.position.y, 1e-4f, "level with each other");
                var away = window.position - head;
                away.y = 0f;
                Assert.AreEqual(M3Theme.k_PanelDistance * Mathf.Cos(M3Theme.k_PanelPitch * Mathf.Deg2Rad), away.magnitude, 1e-3f, "as near as each other");
                Assert.AreEqual(0f, Vector3.Angle(window.rotation * Vector3.forward, away), 0.05f, "facing the user");
                Assert.AreEqual(0f, Vector3.Angle(window.rotation * Vector3.up, Vector3.up), 0.05f, "upright");
            }
            Assert.AreEqual(40f, first.rotation.eulerAngles.y, 0.05f, "it stays where the user first looked");
            Assert.Greater(Mathf.DeltaAngle(first.rotation.eulerAngles.y, second.rotation.eulerAngles.y), 25f);
            // Seen from the user, one's edge comes a little before the other's.
            var edge = first.position + first.rotation * Vector3.right * 0.5f - head;
            var next = second.position - second.rotation * Vector3.right * 0.5f - head;
            Assert.That(Vector3.SignedAngle(new Vector3(edge.x, 0f, edge.z), new Vector3(next.x, 0f, next.z), Vector3.up), Is.InRange(1f, 6f));
            // Turned right around: in front there, not beside those.
            row.Face(head, 220f);
            var third = row.Place(Vector2.one, new[] { (first.position, Vector2.one), (second.position, Vector2.one) });
            Assert.Greater(Vector3.Dot(third.position - head, Quaternion.Euler(0f, 220f, 0f) * Vector3.forward), 1.5f);
        }

        [Test]
        public void APlaceInTheRowIsWhereItWasPut()
        {
            var row = new WindowRow();
            row.Aim(new Vector3(0.3f, 1.6f, -0.2f), 170f);
            foreach (var at in new[] { Vector2.zero, new Vector2(1.6f, 0.4f), new Vector2(-3.5f, -0.2f) })
            {
                Assert.IsTrue(row.TryInRow(row.InWorld(at).position, out var back));
                Assert.Less(Vector2.Distance(at, back), 1e-3f);
            }
        }

        [Test]
        public void AWindowSlidesAroundTheUserNotPastThem()
        {
            var row = new WindowRow();
            row.Aim(Vector3.zero, 0f);
            var from = row.InWorld(new Vector2(-2.5f, 0f)).position * 1.1f;
            var to = row.InWorld(new Vector2(2.5f, 0f)).position;
            Assert.Less(Vector3.Distance(from, row.Between(from, to, 0f)), 1e-3f);
            Assert.Less(Vector3.Distance(to, row.Between(from, to, 1f)), 1e-3f);
            for (var share = 0f; share <= 1f; share += 0.1f)
                Assert.Greater(row.Between(from, to, share).magnitude, 1.7f);
        }

        [Test]
        public void ManyWindowsNeverMeetBehindTheUser()
        {
            var taken = new List<Rect>();
            var size = WindowRow.OnCircle(new Vector2(1.6f, 1.2f));
            for (var i = 0; i < 10; i++)
            {
                var spot = WindowRow.Around(WindowRow.FreeSpot(size, taken), size);
                Assert.LessOrEqual(Mathf.Max(spot.xMax, -spot.xMin), WindowRow.k_Reach + 1e-3f);
                foreach (var other in taken)
                    Assert.IsFalse(spot.Overlaps(other));
                taken.Add(spot);
            }
        }

        static Rect[] Windows(params (float x, float y, float width)[] windows) =>
            System.Array.ConvertAll(windows, w => WindowRow.Around(new Vector2(w.x, w.y), new Vector2(w.width, 1f)));

        [Test]
        public void WindowsOpenToTheSidesOfTheMenu()
        {
            var row = new WindowRow();
            row.Aim(Vector3.zero, 0f);
            var size = new Vector2(1.6f, 1.2f);
            var wide = WindowRow.OnCircle(size).x;
            var first = row.Place(size, new (Vector3, Vector2)[0], 1.4f);
            var second = row.Place(size, new[] { (first.position, size) }, 1.4f);
            Assert.IsTrue(row.TryInRow(first.position, out var at));
            Assert.AreEqual(0.7f + WindowRow.k_Gap + 0.8f, at.x, 1e-3f);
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
            Assert.AreEqual(-1.2f - WindowRow.k_Gap, to[0].x, 1e-3f);
            Assert.AreEqual(1.2f + WindowRow.k_Gap, to[1].x, 1e-3f);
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
            Assert.AreEqual(2f + 2f * WindowRow.k_Gap, Mathf.Abs(to[0].x - to[1].x), 1e-3f);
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
        public void WindowsAreTheAppLibrarysSize()
        {
            Assert.AreEqual(AppLibrary.Size(5), WorldUi.WindowSize);
            Assert.AreEqual(WorldUi.k_WindowHeight, VisionPanel.k_Height, "the settings scroll");
        }

        [Test]
        public void ABarIsUnderItsWindowAndCountsAsItsHeight()
        {
            var panel = WorldUi.Panel("Test", null, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            try
            {
                Assert.AreEqual(WorldUi.WindowSize, WindowBar.SizeWith(panel));
                var bar = WorldUi.Bar("Bar", panel, 80f);
                // Between its buttons, and around it, it moves the window.
                var button = M3.ToolbarItem("Button", bar, "close", "Button", Vector2.zero, 120f, null);
                Assert.LessOrEqual(((RectTransform)button.transform).rect.width, 100f, "room between two");
                Assert.IsFalse(PanelGrab.IsEmptyPart(button.gameObject, panel));
                foreach (var part in new[] { bar.gameObject, bar.GetComponentInChildren<BarGrip>().gameObject })
                {
                    Assert.IsTrue(BarGrip.IsOn(part) && PanelGrab.IsEmptyPart(part, panel), part.name);
                }
                Assert.IsFalse(BarGrip.IsOn(panel.gameObject));
                foreach (var height in new[] { WorldUi.k_WindowHeight, 200f })
                {
                    panel.sizeDelta = new Vector2(WorldUi.k_WindowWidth, height);
                    var corners = new Vector3[4];
                    bar.GetWorldCorners(corners);
                    var top = panel.InverseTransformPoint(corners[1]).y;
                    var bottom = panel.InverseTransformPoint(corners[0]).y;
                    Assert.That(top, Is.InRange(-height / 2f - 20f, -height / 2f - 1f), "clear of the window, but near");
                    Assert.AreEqual(-2f * bottom, WindowBar.SizeWith(panel).y, 0.01f);
                }
                bar.gameObject.SetActive(false);
                Assert.AreEqual(200f, WindowBar.SizeWith(panel).y);
            }
            finally
            {
                Object.DestroyImmediate(panel.gameObject);
            }
        }

        [Test]
        public void OnlyLargeWindowsHaveALineUnderThem()
        {
            Assert.IsTrue(WindowShadow.IsLarge(WorldUi.WindowSize));
            Assert.IsFalse(WindowShadow.IsLarge(new Vector2(WorldUi.k_WindowWidth, 124f)), "the room scan's");
            Assert.IsFalse(WindowShadow.IsLarge(new Vector2(400f, 300f)));
            var line = WindowShadow.Line(WorldUi.WindowSize, 90f, WorldUi.k_WindowWidth);
            Assert.Less(line.yMax, -WorldUi.k_WindowHeight / 2f - 90f, "clear of the window and its bar");
            Assert.AreEqual(0f, line.center.x, 1e-3f);
            Assert.Less(line.width, WorldUi.k_WindowWidth);
        }

        [Test]
        public void ALockedWindowIsRedAndStaysWhereItIs()
        {
            var panel = WorldUi.Panel("Test", null, new Vector2(400f, 200f), M3Theme.k_PanelDistance);
            try
            {
                panel.position = new Vector3(0.3f, 1.2f, 1.7f);
                var grab = panel.GetComponent<PanelGrab>();
                var circle = System.Array.Find(panel.GetComponentsInChildren<WindowBadge>(), badge => badge.IsLock);
                var button = circle.GetComponent<UnityEngine.UI.Button>();
                Color Shown()
                {
                    circle.Refresh();
                    return circle.transform.Find("Circle").GetComponent<UnityEngine.UI.Image>().color;
                }
                Assert.IsFalse(grab.IsLocked);
                Assert.AreEqual(Shown().r, Shown().g, 0.05f, "gray");
                button.onClick.Invoke();
                Assert.IsTrue(grab.IsLocked && grab.IsKept);
                Assert.Greater(Shown().r, 3f * Shown().g, "red");
                // Neither a pinch nor a walk moves it.
                grab.Place.Grab(Vector3.zero, new Vector3(0f, 0f, 0.5f));
                Assert.IsFalse(grab.Place.IsHeld);
                var before = grab.Place.Point;
                for (var i = 0; i < 120; i++)
                    Assert.IsFalse(grab.Place.Walk(new Vector3(0f, 0f, -0.02f * i), 40f, 1f / 60f));
                Assert.AreEqual(before, grab.Place.Point);
                button.onClick.Invoke();
                Assert.IsFalse(grab.IsLocked);
                grab.Place.Grab(Vector3.zero, new Vector3(0f, 0f, 0.5f));
                Assert.IsTrue(grab.Place.IsHeld, "unlocked, a pinch carries it again");
            }
            finally
            {
                Object.DestroyImmediate(panel.gameObject);
            }
        }

        [Test]
        public void RecenteringLeavesALockedWindowAtItsSpotInTheRoom()
        {
            var before = new Pose(new Vector3(0.2f, -0.3f, 0.5f), Quaternion.Euler(0f, 30f, 0f));
            var after = new Pose(new Vector3(-1f, 0.1f, 0.7f), Quaternion.Euler(0f, -75f, 0f));
            var spot = new Pose(new Vector3(0.4f, 1.1f, 2f), Quaternion.Euler(0f, 10f, 0f));
            var window = spot.GetTransformedBy(before);
            var now = PanelGrab.InSession(window, before).GetTransformedBy(after);
            Assert.Less(Vector3.Distance(spot.GetTransformedBy(after).position, now.position), 1e-4f);
            Assert.AreEqual(0f, Quaternion.Angle(spot.GetTransformedBy(after).rotation, now.rotation), 0.1f);
        }

        [Test]
        public void AWindowsVolumeGlidesToWhereItsPut()
        {
            var data = new float[200];
            System.Array.Fill(data, 1f);
            Assert.AreEqual(0.25f, GameSound.Level(data, 2, 1f, 0.25f));
            Assert.Greater(data[0], 0.95f, "no click");
            Assert.AreEqual(data[0], data[1], "both ears alike");
            Assert.AreEqual(0.25f, data[199], 1e-4f);
            for (var i = 2; i < data.Length; i += 2)
                Assert.LessOrEqual(data[i], data[i - 2]);
            GameSound.Level(data, 2, 0f, 0f);
            Assert.AreEqual(0f, data[100], "off is silent");
            Assert.AreEqual(1f, Demo.Gain(1f));
            Assert.AreEqual(0f, Demo.Gain(0f));
        }

        [Test]
        public void TheVolumeSliderSaysWhatWasPicked()
        {
            var panel = WorldUi.Panel("Test", null, new Vector2(400f, 200f), M3Theme.k_PanelDistance);
            try
            {
                var slider = VolumeSlider.Add(panel);
                Assert.IsFalse(slider.IsShown);
                var picked = -1f;
                slider.Picked += volume => picked = volume;
                slider.Show(true);
                slider.SetVolume(0.3f);
                var bar = slider.GetComponentInChildren<M3Slider>(true);
                Assert.AreEqual(0.3f, bar.Value, 1e-4f);
                foreach (var (at, volume) in new[] { (0.5f, 0.5f), (0.02f, 0f), (1f, 1f) })
                {
                    typeof(VolumeSlider).GetMethod("Pick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(slider, new object[] { at });
                    Assert.AreEqual(volume, picked);
                }
                Assert.AreEqual("volume_off", VolumeSlider.IconFor(0f));
            }
            finally
            {
                Object.DestroyImmediate(panel.gameObject);
            }
        }

        [Test]
        public void EveryPanelHasItsCirclesOverItsCorner()
        {
            var panel = WorldUi.Panel("Test", null, new Vector2(400f, 200f), M3Theme.k_PanelDistance);
            try
            {
                var badges = panel.GetComponentsInChildren<WindowBadge>();
                Assert.AreEqual(4, badges.Length);
                Assert.AreEqual(48f, ((RectTransform)badges[2].transform).anchoredPosition.x - ((RectTransform)badges[3].transform).anchoredPosition.x, 1e-3f, "the usual size next to the lock");
                Assert.IsTrue(badges[2].IsLock);
                Assert.AreEqual(48f, ((RectTransform)badges[0].transform).anchoredPosition.x - ((RectTransform)badges[2].transform).anchoredPosition.x, 1e-3f, "the lock left of the others");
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

        // Pulled by its top left corner, the opposite one stays, and the usual size puts it back exactly.
        [Test]
        public void ACornerMakesAWindowLarger()
        {
            var panel = WorldUi.Panel("Test", null, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            try
            {
                panel.SetPositionAndRotation(new Vector3(0.3f, 0.1f, 2f), Quaternion.Euler(0f, 9f, 0f));
                var before = panel.position;
                var corner = panel.GetComponent<PanelGrab>().Corner;
                Assert.IsTrue(WindowCorner.IsOn(corner.gameObject));
                var corners = new Vector3[4];
                panel.GetWorldCorners(corners);
                var (topLeft, bottomRight) = (corners[1], corners[3]);
                var outward = topLeft - bottomRight;
                // The hand is half a meter away, toward the corner.
                Vector3 Hand(float by) => (topLeft + by * outward).normalized * 0.5f;
                corner.Begin(Vector3.zero, Hand(0f));
                corner.Pull(Vector3.zero, Hand(0.01f), 1f);
                Assert.AreEqual(1f, panel.GetComponent<M3Canvas>().Larger, "a shaky pinch does nothing");
                foreach (var (by, larger) in new[] { (0.5f, 1.5f), (5f, WindowCorner.k_Largest), (-0.9f, WindowCorner.k_Smallest) })
                {
                    corner.Pull(Vector3.zero, Hand(by), 10f);
                    Assert.AreEqual(larger, panel.GetComponent<M3Canvas>().Larger, 1e-3f);
                    panel.GetWorldCorners(corners);
                    Assert.Less((corners[3] - bottomRight).magnitude, 1e-4f, "the other corner stays");
                    if (by == 0.5f)
                        Assert.Less((corners[1] - topLeft - by * outward).magnitude, 1e-3f, "and this one is where the hand is");
                }
                Assert.IsTrue(corner.LetGo());
                corner.Reset();
                Assert.Less((panel.position - before).magnitude, 1e-4f);
                Assert.AreEqual(1f, panel.GetComponent<M3Canvas>().Larger);
            }
            finally
            {
                Object.DestroyImmediate(panel.gameObject);
            }
        }

        [Test]
        public void LeavingFullScreenAfterRecenteringKeepsALockedWindowInItsSpot()
        {
            var before = new Pose(new Vector3(0.4f, 1.1f, 2f), Quaternion.Euler(0f, 10f, 0f));
            var then = new Pose(new Vector3(0.2f, 0f, 0.5f), Quaternion.Euler(0f, 30f, 0f));
            var now = new Pose(new Vector3(-1f, 0f, 0.7f), Quaternion.Euler(0f, -75f, 0f));
            var inSession = PanelGrab.InSession(before, then);
            Assert.AreEqual(before, DemoManager.AfterFull(before, inSession, false, true, now), "nothing has turned");
            Assert.IsNull(DemoManager.AfterFull(before, inSession, true, false, now), "a place of its own again");
            var back = DemoManager.AfterFull(before, inSession, true, true, now).Value;
            Assert.Less(Vector3.Distance(inSession.position, PanelGrab.InSession(back, now).position), 1e-4f);
            Assert.Greater(Vector3.Distance(before.position, back.position), 0.5f);
        }

        // Clearing out memory stops the picture, so not for every window that closes beside others.
        [Test]
        public void MemoryIsClearedAfterTheLastAppOrAFew()
        {
            Assert.IsTrue(DemoManager.ClearsNow(0, 1));
            Assert.IsFalse(DemoManager.ClearsNow(2, 1));
            Assert.IsTrue(DemoManager.ClearsNow(2, 4));
        }

        // The Editor's own garbage is counted now and then; the code's own would be there every time.
        [Test, Retry(3)]
        public void AskingForAWindowsSizeLeavesNoGarbage()
        {
            var panel = WorldUi.Panel("Test", null, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            try
            {
                WorldUi.Bar("Bar", panel, 80f);
                WindowBar.SizeWith(panel);
                Assert.That(() => { WindowBar.SizeWith(panel); }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
            }
            finally
            {
                Object.DestroyImmediate(panel.gameObject);
            }
        }
    }
}
