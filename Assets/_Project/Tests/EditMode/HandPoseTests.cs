using System.Linq;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class HandPoseTests
    {
        const int k_OpenPalm = 1;
        const int k_OpenPinch = 2;
        const int k_ClosedPinch = 3;
        const int k_Thumb = 4;

        // A hand from the photos as it might be in the camera's image, in pixels.
        static Vector2[] Hand(int pose, float degrees = 0f, bool mirrored = false, float size = 60f)
        {
            var values = HandPoseWeights.Hands[pose];
            var turn = Quaternion.Euler(0f, 0f, degrees);
            return Enumerable.Range(0, HandGeometry.JointCount)
                .Select(i => (Vector2)(turn * new Vector2(mirrored ? -values[i * 2] : values[i * 2], values[i * 2 + 1])) * size + new Vector2(320f, 240f))
                .ToArray();
        }

        [Test]
        public void ItSaysWhatItDidInTraining()
        {
            var read = new HandPose();
            for (var pose = 0; pose < HandPoseWeights.Hands.Length; pose++)
            {
                read.Read(Hand(pose));
                for (var i = 0; i < HandPoseWeights.Poses[pose].Length; i++)
                    Assert.AreEqual(HandPoseWeights.Poses[pose][i], read.Chance(i), 0.01f, $"hand {pose}, chance {i}");
            }
        }

        [TestCase(k_OpenPalm)]
        [TestCase(k_OpenPinch)]
        [TestCase(k_ClosedPinch)]
        [TestCase(k_Thumb)]
        public void EitherHandIsKnownHoweverItsTurned(int pose)
        {
            var read = new HandPose();
            foreach (var mirrored in new[] { false, true })
            {
                for (var degrees = 0f; degrees < 360f; degrees += 45f)
                {
                    read.Read(Hand(pose, degrees, mirrored, 25f + degrees / 4f));
                    Assert.Greater(read.Chance(pose), HandPose.k_Sure, $"{degrees} degrees, mirrored {mirrored}");
                }
            }
        }

        [Test]
        public void OnlyAnotherPoseWithFingersApartDeniesAPinch()
        {
            var read = new HandPose();
            read.Read(Hand(k_Thumb));
            Assert.IsTrue(read.Denies(1.4f, 0.55f));
            Assert.IsFalse(read.Denies(0.3f, 0.55f), "the image shows the fingertips together");
            read.Read(Hand(k_OpenPinch));
            Assert.IsFalse(read.Denies(1.4f, 0.55f));
            read.Reset();
            Assert.IsFalse(read.Denies(1.4f, 0.55f));
        }

        [Test]
        public void AHandSquashedToNothingIsNoPose()
        {
            var read = new HandPose();
            read.Read(Hand(k_Thumb));
            read.Read(new Vector2[HandGeometry.JointCount]);
            Assert.AreEqual(0f, read.Thumb);
        }
    }
}
