using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class PinchRuleTests
    {
        const float k_Open = 1.9f;
        const float k_Pinched = 0.23f;
        const float k_Close = 0.55f;

        static PinchRule Steady()
        {
            var rule = new PinchRule();
            for (var i = 0; i < PinchSensor.k_SteadyResults; i++)
                rule.Update(true, k_Open, k_Close);
            return rule;
        }

        [Test]
        public void ClosingFingertipsOnASteadyHandPinches()
        {
            var rule = Steady();
            Assert.AreEqual(PinchRule.Change.Closed, rule.Update(true, k_Pinched, k_Close));
            Assert.IsTrue(rule.IsPinched);
        }

        [Test]
        public void AHandJustArrivedDoesNotPinchYet()
        {
            var rule = new PinchRule();
            for (var i = 0; i < PinchSensor.k_SteadyResults; i++)
                Assert.AreEqual(PinchRule.Change.None, rule.Update(true, k_Pinched, k_Close));
            // Held pinched long enough, it counts.
            Assert.AreEqual(PinchRule.Change.Closed, rule.Update(true, k_Pinched, k_Close));
        }

        [Test]
        public void OnePinchClicksOnceUntilTheFingersOpen()
        {
            var rule = Steady();
            rule.Update(true, k_Pinched, k_Close);
            // In between the thresholds it stays pinched: no second click from jitter.
            Assert.AreEqual(PinchRule.Change.None, rule.Update(true, k_Close + 0.05f, k_Close));
            Assert.AreEqual(PinchRule.Change.None, rule.Update(true, k_Pinched, k_Close));
            // One open result can be a glitch; it takes two.
            Assert.AreEqual(PinchRule.Change.None, rule.Update(true, k_Open, k_Close));
            Assert.AreEqual(PinchRule.Change.Opened, rule.Update(true, k_Open, k_Close));
            Assert.AreEqual(PinchRule.Change.Closed, rule.Update(true, k_Pinched, k_Close));
        }

        [Test]
        public void LosingTheHandOpensAndStartsTheWaitAgain()
        {
            var rule = Steady();
            rule.Update(true, k_Pinched, k_Close);
            Assert.AreEqual(PinchRule.Change.Opened, rule.Update(false, 0f, k_Close));
            Assert.IsFalse(rule.IsPinched);
            Assert.AreEqual(PinchRule.Change.None, rule.Update(true, k_Pinched, k_Close));
        }

        [Test]
        public void OneGlitchDoesNotEndAPinch()
        {
            var rule = Steady();
            rule.Update(true, k_Pinched, k_Close);
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(PinchRule.Change.None, rule.Update(true, k_Open, k_Close));
                Assert.AreEqual(PinchRule.Change.None, rule.Update(true, k_Pinched, k_Close));
            }
        }

        [Test]
        public void HigherSensitivityPinchesFromFartherApart()
        {
            Assert.Less(PinchGap.CloseRatioFor(0f), PinchGap.CloseRatioFor(1f));
            Assert.Less(PinchGap.CloseRatioFor(1f), PinchGap.CloseRatioFor(2f));
            // Never as far as an open hand.
            Assert.Less(PinchGap.CloseRatioFor(2f), 1.8f * 0.5f);
        }

        [Test]
        public void TheShapesGapMatchesTheStudysScale()
        {
            Assert.Less(PinchGap.FromShape(0.03f / 0.055f), PinchGap.CloseRatioFor(0f));
            Assert.AreEqual(1.9f, PinchGap.FromShape(0.098f / 0.055f), 0.2f);
        }

        // A flat hand 40 cm ahead with its fingertips gap meters apart, and its image.
        static void Hand(float gap, out Vector2[] image, out Vector3[] shape)
        {
            shape = new Vector3[HandGeometry.JointCount];
            shape[5] = new Vector3(0.03f, -0.09f, 0f);
            shape[9] = new Vector3(0.01f, -0.095f, 0f);
            shape[13] = new Vector3(-0.01f, -0.09f, 0f);
            shape[17] = new Vector3(-0.03f, -0.08f, 0f);
            shape[HandGeometry.ThumbTip] = new Vector3(0.05f, -0.1f, 0f);
            shape[HandGeometry.IndexTip] = new Vector3(0.05f, -0.1f - gap, 0f);
            image = new Vector2[HandGeometry.JointCount];
            for (var i = 0; i < image.Length; i++)
                image[i] = new Vector2(320f, 240f) + new Vector2(shape[i].x, shape[i].y) / 0.4f * 512f;
        }

        [Test]
        public void AHiddenFingertipInTheImageStillPinches()
        {
            Hand(0.02f, out var image, out var shape);
            image[HandGeometry.IndexTip] += new Vector2(0f, -120f);
            Assert.Less(PinchGap.Measure(image, shape, new Vector2(640f, 480f)), PinchGap.CloseRatioFor(1f));
        }

        [Test]
        public void AnOpenHandDoesNotPinch()
        {
            Hand(0.1f, out var image, out var shape);
            Assert.Greater(PinchGap.Measure(image, shape, new Vector2(640f, 480f)), 1.2f);
        }

        [Test]
        public void AShapeThatMissesTheImageIsIgnored()
        {
            Hand(0.1f, out var image, out var shape);
            // Collapsed: the fingertips together and the palm folded across the image's.
            shape[HandGeometry.IndexTip] = shape[HandGeometry.ThumbTip];
            for (var i = 0; i < shape.Length; i++)
                shape[i] = new Vector3(shape[i].y, -shape[i].x, 0f);
            Assert.Greater(PinchGap.Measure(image, shape, new Vector2(640f, 480f)), 1.2f);
        }

        [Test]
        public void AFollowedHandSurvivesAFewPoorImages()
        {
            var grace = new HandGrace();
            Assert.AreEqual(HandGrace.Next.Lost, grace.Miss(0f), "no hand yet");
            Assert.AreEqual(HandGrace.k_TakePresence, grace.MinPresence);
            grace.Hit();
            Assert.AreEqual(HandGrace.k_KeepPresence, grace.MinPresence);
            Assert.AreEqual(HandGrace.Next.Retry, grace.Miss(1f));
            Assert.AreEqual(HandGrace.Next.Search, grace.Miss(1.1f));
            Assert.IsTrue(grace.Following);
            // Seen again, the time starts over.
            grace.Hit();
            Assert.AreEqual(HandGrace.Next.Retry, grace.Miss(1.4f));
            Assert.AreEqual(HandGrace.Next.Lost, grace.Miss(1.4f + HandGrace.k_Seconds + 0.01f));
            Assert.IsFalse(grace.Following);
        }
    }
}
