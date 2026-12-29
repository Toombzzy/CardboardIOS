using System.Linq;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class RingHandTests
    {
        const float k_Frame = 1f / 60f;
        static readonly Vector3 k_Hand = new(0.03f, -0.05f, 0.4f);

        // A right hand looked through as if it held a tube of this width and height, as shares of a usual one, turned away around the vertical.
        static Vector3[] Hand(float wide = 1f, float high = 1f, float turned = 0f, bool othersOut = false, bool othersIn = false)
        {
            var joints = new Vector3[21];
            joints[0] = new Vector3(0f, -0.1f, 0.01f);
            joints[1] = new Vector3(-0.015f, -0.065f, 0f);
            var loop = new[]
            {
                (2, new Vector3(-0.005f, -0.033f)), (3, new Vector3(-0.026f, -0.012f)), (4, new Vector3(-0.022f, 0.017f)), (8, new Vector3(-0.01f, 0.03f)),
                (7, new Vector3(0.01f, 0.034f)), (6, new Vector3(0.027f, 0.018f)), (5, new Vector3(0.022f, -0.014f)),
            };
            foreach (var (i, at) in loop)
                joints[i] = Vector3.Scale(at, new Vector3(wide, high, 1f));
            for (var finger = 1; finger < 4; finger++)
            {
                for (var joint = 0; joint < 4; joint++)
                {
                    var i = 5 + finger * 4 + joint;
                    joints[i] = joints[5 + joint] + new Vector3(0f, 0f, 0.021f * finger);
                    if (othersOut && joint > 0)
                        joints[i] = joints[5 + finger * 4] + new Vector3(0.01f * joint, 0.03f * joint, 0f);
                    if (othersIn && joint == 3)
                        joints[i] = new Vector3(0f, 0.002f, 0.021f * finger);
                }
            }
            return joints.Select(joint => k_Hand + Quaternion.LookRotation(k_Hand) * Quaternion.Euler(0f, turned, 0f) * joint).ToArray();
        }

        static bool Read(Vector3[] joints) => RingHand.Read(joints, Vector3.zero, false, out _, out _);

        [Test]
        public void ARolledHandWithAHoleIsAnO()
        {
            Assert.IsTrue(RingHand.Read(Hand(), Vector3.zero, false, out var center, out var radius));
            Assert.AreEqual(0f, Vector3.Distance(center, k_Hand), 0.01f);
            Assert.AreEqual(0.024f, radius, 0.005f);
            Assert.IsTrue(Read(Hand(turned: 20f)), "turned a little");
        }

        [Test]
        public void OtherHandsAreNot()
        {
            Assert.IsFalse(Read(Hand(0.5f, 0.5f)), "a fist, with no hole to speak of");
            Assert.IsFalse(Read(Hand(0.4f)), "a pinch, which is flat");
            Assert.IsFalse(Read(Hand(othersOut: true)), "a pinch with the other fingers out");
            Assert.IsFalse(Read(Hand(othersIn: true)), "fingers in the hole");
            Assert.IsFalse(Read(Hand(turned: 75f)), "a hole that can't be seen into");
            Assert.IsFalse(Read(new Vector3[21]), "no hand");
        }

        static void Run(RingHand ring, Vector3[] joints, float seconds, bool mayBegin = true)
        {
            for (var t = 0f; t < seconds; t += k_Frame)
                ring.Update(joints, Vector3.zero, mayBegin, k_Frame);
        }

        [Test]
        public void HeldForAMomentItCountsOnce()
        {
            var ring = new RingHand();
            Run(ring, Hand(), RingHand.k_HoldSeconds * 0.7f);
            Assert.AreEqual(0, ring.Count);
            Assert.IsTrue(ring.IsShown);
            Run(ring, null, 0.05f);
            Run(ring, Hand(), 3f);
            Assert.AreEqual(1, ring.Count, "through a flicker, and once however long it's held");
            Run(ring, null, 0.2f);
            Run(ring, Hand(), 2f);
            Assert.AreEqual(1, ring.Count, "not again before it's been gone for a while");
            Run(ring, null, 1f);
            Run(ring, Hand(), 1f);
            Assert.AreEqual(2, ring.Count);
        }

        [Test]
        public void AGlimpseOrAPinchUnderWayDoesNothing()
        {
            var ring = new RingHand();
            for (var i = 0; i < 5; i++)
            {
                Run(ring, Hand(), RingHand.k_HoldSeconds * 0.5f);
                Run(ring, null, 0.3f);
            }
            Run(ring, Hand(), 2f, mayBegin: false);
            Assert.AreEqual(0, ring.Count);
            Assert.IsFalse(ring.IsShown);
        }
    }
}
