using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Stereo.Tests
{
    public class PanelPlaceTests
    {
        const float k_Frame = 1f / 60f;
        static readonly Vector3 k_Head = new(0f, 1.6f, 0f);

        static PanelPlace InFront()
        {
            var place = new PanelPlace();
            place.Put(k_Head, k_Head + new Vector3(0f, -0.2f, 1.25f), 0f);
            return place;
        }

        static void AssertNear(Vector3 expected, Vector3 actual, float within) =>
            Assert.Less(Vector3.Distance(expected, actual), within, $"expected {expected}, got {actual}");

        [Test]
        public void SpinningAroundLeavesItWhereItIs()
        {
            var place = InFront();
            var before = place.Point;
            // A full turn in 4 s, the eyes 10 cm in front of the neck.
            for (var t = 0f; t < 4f; t += k_Frame)
            {
                var yaw = t * 90f;
                var head = k_Head + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.1f) - new Vector3(0f, 0f, 0.1f);
                Assert.IsFalse(place.Walk(head, yaw, k_Frame));
            }
            AssertNear(before, place.Point, 1e-4f);
            Assert.AreEqual(0f, place.Facing);
        }

        [Test]
        public void LeaningLeavesItWhereItIs()
        {
            var place = InFront();
            var before = place.Point;
            for (var t = 0f; t < 3f; t += k_Frame)
                place.Walk(k_Head + new Vector3(0.4f * Mathf.Sin(t * 2f), 0f, 0f), 0f, k_Frame);
            AssertNear(before, place.Point, 1e-4f);
        }

        [Test]
        public void WalkingBringsItAlongInFrontThenItStaysAgain()
        {
            var place = InFront();
            var head = k_Head;
            // Turned right and walked 2 m that way.
            for (var t = 0f; t < 2f; t += k_Frame)
            {
                head += new Vector3(k_Frame, 0f, 0f);
                place.Walk(head, 90f, k_Frame);
            }
            Assert.IsTrue(place.IsWalking);
            // Stopped, and looking around at once: it settles where the walk was heading.
            for (var t = 0f; t < 4f; t += k_Frame)
                place.Walk(head, t < 0.3f ? 90f : 200f, k_Frame);
            Assert.IsFalse(place.IsWalking);
            AssertNear(head + new Vector3(1.25f, -0.2f, 0f), place.Point, 0.06f);
            Assert.AreEqual(90f, place.Facing, 1.5f);
        }

        [Test]
        public void APinchCarriesItWithTheHandAndLeavesItThere()
        {
            var place = InFront();
            var hand = new Vector3(0f, -0.1f, 0.4f);
            place.Grab(k_Head, hand);
            // A wobble isn't a move.
            place.Carry(k_Head, hand + new Vector3(0.01f, 0f, 0f), k_Frame);
            Assert.IsFalse(place.IsCarried);
            for (var i = 0; i <= 60; i++)
                place.Carry(k_Head, Quaternion.Euler(0f, 30f * i / 60f, 0f) * hand, k_Frame);
            for (var i = 0; i < 60; i++)
                place.Carry(k_Head, Quaternion.Euler(0f, 30f, 0f) * hand, k_Frame);
            place.LetGo(k_Head);
            // Less what it took to start.
            Assert.That(place.Facing, Is.InRange(26f, 30f));
            AssertNear(k_Head + Quaternion.Euler(0f, place.Facing, 0f) * new Vector3(0f, -0.2f, 1.25f), place.Point, 0.01f);
            var left = place.Point;
            for (var i = 0; i < 60; i++)
                place.Walk(k_Head, 180f, k_Frame);
            AssertNear(left, place.Point, 1e-4f);
        }

        [Test]
        public void PullingTheHandInBringsItCloser()
        {
            var place = InFront();
            place.Grab(k_Head, new Vector3(0f, -0.1f, 0.5f));
            for (var i = 0; i <= 90; i++)
                place.Carry(k_Head, new Vector3(0f, -0.06f, Mathf.Lerp(0.5f, 0.3f, i / 60f)), k_Frame);
            Assert.That(place.Point.z, Is.InRange(0.7f, 0.85f));
        }

        // An arm raised from the hip swings out from the head as it comes up: only a hand held farther out pushes the window away.
        [Test]
        public void RaisingTheHandDoesntPushItAway()
        {
            var place = InFront();
            var far = Vector3.ProjectOnPlane(place.Point - k_Head, Vector3.up).magnitude;
            place.Grab(k_Head, new Vector3(0f, -0.3f, 0.35f));
            for (var i = 0; i <= 120; i++)
                place.Carry(k_Head, Vector3.Lerp(new Vector3(0f, -0.3f, 0.35f), new Vector3(0f, 0.02f, 0.55f), i / 60f), k_Frame);
            Assert.AreEqual(far, Vector3.ProjectOnPlane(place.Point - k_Head, Vector3.up).magnitude, 0.06f);
            Assert.Greater(place.Point.y, k_Head.y);
            Assert.Greater(PanelPlace.Reach(new Vector3(0f, 0f, 0.3f), new Vector3(0f, 0f, 0.5f)), 1.6f);
        }

        [Test]
        public void TheArrowsChangeOnlyTheHeight()
        {
            var at = new Vector3(0.4f, 1.2f, 1.5f);
            Assert.Less(Vector3.Distance(new Vector3(0.4f, 1.3f, 1.5f), PanelGrab.Raised(at, 0.1f, 1.6f)), 1e-4f);
            Assert.AreEqual(1.6f + PanelPlace.k_MaxHeight, PanelGrab.Raised(at, 9f, 1.6f).y, 1e-4f);
            Assert.AreEqual(4f, PanelGrab.Raised(new Vector3(0f, 4f, 1f), 0.1f, 1.6f).y, "one that's beyond already stays");
            var window = WorldUi.Panel("Window", null, WorldUi.WindowSize, 1.5f);
            try
            {
                var lift = window.GetComponent<PanelGrab>().Lift;
                var (up, down) = (window.Find("Up and Down/Move Up").gameObject, window.Find("Up and Down/Move Down").gameObject);
                Assert.AreEqual(1, WindowLift.WayOf(up));
                Assert.AreEqual(-1, WindowLift.WayOf(down));
                Assert.AreEqual(0, WindowLift.WayOf(window.gameObject));
                // A short pinch is one step, however short.
                lift.Begin(1);
                var moved = lift.Pull(k_Frame) + lift.Pull(k_Frame);
                moved += lift.LetGo();
                Assert.AreEqual(WindowLift.k_Step, moved, 1e-4f);
                Assert.IsFalse(lift.IsHeld);
                // Held for a second it goes a good way down.
                lift.Begin(-1);
                moved = 0f;
                for (var i = 0; i < 60; i++)
                    moved += lift.Pull(k_Frame);
                moved += lift.LetGo();
                Assert.That(moved, Is.InRange(-0.35f, -0.2f));
            }
            finally
            {
                Object.DestroyImmediate(window.gameObject);
            }
        }

        [Test]
        public void TheDotStaysAsFarAsTheWindowJustPastItsEdge()
        {
            var window = WorldUi.Panel("Window", null, WorldUi.WindowSize, 1.5f);
            try
            {
                window.SetPositionAndRotation(new Vector3(0f, 0f, 1.5f), Quaternion.identity);
                var half = window.rect.width * window.lossyScale.x / 2f;
                Ray At(float x) => new(Vector3.zero, new Vector3(x, 0f, 1.5f));
                Assert.IsTrue(CardboardXR.Interaction.GazePointer.TryBeside(At(half * 1.2f), window, out var distance));
                Assert.AreEqual(new Vector3(half * 1.2f, 0f, 1.5f).magnitude, distance, 1e-3f);
                Assert.IsFalse(CardboardXR.Interaction.GazePointer.TryBeside(At(half * 2f), window, out _));
                Assert.IsFalse(CardboardXR.Interaction.GazePointer.TryBeside(new Ray(Vector3.zero, Vector3.back), window, out _));
            }
            finally
            {
                Object.DestroyImmediate(window.gameObject);
            }
        }

        [Test]
        public void RecenteringPutsItInFrontTheSameWayAgain()
        {
            var asPlaced = new Pose(new Vector3(-0.6f, 1.8f, 1.3f), Quaternion.Euler(-8f, -25f, 0f));
            var fromHead = PanelGrab.FromHead(asPlaced, k_Head, 0f);
            // The head is somewhere else now, a little off straight ahead.
            var head = new Vector3(0.02f, 1.2f, 0f);
            var again = PanelGrab.ToWorld(fromHead, head, 90f);
            AssertNear(head + new Vector3(1.3f, 0.2f, 0.6f), again.position, 1e-4f);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.Euler(0f, 90f, 0f) * asPlaced.rotation, again.rotation), 0.1f);
        }

        [Test]
        public void ButtonsAndSlidersAreNotForCarrying()
        {
            var panel = new GameObject("Panel", typeof(RectTransform));
            try
            {
                GameObject Child(string name, params System.Type[] with)
                {
                    var child = new GameObject(name, with);
                    child.transform.SetParent(panel.transform, false);
                    return child;
                }
                Assert.IsTrue(PanelGrab.IsEmptyPart(panel, panel.transform));
                Assert.IsTrue(PanelGrab.IsEmptyPart(Child("Text", typeof(RectTransform)), panel.transform));
                Assert.IsFalse(PanelGrab.IsEmptyPart(Child("Button", typeof(Image), typeof(Button)), panel.transform));
                Assert.IsFalse(PanelGrab.IsEmptyPart(Child("Cube", typeof(PlacedObject)), panel.transform));
                Assert.IsFalse(PanelGrab.IsEmptyPart(null, panel.transform));
                Assert.IsFalse(PanelGrab.IsEmptyPart(panel, Child("Other").transform));
            }
            finally
            {
                Object.DestroyImmediate(panel);
            }
        }

        [Test]
        public void AWindowOnlyOpensWhereItWasLeftIfItFacesTheUserThere()
        {
            var head = new Vector3(1f, 0f, 1f);
            Pose At(Vector3 from, float turned) => new(head + from, Quaternion.Euler(0f, turned, 0f));
            Assert.IsTrue(PanelGrab.FacesUser(At(new Vector3(0f, 0.2f, 1.6f), 0f), head, 10f));
            Assert.IsFalse(PanelGrab.FacesUser(At(new Vector3(0f, 0f, 1.6f), 40f), head, 0f), "crooked");
            Assert.IsFalse(PanelGrab.FacesUser(At(new Vector3(0f, 0f, 1.6f), 0f), head, 180f), "behind them");
            Assert.IsFalse(PanelGrab.FacesUser(At(new Vector3(0f, 0f, 6f), 0f), head, 0f), "across the house");
        }
    }
}
