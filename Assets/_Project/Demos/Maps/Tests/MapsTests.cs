using CardboardXR.Demos.Crunchyroll;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Maps.Tests
{
    public class MapsTests
    {
        [Test]
        public void OnlyTwoQuickPinchesOnAPlaceGoThere()
        {
            var pinches = new DoublePinch();
            var place = new Vector2(0.4f, 0.6f);
            Assert.IsFalse(pinches.Add(0f, place), "one");
            Assert.IsTrue(pinches.Add(0.5f, place + new Vector2(0.03f, 0f)), "two");
            Assert.IsFalse(pinches.Add(0.9f, place), "a third starts over");
            Assert.IsFalse(pinches.Add(2.5f, place), "too late");
            Assert.IsFalse(pinches.Add(2.9f, place + new Vector2(0.3f, 0f)), "somewhere else");
            Assert.IsFalse(new DoublePinch().Add(0.1f, Vector2.zero), "the first one ever");
            pinches.Forget();
            Assert.IsFalse(pinches.Add(3f, place + new Vector2(0.3f, 0f)), "pulled the map in between");
        }

        [Test]
        public void EveryRefusalSaysWhatToDo()
        {
            const string address = "https://com.example.app";
            StringAssert.Contains(address + "/*", MapsTrouble.Explain("RefererNotAllowedMapError", address));
            StringAssert.Contains("Billing", MapsTrouble.Explain("BillingNotEnabledMapError", address));
            StringAssert.Contains("NewMapError", MapsTrouble.Explain("NewMapError", address), "one nobody thought of");
            Assert.AreEqual(MapsTrouble.Explain("", address), MapsTrouble.Explain(null, address));
        }

        [Test]
        public void OnlyAKeyIsTakenForOne()
        {
            var key = "AIza" + new string('x', 33) + "-_";
            Assert.AreEqual(key, MapsKey.From($"\uFEFF {key}\r\n"));
            foreach (var text in new[] { null, "", "https://console.cloud.google.com/", key + "';alert(1)//", key + "\n" + key })
                Assert.AreEqual("", MapsKey.From(text));
        }

        [Test]
        public void TheWayTheHeadFacesIsFromNorthAndUp()
        {
            foreach (var (yaw, pitch, roll) in new[] { (0f, 0f, 0f), (90f, 20f, 0f), (-135f, -45f, 30f), (10f, 80f, -20f) })
            {
                var facing = StreetPlace.Facing(Quaternion.Euler(-pitch, yaw, roll));
                Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, facing.x), 0.01f);
                Assert.AreEqual(pitch, facing.y, 0.01f);
            }
        }

        // An eye like a camera with its own tilt, on half a screen.
        static Vector2 Screen(Vector3 direction, Quaternion head)
        {
            var seen = Quaternion.Inverse(head) * direction;
            return new Vector2(0.25f + 0.2f * seen.x / seen.z, 0.5f - 0.4f * seen.y / seen.z);
        }

        [Test]
        public void TheStreetStaysStillWhileTheHeadTurnsAndTilts()
        {
            var half = StreetPlace.HalfWidth(0.7f);
            // What's drawn is a little behind the head.
            var drawn = new Vector2(30f, -5f);
            var head = Quaternion.Euler(-2f, 41f, 12f);
            var (picture, screen, map) = (new Vector2[4], new Vector2[4], new float[9]);
            for (var i = 0; i < 4; i++)
            {
                Assert.IsTrue(StreetPlace.TryOnPicture(head * StreetPlace.Fit(i), drawn, half, out picture[i]));
                screen[i] = Screen(head * StreetPlace.Fit(i), head);
            }
            Assert.IsTrue(StreetPlace.TryMap(picture, screen, map));
            // Anything else in the street is where the eye would see it too.
            foreach (var (yaw, pitch) in new[] { (30f, -5f), (41f, 2f), (20f, -20f), (55f, 15f) })
            {
                var direction = StreetPlace.Rotation(new Vector2(yaw, pitch)) * Vector3.forward;
                Assert.IsTrue(StreetPlace.TryOnPicture(direction, drawn, half, out var at));
                Assert.Less(Vector2.Distance(Screen(direction, head), SheetPlace.At(map, at)), 1e-3f, $"{yaw}, {pitch}");
            }
            Assert.IsTrue(StreetPlace.TryOnPicture(StreetPlace.Rotation(drawn) * Vector3.forward, drawn, half, out var middle));
            Assert.Less(Vector2.Distance(new Vector2(0.5f, 0.5f), middle), 1e-4f);
        }

        [Test]
        public void ThePictureIsWiderThanTheViewAndNeverShownBehind()
        {
            Assert.AreEqual(1f, StreetPlace.HalfWidth(1f), 1e-5f, "90 degrees across at zoom 1");
            Assert.Greater(2f * Mathf.Atan(StreetPlace.HalfWidth(0.7f)) * Mathf.Rad2Deg, 100f);
            Assert.IsFalse(StreetPlace.TryOnPicture(Vector3.back, Vector2.zero, 1f, out _));
        }

        [Test]
        public void ASlowConnectionIsNotStartedOver()
        {
            Assert.Less(MapsTrouble.Patience(0, 0), MapsTrouble.Patience(1, MapsTrouble.k_Page), "longer each time");
            Assert.Greater(MapsTrouble.Patience(0, MapsTrouble.k_Program), 30f, "Google's program is in, and would have to come again");
            Assert.AreNotEqual(MapsTrouble.Progress(0), MapsTrouble.Progress(MapsTrouble.k_Page));
            StringAssert.Contains("mapsOpen", MapsWarmth.Page(), "the page is where the app looks for it");
        }
    }
}
