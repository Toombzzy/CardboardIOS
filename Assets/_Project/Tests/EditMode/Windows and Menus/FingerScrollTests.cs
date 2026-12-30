using System;
using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class FingerScrollTests
    {
        const float k_Frame = 1f / 60f;

        // How far the page goes down, in shares of its height, while the finger moves for a time.
        static float Run(FingerScroll scroll, Func<float, float?> at, float seconds)
        {
            var sum = 0f;
            for (var t = 0f; t < seconds; t += k_Frame)
                sum += scroll.Update(at(t), k_Frame);
            return sum;
        }

        static Func<float, float?> Swipe(float from, float to, float seconds) => t => Mathf.Lerp(from, to, t / seconds);

        [Test]
        public void SwipingUpGoesDownThePageAndRunsOn()
        {
            var scroll = new FingerScroll();
            Run(scroll, _ => 0.85f, 0.3f);
            var followed = Run(scroll, Swipe(0.85f, 0.35f, 0.35f), 0.35f);
            Assert.That(followed, Is.InRange(0.35f, 0.52f), "with the finger");
            Assert.IsTrue(scroll.IsBusy);
            var ranOn = Run(scroll, _ => null, 3f);
            Assert.That(ranOn, Is.InRange(0.15f, 0.7f), "then a little more");
            Assert.AreEqual(0f, Run(scroll, _ => null, 1f));
        }

        [Test]
        public void SwipingDownGoesUpThePage()
        {
            var scroll = new FingerScroll();
            Run(scroll, _ => 0.6f, 0.3f);
            Assert.Less(Run(scroll, Swipe(0.6f, 1f, 0.3f), 0.3f), -0.25f);
        }

        [Test]
        public void TheWayBackDoesNotUndoIt()
        {
            var scroll = new FingerScroll();
            Run(scroll, _ => 0.85f, 0.3f);
            var down = 0f;
            for (var i = 0; i < 3; i++)
            {
                down += Run(scroll, Swipe(0.85f, 0.4f, 0.3f), 0.3f);
                var back = Run(scroll, Swipe(0.4f, 0.85f, 0.35f), 0.35f);
                Assert.GreaterOrEqual(back, -0.01f);
                down += back;
            }
            Assert.Greater(down, 1.2f);
        }

        [Test]
        public void PointingSlowlyOrHighUpDoesNothing()
        {
            Assert.AreEqual(0f, Run(new FingerScroll(), t => 0.8f + 0.02f * Mathf.Sin(t * 6f), 4f));
            Assert.AreEqual(0f, Run(new FingerScroll(), Swipe(0.9f, 0.5f, 3f), 3f));
            Assert.AreEqual(0f, Run(new FingerScroll(), Swipe(0.3f, 0f, 0.3f), 0.3f));
        }

        // A hand with its fingers up, each straight or curled: tips and middle joints are what count.
        static Vector3[] Hand(params bool[] straight)
        {
            var joints = new Vector3[21];
            for (var finger = 0; finger < 5; finger++)
            {
                var x = 0.02f * (finger - 2);
                for (var i = 0; i < 4; i++)
                {
                    var up = straight[finger] ? 0.09f + 0.025f * i : new[] { 0.09f, 0.115f, 0.1f, 0.08f }[i];
                    joints[1 + finger * 4 + i] = new Vector3(x, up, 0f);
                }
            }
            return joints;
        }

        [Test]
        public void OnlyAPointingHandCounts()
        {
            Assert.IsTrue(FingerScroll.IsPointing(Hand(false, true, false, false, false)));
            Assert.IsTrue(FingerScroll.IsPointing(Hand(true, true, false, false, true)));
            Assert.IsFalse(FingerScroll.IsPointing(Hand(true, true, true, true, true)), "an open hand");
            Assert.IsFalse(FingerScroll.IsPointing(Hand(false, false, false, false, false)), "a fist");
            Assert.IsFalse(FingerScroll.IsPointing(null));
        }
    }
}
