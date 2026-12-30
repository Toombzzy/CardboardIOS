using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class HandTrustTests
    {
        const float k_Open = 0.095f;
        const float k_Pinched = 0.025f;
        const float k_Never = float.PositiveInfinity;

        static void Show(HandTrust trust, float tips, float distance = 0.45f, float measured = 0.45f, bool hasWitness = true, float witnessedFor = 0f, int results = 5)
        {
            for (var i = 0; i < results; i++)
                trust.Add(tips, distance, measured, hasWitness, witnessedFor);
        }

        [Test]
        public void AHandThatOpensMayPinchFromThenOn()
        {
            var trust = new HandTrust();
            Show(trust, k_Pinched);
            Assert.IsFalse(trust.MayPinch, "it came into view pinched");
            Show(trust, k_Open, results: HandTrust.k_OpenResults);
            Assert.IsTrue(trust.MayPinch);
            Show(trust, k_Pinched, results: 200);
            Assert.IsTrue(trust.MayPinch, "a long drag");
            trust.Reset();
            Assert.IsFalse(trust.MayPinch, "the next hand");
        }

        // What the models made of photos of feet: the fingertips' distance and how far away a hand that large would be, in meters.
        [TestCase(0.031f, 0.34f)]
        [TestCase(0.014f, 1.24f)]
        [TestCase(0.051f, 1.52f)]
        [TestCase(0.055f, 5.32f)]
        [TestCase(0.040f, 0.14f)]
        [TestCase(0.036f, 1.01f)]
        public void AFootNeverPinches(float tips, float distance)
        {
            foreach (var hasWitness in new[] { false, true })
            {
                foreach (var measured in new[] { float.NaN, 1.5f })
                {
                    var trust = new HandTrust();
                    Show(trust, tips, distance, measured, hasWitness, k_Never, 300);
                    Assert.IsFalse(trust.MayPinch);
                }
            }
        }

        [Test]
        public void SomebodyElsesHandAcrossTheRoomNeverPinches()
        {
            var trust = new HandTrust();
            Show(trust, k_Open, 1.6f, 1.7f);
            Assert.IsFalse(trust.MayPinch);
            // Without the depth sensor, as in 3DoF.
            Show(trust, k_Open, 1.3f, float.NaN, false, k_Never);
            Assert.IsFalse(trust.MayPinch);
        }

        [Test]
        public void FollowedOntoAnotherHandItStartsOver()
        {
            var trust = new HandTrust();
            Show(trust, k_Open);
            Show(trust, k_Pinched, 1.4f, 1.4f);
            Assert.IsFalse(trust.MayPinch);
            Show(trust, k_Pinched);
            Assert.IsFalse(trust.MayPinch, "it hasn't opened since");
            Show(trust, k_Open);
            Assert.IsTrue(trust.MayPinch);
        }

        [Test]
        public void OneWrongReadingChangesNothing()
        {
            var trust = new HandTrust();
            Show(trust, k_Open, results: 1);
            Show(trust, k_Pinched);
            Assert.IsFalse(trust.MayPinch);
            Show(trust, k_Open);
            Show(trust, k_Pinched, 1.4f, 1.4f, results: 1);
            Assert.IsTrue(trust.IsUsers && trust.MayPinch);
        }

        [Test]
        public void WhatOnlyOneModelSeesHasToBeTheSizeOfAHand()
        {
            var trust = new HandTrust();
            Show(trust, k_Open, 0.45f, 0.5f, witnessedFor: k_Never);
            Assert.IsTrue(trust.MayPinch, "the depth sensor agrees");
            trust.Reset();
            Show(trust, k_Open, 0.3f, 0.7f, witnessedFor: k_Never);
            Assert.IsFalse(trust.MayPinch, "twice as large as a hand");
            trust.Reset();
            Show(trust, k_Open);
            Show(trust, k_Pinched, 0.45f, float.NaN, witnessedFor: 5f);
            Assert.IsTrue(trust.MayPinch, "a hand it saw before");
            Show(trust, k_Pinched, 0.3f, 0.8f, witnessedFor: 5f);
            Assert.IsFalse(trust.MayPinch, "but now it's something larger");
        }

        [Test]
        public void ItReadsAHandFromOneImage()
        {
            var size = new Vector2(640f, 480f);
            var shape = new Vector3[HandGeometry.JointCount];
            shape[5] = new Vector3(-0.03f, -0.09f, 0.005f);
            shape[9] = new Vector3(-0.01f, -0.095f, 0f);
            shape[13] = new Vector3(0.01f, -0.09f, 0f);
            shape[17] = new Vector3(0.03f, -0.08f, 0.005f);
            shape[HandGeometry.ThumbTip] = new Vector3(-0.09f, -0.06f, 0f);
            shape[HandGeometry.IndexTip] = new Vector3(-0.03f, -0.17f, 0f);
            // As large as the model's typical palm.
            var scale = 0.055f / HandGeometry.PalmSize(shape);
            var image = new Vector2[shape.Length];
            for (var i = 0; i < shape.Length; i++)
            {
                var at = shape[i] * scale + new Vector3(0.05f, 0.1f, 0.6f);
                image[i] = new Vector2(at.x, at.y) / at.z * (0.8f * size.x) + size / 2f;
            }
            HandTrust.Read(image, shape, size, out var tips, out var distance);
            Assert.AreEqual(0.6f, distance, 0.005f);
            Assert.AreEqual(Vector3.Distance(shape[4], shape[8]) * scale, tips, 1e-4f);
        }
    }
}
