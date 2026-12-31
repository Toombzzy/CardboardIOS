using System.Collections.Generic;
using CardboardXR.Stereo;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.YouTube.Tests
{
    public class YouTubeTests
    {
        static readonly Vector2 k_Screen = new(0.1457f, 0.067f);

        [Test]
        public void TheScreensPlaceIsReadAndGoesBackTheSame()
        {
            var how = "a pinch|1.5,0.25,-2,0.5,0.2,60";
            var at = new float[6];
            YouTubeDemo.TryReadScreenPlace(ref how, at, out var placed);
            Assert.IsTrue(placed);
            Assert.AreEqual("a pinch", how);
            var world = YouTubeDemo.ScreenToWorld(at);
            Assert.AreEqual(2f, world.position.z, 1e-5f);
            var back = new float[6];
            YouTubeDemo.ScreenToPage(world, at[5], back);
            for (var i = 0; i < at.Length; i++)
                Assert.AreEqual(at[i], back[i], 1e-4f);

            how = "the Center button";
            YouTubeDemo.TryReadScreenPlace(ref how, at, out placed);
            Assert.IsFalse(placed);
        }

        [Test]
        public void EachFlickIsOneShort()
        {
            var head = new GameObject("Head").transform;
            try
            {
                var flick = new ShortsFlick();
                int Flick(Vector3 way, float at)
                {
                    var sum = 0;
                    flick.Begin(Vector3.zero, at);
                    for (var i = 1; i <= 12; i++)
                        sum += flick.Move(way * i / 12f, head, at + i / 60f);
                    flick.End();
                    return sum;
                }
                Assert.AreEqual(1, Flick(Vector3.up * 0.15f, 10f), "up is the next one, and only one");
                Assert.AreEqual(0, Flick(Vector3.up * 0.1f, 10.4f), "the same flick, seen as two pinches");
                Assert.AreEqual(-1, Flick(Vector3.down * 0.08f, 12f));
                Assert.AreEqual(0, Flick(Vector3.up * 0.02f, 14f), "only a pinch");
                Assert.AreEqual(0, Flick(new Vector3(0.1f, 0.05f, 0f), 16f), "aside");
                Assert.AreEqual(1, Flick(new Vector3(0.02f, 0.06f, 0f), 18f));
            }
            finally
            {
                Object.DestroyImmediate(head.gameObject);
            }
        }

        [Test]
        public void OnlyAVideoThatGoesAroundStopsTheOthers()
        {
            Assert.IsFalse(YouTubeDemo.IsRound(0f), "flat");
            for (var view = 1f; view <= 5f; view++)
                Assert.IsTrue(YouTubeDemo.IsRound(view));
            Assert.IsFalse(YouTubeDemo.IsRound(6f), "3D on a flat screen");
        }

        [Test]
        public void ThePageGetsTheHeadInItsOwnAxes()
        {
            var place = new float[4];
            // Facing right.
            YouTubeDemo.ToPage(new Vector3(1f, 1.6f, 2f), Vector3.right, place);
            Assert.AreEqual(new[] { 1f, 1.6f, -2f }, new[] { place[0], place[1], place[2] });
            Assert.AreEqual(-Mathf.PI / 2f, place[3], 1e-5f);
        }

        // eyes.txt traces each point of the screen by this rule; it must see what Unity's own lens
        // correction shows there.
        [TestCase(Eye.Left)]
        [TestCase(Eye.Right)]
        public void ThePlayersLensesMatchUnitys(Eye eye)
        {
            var viewer = ViewerParams.CardboardV1;
            var set = YouTubeSettings.For(viewer, k_Screen, false);
            var lens = new LensDistortion(viewer, k_Screen.x, k_Screen.y);
            var side = eye == Eye.Left ? -1f : 1f;
            foreach (var at in new[] { new Vector2(0.2f, 0.4f), new Vector2(0.3f, 0.7f), new Vector2(0.27f, 0.2f) })
            {
                var screen = eye == Eye.Left ? at : new Vector2(1f - at.x, at.y);
                var tangent = (Vector2.Scale(screen, new Vector2(set.width, set.tall)) -
                               new Vector2((set.width + side * set.spacing) / 2f, set.height)) / set.lens;
                var r2 = tangent.sqrMagnitude;
                var bend = 1f;
                var power = 1f;
                foreach (var k in set.k)
                {
                    power *= r2;
                    bend += k * power;
                }
                tangent *= bend;
                var low = -new Vector2(eye == Eye.Left ? set.fov[0] : set.fov[1], set.fov[2]);
                var high = new Vector2(eye == Eye.Left ? set.fov[1] : set.fov[0], set.fov[3]);
                var expected = lens.ScreenUvToTextureUv(screen, eye);
                Assert.AreEqual(expected.x, (tangent.x - low.x) / (high.x - low.x), 1e-3f);
                Assert.AreEqual(expected.y, (tangent.y - low.y) / (high.y - low.y), 1e-3f);
            }
        }

        [Test]
        public void SettingsAreValidForAScript()
        {
            var json = JsonUtility.ToJson(YouTubeSettings.For(ViewerParams.CardboardV1, k_Screen, true));
            StringAssert.Contains("\"stereo\":false", json);
            StringAssert.Contains("\"grade\":[", json);
            StringAssert.DoesNotContain("NaN", json);
            StringAssert.DoesNotContain("Infinity", json);
        }

        [Test]
        public void ThePageSaysWhenItsScreenMoves()
        {
            Assert.IsTrue(YouTubeDemo.TryReadScreenNote("screen:move:a pinch held 0.4 s, by 12 deg, size 60 to 72", out var what, out var how));
            Assert.AreEqual(StabilityEvent.ScreenMoved, what);
            Assert.AreEqual("a pinch held 0.4 s, by 12 deg, size 60 to 72", how);
            Assert.IsTrue(YouTubeDemo.TryReadScreenNote("screen:center:a controller", out what, out _));
            Assert.AreEqual(StabilityEvent.Recentered, what);
            Assert.IsFalse(YouTubeDemo.TryReadScreenNote("One player for both eyes didn't work: why", out _, out _));
            Assert.IsFalse(YouTubeDemo.TryReadScreenNote("", out _, out _));
        }

        [Test]
        public void TheClockHasHoursOnlyWhenItNeedsThem()
        {
            Assert.AreEqual("0:07", YouTubeDemo.Clock(7.9f));
            Assert.AreEqual("12:05", YouTubeDemo.Clock(725f));
            Assert.AreEqual("1:01:01", YouTubeDemo.Clock(3661f));
        }

        [Test]
        public void SearchesAreSafeInAnAddress()
        {
            Assert.AreEqual("https://m.youtube.com/results?search_query=cats%20%26%20dogs%3F", YouTubeDemo.SearchAddress("cats & dogs?"));
        }

        [Test]
        public void TheVolumeNoteIsTheSameInEveryLanguage()
        {
            Assert.AreEqual("Volume:0.65:0.100:-0.050:0.400", YouTubeDemo.VolumeNote(0.65f, new Vector3(0.1f, -0.05f, 0.4f)));
        }

        [Test]
        public void RecentVideosAreNewestFirstAndOnceEach()
        {
            var videos = new List<YouTubeDemo.Video>();
            for (var i = 0; i < YouTubeDemo.k_MaxRecents + 2; i++)
                YouTubeDemo.Remember(videos, $"v{i}", "");
            YouTubeDemo.Remember(videos, "v4", "Again");
            Assert.AreEqual(YouTubeDemo.k_MaxRecents, videos.Count);
            Assert.AreEqual("v4", videos[0].Id);
            Assert.AreEqual(1, videos.FindAll(v => v.Id == "v4").Count);
        }

        [Test]
        public void LookingAtTheSiteGivesThePlaceFromItsTopLeft()
        {
            var picture = new GameObject("Site", typeof(RectTransform));
            try
            {
                var rect = (RectTransform)picture.transform;
                rect.sizeDelta = new Vector2(2f, 1f);
                rect.position = new Vector3(0f, 0f, 2f);
                Assert.IsTrue(SiteScreen.TryPoint(rect, new Ray(new Vector3(-0.5f, 0.25f, 0f), Vector3.forward), out var at));
                Assert.AreEqual(0.25f, at.x, 1e-4f);
                Assert.AreEqual(0.25f, at.y, 1e-4f);
                Assert.IsFalse(SiteScreen.TryPoint(rect, new Ray(new Vector3(0f, 0.6f, 0f), Vector3.forward), out _), "above it");
                Assert.IsFalse(SiteScreen.TryPoint(rect, new Ray(Vector3.zero, Vector3.back), out _), "behind");
            }
            finally
            {
                Object.DestroyImmediate(picture);
            }
        }

        [Test]
        public void TheKeyboardTypesAndSearches()
        {
            var parent = new GameObject("Keyboard", typeof(RectTransform));
            try
            {
                var spoken = 0;
                var keyboard = new SearchKeyboard((RectTransform)parent.transform, 214f, () => spoken++);
                string searched = null;
                keyboard.Submitted += text => searched = text;
                keyboard.Submit();
                Assert.IsNull(searched, "nothing typed");

                foreach (var key in new[] { "Key c", "Key a", "Key t", "Key s", "Backspace", "Space" })
                    parent.transform.Find(key).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual("cat ", keyboard.Text);
                parent.transform.Find("Search").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual("cat", searched);
                parent.transform.Find("Speak").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual(1, spoken);

                keyboard.Text = new string('a', 200);
                Assert.AreEqual(SearchKeyboard.k_MaxLength, keyboard.Text.Length);
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }
    }
}
