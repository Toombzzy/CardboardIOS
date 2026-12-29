using System.Collections.Generic;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class TwoHandModelsTests
    {
        const long k_Ms = 1_000_000;

        // A hand whose joints all sit around a point, in shares of the image, a tenth of it across.
        static HandSighting Hand(float x, float y, long timeNs = 0, float size = 0.1f)
        {
            var hand = new HandSighting { TimeNs = timeNs };
            for (var i = 0; i < hand.Joints.Length; i++)
                hand.Joints[i] = new Vector3(x, y, 0.9f);
            hand.Joints[0].y += size;
            hand.Joints[9].y -= size;
            return hand;
        }

        [Test]
        public void PointsTurnBackIntoTheCameraImage()
        {
            // The same corner of the camera image, its top left, however the phone is held.
            foreach (var (orientation, point) in new[]
                     { (1, new Vector2(0f, 1f)), (3, new Vector2(1f, 0f)), (6, new Vector2(1f, 1f)), (8, new Vector2(0f, 0f)) })
            {
                var place = HandSighting.ToCameraImage(point, orientation);
                Assert.AreEqual(0f, place.x, 1e-6f, $"across, {orientation}");
                Assert.AreEqual(0f, place.y, 1e-6f, $"down, {orientation}");
            }
        }

        [Test]
        public void OrientationFollowsTheScreen()
        {
            Assert.AreEqual(1, HandSighting.Orientation(Vector2.right, Vector2.down));
            Assert.AreEqual(3, HandSighting.Orientation(Vector2.left, Vector2.up));
            Assert.AreEqual(6, HandSighting.Orientation(Vector2.down, Vector2.left));
            Assert.AreEqual(8, HandSighting.Orientation(Vector2.up, Vector2.right));
        }

        [Test]
        public void AHiddenFingertipGivesNoGap()
        {
            var hand = Hand(0.5f, 0.5f);
            Assert.AreEqual(0f, hand.Gap(640, 480), 1e-4f);
            hand.Joints[HandGeometry.IndexTip].z = 0.1f;
            Assert.IsNaN(hand.Gap(640, 480));
        }

        [Test]
        public void ThePalmIsFoundBetweenImages()
        {
            var sightings = new HandSightings();
            sightings.Add(Hand(0.4f, 0.5f, 100 * k_Ms));
            sightings.Add(Hand(0.6f, 0.5f, 120 * k_Ms));
            Assert.IsTrue(sightings.TryPalmAt(110 * k_Ms, 100, 100, 50 * k_Ms, out var palm));
            Assert.AreEqual(50f, palm.x, 0.01f);
            Assert.IsFalse(sightings.TryPalmAt(130 * k_Ms, 100, 100, 50 * k_Ms, out _), "newer than any");
            Assert.IsFalse(sightings.TryPalmAt(90 * k_Ms, 100, 100, 50 * k_Ms, out _), "older than any");
            Assert.IsFalse(sightings.TryPalmAt(110 * k_Ms, 100, 100, 10 * k_Ms, out _), "too long between them");
        }

        [Test]
        public void TheFollowedHandIsPickedNotTheOther()
        {
            var hands = new List<HandSighting> { Hand(0.8f, 0.5f, 0, 0.2f), Hand(0.3f, 0.5f) };
            var region = new HandRegion { center = new Vector2(32f, 50f), size = 30f };
            Assert.AreSame(hands[1], HandSightings.Pick(hands, 100, 100, region));
            Assert.AreSame(hands[0], HandSightings.Pick(hands, 100, 100, null), "the nearest to the camera, with none followed");
            region.center = new Vector2(55f, 50f);
            region.size = 10f;
            Assert.IsNull(HandSightings.Pick(hands, 100, 100, region), "neither is where it was");
        }

        [Test]
        public void FingersFollowTheOtherModelAroundTheirOwnPalm()
        {
            var joints = new Vector3[HandGeometry.JointCount];
            var seen = new Vector3[HandGeometry.JointCount];
            var isSeen = new bool[HandGeometry.JointCount];
            for (var i = 0; i < joints.Length; i++)
            {
                joints[i] = new Vector3(0f, 0.01f * i, 0.4f);
                // The other model's hand sits elsewhere, which mustn't move this one.
                seen[i] = joints[i] + new Vector3(0.05f, 0f, 0f);
                isSeen[i] = true;
            }
            var before = (Vector3[])joints.Clone();
            HandTracker.BendFingers(joints, seen, isSeen, 0.5f, 0.5f);
            for (var i = 0; i < joints.Length; i++)
                Assert.That((joints[i] - before[i]).magnitude, Is.LessThan(1e-5f), $"joint {i}, bent alike");

            seen[HandGeometry.IndexTip].x += 0.04f;
            seen[HandGeometry.ThumbTip].x += 0.04f;
            isSeen[HandGeometry.ThumbTip] = false;
            seen[20].x += 3f;
            HandTracker.BendFingers(joints, seen, isSeen, 0.5f, 0.5f);
            Assert.AreEqual(0.02f, joints[HandGeometry.IndexTip].x - before[HandGeometry.IndexTip].x, 1e-5f, "halfway there");
            Assert.AreEqual(0f, joints[HandGeometry.ThumbTip].x, 1e-5f, "not seen");
            Assert.AreEqual(0f, joints[20].x, 1e-5f, "too far to be a finger");
            Assert.AreEqual(0f, joints[0].x, 1e-5f, "the palm stays");
        }

        [Test]
        public void SpeedIsTheLineThroughThePlaces()
        {
            var speed = new PalmSpeed();
            speed.Begin();
            speed.Add(new Vector3(0.10f, 0f, 0.4f), 0f);
            speed.Add(new Vector3(0.08f, 0f, 0.4f), -0.02f);
            Assert.IsFalse(speed.TryGet(out _), "too few");
            speed.Add(new Vector3(0.06f, 0f, 0.4f), -0.04f);
            Assert.IsTrue(speed.TryGet(out var found));
            Assert.AreEqual(1f, found.x, 1e-3f);
            Assert.AreEqual(0f, found.z, 1e-3f);
        }

        [Test]
        public void ACorrectionStartsFromWhatWasShownAndFades()
        {
            var easing = new StepEasing();
            var shown = new Vector3[HandGeometry.JointCount];
            var corrected = new Vector3[HandGeometry.JointCount];
            for (var i = 0; i < corrected.Length; i++)
                corrected[i] = new Vector3(0.02f, 0f, 0f);
            easing.Correct(shown, corrected);
            Assert.AreEqual(0f, easing.Apply(3, corrected[3]).x, 1e-6f);
            easing.Fade(0.2f, 0f);
            Assert.AreEqual(0.02f, easing.Apply(3, corrected[3]).x, 1e-3f);

            // A hand found somewhere else isn't slid there.
            for (var i = 0; i < corrected.Length; i++)
                corrected[i] = new Vector3(0.5f, 0f, 0f);
            easing.Correct(shown, corrected);
            Assert.AreEqual(0.5f, easing.Apply(3, corrected[3]).x, 1e-6f);
        }

        [Test]
        public void TheVoteWaitsOnlyBrieflyAndOnlyWhenItKnows()
        {
            var vote = new PinchVote();
            Assert.IsFalse(vote.HoldsOff(0f), "nothing seen");
            vote.Add(1.8f, 1f, 10f);
            Assert.IsTrue(vote.HoldsOff(1f));
            Assert.IsFalse(vote.HoldsOff(1.01f + PinchVote.k_MaxHoldOffSeconds));
            vote.Add(0.2f, 1f, 10f);
            Assert.IsFalse(vote.HoldsOff(2f), "it agrees");
            Assert.IsTrue(vote.Closed(2f, 0.55f));
            Assert.IsTrue(vote.HoldsOn(3f, 0.55f));
            Assert.IsFalse(vote.HoldsOn(3.01f + PinchVote.k_MaxHoldOnSeconds, 0.55f));
            Assert.IsFalse(vote.Closed(11f, 0.55f), "too old");
            vote.Add(float.NaN, 1f, 20f);
            Assert.IsFalse(vote.Closed(12f, 0.55f));
            Assert.IsFalse(vote.Open(12f, 1f));
        }

        [Test]
        public void ItEndsAPinchAloneOnlyAfterSeveralImages()
        {
            var vote = new PinchVote();
            for (var i = 0; i < PinchVote.k_AloneResults; i++)
            {
                Assert.IsFalse(vote.EndsAlone(0f));
                vote.Add(1.5f, 1f, 1f);
            }
            Assert.IsTrue(vote.EndsAlone(0f));
        }

        [Test]
        public void AHandAppleStillSeesIsKeptLonger()
        {
            var grace = new HandGrace();
            grace.Hit();
            grace.Miss(1f, true);
            Assert.AreEqual(HandGrace.Next.Search, grace.Miss(1.1f + HandGrace.k_Seconds, true));
            Assert.AreEqual(HandGrace.Next.Lost, grace.Miss(1.2f + HandGrace.k_Seconds), "gone from both");
            grace.Hit();
            grace.Miss(1f, true);
            Assert.AreEqual(HandGrace.Next.Lost, grace.Miss(1.1f + HandGrace.k_BackedSeconds, true));
        }
    }
}
