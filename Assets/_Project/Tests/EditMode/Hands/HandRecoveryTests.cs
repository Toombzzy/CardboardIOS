using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class HandRecoveryTests
    {
        const long k_FrameNs = 33_000_000;
        static readonly HandRegion k_Region = new() { center = new Vector2(320f, 240f), size = 200f };

        [Test]
        public void RegionMovesOnWithTheHand()
        {
            var motion = new HandMotion();
            Assert.AreEqual(320f, motion.Predict(k_Region, k_FrameNs).center.x, "no speed yet");
            motion.Add(new Vector2(300f, 240f), k_FrameNs);
            motion.Add(new Vector2(320f, 240f), 2 * k_FrameNs);
            Assert.AreEqual(340f, motion.Predict(k_Region, 3 * k_FrameNs).center.x, 0.1f);
            Assert.AreEqual(240f, motion.Predict(k_Region, 3 * k_FrameNs).center.y, 0.1f);
        }

        [Test]
        public void RegionNeverMovesPastItsMargin()
        {
            var motion = new HandMotion();
            motion.Add(new Vector2(0f, 240f), k_FrameNs);
            motion.Add(new Vector2(320f, 240f), 2 * k_FrameNs);
            Assert.AreEqual(320f + 200f * HandMotion.k_MaxShift, motion.Predict(k_Region, 3 * k_FrameNs).center.x, 0.1f);
        }

        [Test]
        public void AHandFoundWhereOneWasLostIsThatOne()
        {
            var recovery = new HandRecovery();
            Assert.IsFalse(recovery.IsBack(k_Region, 0f), "none was lost");
            recovery.Seen(k_Region, 1f);
            var moved = k_Region;
            moved.center.x += 120f;
            moved.size = 150f;
            Assert.IsTrue(recovery.IsBack(moved, 1.8f));
            Assert.IsFalse(recovery.IsBack(moved, 1.1f + HandRecovery.k_Seconds), "too long ago");
            moved.center.x += 200f;
            Assert.IsFalse(recovery.IsBack(moved, 1.8f), "elsewhere");
            moved.center = k_Region.center;
            moved.size = 60f;
            Assert.IsFalse(recovery.IsBack(moved, 1.8f), "someone else's, farther off");
        }

        [Test]
        public void TheCamerasPlaceIsHeldOnlyWhileItStillKnowsWhichWayItsTurned()
        {
            Assert.IsTrue(ArPoseSource.StillTurns(UnityEngine.XR.ARSubsystems.NotTrackingReason.InsufficientLight));
            Assert.IsTrue(ArPoseSource.StillTurns(UnityEngine.XR.ARSubsystems.NotTrackingReason.InsufficientFeatures));
            Assert.IsFalse(ArPoseSource.StillTurns(UnityEngine.XR.ARSubsystems.NotTrackingReason.Initializing));
            Assert.IsFalse(ArPoseSource.StillTurns(UnityEngine.XR.ARSubsystems.NotTrackingReason.Relocalizing));
        }

        [Test]
        public void ALongGapGivesNoSpeed()
        {
            var motion = new HandMotion();
            motion.Add(new Vector2(300f, 240f), k_FrameNs);
            motion.Add(new Vector2(320f, 240f), 2 * k_FrameNs + HandMotion.k_MaxGapNs);
            Assert.AreEqual(320f, motion.Predict(k_Region, 3 * k_FrameNs + HandMotion.k_MaxGapNs).center.x);
        }

        [Test]
        public void SearchesAlternateBetweenTheLastPlaceAndTheWholeImage()
        {
            var whole = Letterbox.Fit(640, 480, 192);
            var recovery = new HandRecovery();
            Assert.AreEqual(whole.scale, recovery.NextSearch(0f, 640, 480, 192).scale, "nothing lost yet");

            // Out through the right edge.
            recovery.Seen(new HandRegion { center = new Vector2(620f, 240f), size = 150f }, 1f);
            var near = recovery.NextSearch(1.1f, 640, 480, 192);
            Assert.Greater(near.scale, whole.scale, "closer");
            var topLeft = near.ToImage(Vector2.zero);
            var bottomRight = near.ToImage(Vector2.one);
            Assert.AreEqual(640f, bottomRight.x, 0.01f);
            Assert.AreEqual(270f, bottomRight.x - topLeft.x, 0.01f);
            Assert.AreEqual(240f, (topLeft.y + bottomRight.y) / 2f, 0.01f);

            Assert.AreEqual(whole.scale, recovery.NextSearch(1.2f, 640, 480, 192).scale);
            Assert.AreEqual(near.scale, recovery.NextSearch(1.3f, 640, 480, 192).scale);
            Assert.IsFalse(recovery.IsActive(1.1f + HandRecovery.k_Seconds));
            Assert.AreEqual(whole.scale, recovery.NextSearch(1.1f + HandRecovery.k_Seconds, 640, 480, 192).scale);
        }

        [Test]
        public void TheImageStartsAPinchTheShapeMisses()
        {
            var pinch = new ImagePinch();
            Assert.IsFalse(pinch.TryStart(0.23f, 0.55f, true, false), "one result can be a glitch");
            Assert.IsTrue(pinch.TryStart(0.23f, 0.55f, true, false));
            // The shape goes on reading open; the image holds it.
            Assert.IsTrue(pinch.StillHolds(0.4f, 0.55f, false));
            Assert.IsFalse(pinch.StillHolds(1.5f, 0.55f, false), "the image opened too");
        }

        [Test]
        public void TheShapeTakesOverOnceItAgrees()
        {
            var pinch = new ImagePinch();
            pinch.TryStart(0.23f, 0.55f, true, false);
            pinch.TryStart(0.23f, 0.55f, true, false);
            Assert.IsFalse(pinch.StillHolds(0.23f, 0.55f, true));
            Assert.IsFalse(pinch.StillHolds(0.23f, 0.55f, false));
        }

        [TestCase(0.23f, false, false)]
        [TestCase(0.23f, true, true)]
        [TestCase(0.5f, true, false)]
        public void AnUnclearImageStartsNothing(float gap, bool canStart, bool shapeOpen)
        {
            var pinch = new ImagePinch();
            for (var i = 0; i < 5; i++)
                Assert.IsFalse(pinch.TryStart(gap, 0.55f, canStart, shapeOpen));
        }

        [Test]
        public void TheWarningPointsTheWayOut()
        {
            var hand = new[] { new Vector2(320f, 240f), new Vector2(330f, 250f) };
            Assert.AreEqual(0f, HandEdge.Nearest(hand, 640, 480, out _));
            hand[1] = new Vector2(330f, 475f);
            Assert.AreEqual(1f, HandEdge.Nearest(hand, 640, 480, out var way));
            Assert.AreEqual(new Vector2(0f, 1f), way);
            hand[1] = new Vector2(38f, 240f);
            Assert.AreEqual(0.5f, HandEdge.Nearest(hand, 640, 480, out way), 0.02f);
            Assert.AreEqual(Vector2.left, way);
        }
    }
}
