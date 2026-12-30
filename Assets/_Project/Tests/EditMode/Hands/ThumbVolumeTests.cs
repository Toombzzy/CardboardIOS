using CardboardXR.Demos;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class ThumbVolumeTests
    {
        const float k_Frame = 1f / 60f;
        static readonly Vector3 k_Hand = new(0.05f, -0.1f, 0.4f);

        // A hand 9 cm from wrist to middle knuckle, seen from its thumb side: the fingers curl back, the thumb is up, and all of
        // it is then turned counterclockwise as the user sees it.
        static Vector3[] Hand(float turned, bool curled = true, bool thumbOut = true)
        {
            var joints = new Vector3[21];
            joints[1] = new Vector3(0.02f, 0.02f, 0.01f);
            joints[2] = new Vector3(0.05f, 0.03f, 0f);
            joints[3] = thumbOut ? new Vector3(0.05f, 0.065f, 0f) : new Vector3(0.08f, 0.02f, -0.015f);
            joints[4] = thumbOut ? new Vector3(0.05f, 0.095f, 0f) : new Vector3(0.1f, 0.01f, -0.02f);
            for (var finger = 0; finger < 4; finger++)
            {
                var y = 0.025f - finger * 0.02f;
                var first = 5 + finger * 4;
                joints[first] = new Vector3(0.088f, y, 0f);
                joints[first + 1] = curled ? new Vector3(0.1f, y, -0.04f) : new Vector3(0.13f, y, 0f);
                joints[first + 2] = curled ? new Vector3(0.075f, y, -0.045f) : new Vector3(0.155f, y, 0f);
                joints[first + 3] = curled ? new Vector3(0.06f, y, -0.025f) : new Vector3(0.175f, y, 0f);
            }
            var turn = Quaternion.AngleAxis(turned, Vector3.forward);
            for (var i = 0; i < joints.Length; i++)
                joints[i] = k_Hand + turn * joints[i];
            return joints;
        }

        [TestCase(0f, 1f)]
        [TestCase(45f, 0.5f)]
        [TestCase(90f, 0f)]
        [TestCase(-20f, 1f)]
        [TestCase(105f, 0f)]
        public void TheThumbsAngleIsTheVolume(float turned, float volume)
        {
            var shown = ThumbVolume.Read(Hand(turned), Vector3.zero, false);
            Assert.IsTrue(shown.HasValue);
            Assert.AreEqual(volume, shown.Value, 0.08f);
        }

        [Test]
        public void OtherHandsAreNotAThumbsUp()
        {
            Assert.IsNull(ThumbVolume.Read(Hand(0f, curled: false), Vector3.zero, false), "an open hand");
            Assert.IsNull(ThumbVolume.Read(Hand(0f, thumbOut: false), Vector3.zero, false), "a fist");
            Assert.IsNull(ThumbVolume.Read(Hand(180f), Vector3.zero, false), "a thumbs down");
            Assert.IsNull(ThumbVolume.Read(new Vector3[21], Vector3.zero, false), "no hand");
        }

        [Test]
        public void AHandSeenFromBehindNeedsFewerFingers()
        {
            // Held out level: two of its fingers are behind it, and guessed to be out.
            var hand = Hand(0f);
            var open = Hand(0f, curled: false);
            for (var i = 13; i < 21; i++)
                hand[i] = open[i];
            Assert.IsNull(ThumbVolume.Read(hand, Vector3.zero, false));
            Assert.AreEqual(1f, ThumbVolume.Read(hand, Vector3.zero, false, true).Value, 0.08f);
            Assert.IsNull(ThumbVolume.Read(open, Vector3.zero, false, true), "an open hand");
        }

        static void Run(ThumbVolume thumb, float? shown, float phone, float seconds)
        {
            for (var t = 0f; t < seconds; t += k_Frame)
                thumb.Update(shown, phone, k_Frame);
        }

        [Test]
        public void AGlimpseDoesNothing()
        {
            var thumb = new ThumbVolume();
            Run(thumb, 1f, 0.3f, ThumbVolume.k_HoldSeconds * 0.7f);
            Run(thumb, null, 0.3f, 0.1f);
            Run(thumb, 1f, 0.3f, ThumbVolume.k_HoldSeconds * 0.7f);
            Assert.IsFalse(thumb.IsOn);
        }

        [Test]
        public void ItRisesFromThePhonesVolumeWithoutAJump()
        {
            var thumb = new ThumbVolume();
            while (!thumb.IsOn)
                thumb.Update(1f, 0.3f, k_Frame);
            Assert.AreEqual(0.3f, thumb.Level, 0.05f);
            var last = thumb.Level;
            for (var i = 0; i < 60; i++)
            {
                thumb.Update(1f, 0f, k_Frame);
                Assert.LessOrEqual(thumb.Level - last, ThumbVolume.k_MaxRate * k_Frame + 1e-4f);
                last = thumb.Level;
            }
            Assert.AreEqual(1f, thumb.Level, 0.01f);
        }

        [Test]
        public void OpeningTheHandKeepsTheVolume()
        {
            var thumb = new ThumbVolume();
            Run(thumb, 0.6f, 0.5f, 1.5f);
            Assert.AreEqual(0.6f, thumb.Level, 0.01f);
            // The thumb swings aside as the hand opens, and then it's no thumbs up.
            Run(thumb, 0.1f, 0f, 0.1f);
            Run(thumb, null, 0f, 0.5f);
            Assert.IsFalse(thumb.IsOn);
            Assert.AreEqual(0.6f, thumb.Level, 0.03f);
        }

        [Test]
        public void AVolumeHeldStillStaysWhileTheThumbIsTakenAway()
        {
            var thumb = new ThumbVolume();
            Run(thumb, 0.6f, 0.5f, ThumbVolume.k_HoldSeconds + ThumbVolume.k_ChosenSeconds + 0.5f);
            Assert.IsTrue(thumb.IsChosen);
            Run(thumb, 0f, 0f, 1f);
            Assert.AreEqual(0.6f, thumb.Level, 0.01f);
            // A new thumbs up changes it again.
            Run(thumb, null, 0f, 0.5f);
            Run(thumb, 0.2f, 0.6f, 1.2f);
            Assert.AreEqual(0.2f, thumb.Level, 0.02f);
        }

        [Test]
        public void AHandMovingOffKeepsTheVolumeAndStartsNone()
        {
            var thumb = new ThumbVolume();
            Run(thumb, 0.6f, 0.5f, 1f);
            for (var t = 0f; t < 0.5f; t += k_Frame)
                thumb.Update(0.1f, 0f, k_Frame, true);
            Assert.AreEqual(0.6f, thumb.Level, 0.03f);
            var other = new ThumbVolume();
            for (var t = 0f; t < 2f; t += k_Frame)
                other.Update(1f, 0.3f, k_Frame, true);
            Assert.IsFalse(other.IsOn);
        }

        static void Watch(GestureGuard guard, Vector3[] joints, float facing, float seconds)
        {
            for (var t = 0f; t < seconds; t += k_Frame)
                guard.Update(true, joints, Vector3.zero, facing, k_Frame);
        }

        [Test]
        public void OnlyTheBackOfAnOpenHandStopsGestures()
        {
            var guard = new GestureGuard();
            Watch(guard, Hand(0f, curled: false), 0.8f, 0.5f);
            Assert.IsFalse(guard.IsOpenBack, "its palm");
            Assert.IsTrue(guard.MayPinch);
            Watch(guard, Hand(0f, curled: false), -0.8f, 0.05f);
            Assert.IsFalse(guard.IsOpenBack, "a glimpse");
            Watch(guard, Hand(0f, curled: false), -0.8f, 0.3f);
            Assert.IsTrue(guard.IsOpenBack);
            Assert.IsFalse(guard.MayPinch);
            Watch(guard, Hand(0f), -0.8f, 0.3f);
            Assert.IsFalse(guard.IsOpenBack, "a thumbs up from behind");
        }

        [Test]
        public void AHandSweepingPastDoesNotPinch()
        {
            var guard = new GestureGuard();
            var joints = Hand(0f);
            Watch(guard, joints, -0.8f, 0.05f);
            Assert.IsFalse(guard.MayPinch, "only just seen");
            Watch(guard, joints, -0.8f, 0.3f);
            Assert.IsTrue(guard.MayPinch);
            for (var i = 0; i < 20; i++)
            {
                for (var j = 0; j < joints.Length; j++)
                    joints[j].x += 1.6f * k_Frame;
                guard.Update(true, joints, Vector3.zero, -0.8f, k_Frame);
            }
            Assert.IsFalse(guard.MayPinch);
            Watch(guard, joints, -0.8f, 0.4f);
            Assert.IsTrue(guard.MayPinch);
        }

        [Test]
        public void AMomentsLostTrackingIsNotTheEnd()
        {
            var thumb = new ThumbVolume();
            Run(thumb, 0.6f, 0.5f, 1f);
            Run(thumb, null, 0f, ThumbVolume.k_LostSeconds * 0.6f);
            Assert.IsTrue(thumb.IsOn);
        }

        [Test]
        public void TheWheelIsBesideTheHandAndInView()
        {
            var place = VolumeGesture.Beside(k_Hand, Vector3.zero, Quaternion.identity);
            Assert.Greater(place.x, k_Hand.x + 0.05f);
            Assert.Greater(place.y, k_Hand.y);
            var far = VolumeGesture.Beside(new Vector3(0.15f, 0f, 0.4f), Vector3.zero, Quaternion.identity);
            Assert.LessOrEqual(far.x, 0.181f);
        }
    }
}
