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
            Run(thumb, null, 0.3f, ThumbVolume.k_HoldSeconds);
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
            Run(thumb, null, 0f, ThumbVolume.k_LostSeconds + 0.1f);
            Assert.IsFalse(thumb.IsOn);
            Assert.AreEqual(0.6f, thumb.Level, 0.03f);
        }

        [Test]
        public void AVolumeHeldStillStaysWhileTheThumbIsTakenAway()
        {
            var thumb = new ThumbVolume();
            Run(thumb, 0.6f, 0.5f, ThumbVolume.k_HoldSeconds + ThumbVolume.k_ChosenSeconds + 0.5f);
            Assert.IsTrue(thumb.IsChosen);
            Run(thumb, 0f, 0f, 0.3f);
            Assert.AreEqual(0.6f, thumb.Level, 0.01f);
            // A new thumbs up changes it again.
            Run(thumb, null, 0f, ThumbVolume.k_LostSeconds + 0.1f);
            Assert.IsFalse(thumb.IsOn);
            Assert.AreEqual(0.6f, thumb.Level, 0.01f);
            Run(thumb, 0.2f, 0.6f, 1.5f);
            Assert.AreEqual(0.2f, thumb.Level, 0.03f);
        }

        // The first volume held for a moment used to be final.
        [Test]
        public void ASettledVolumeFollowsATurnThatsMeant()
        {
            var thumb = new ThumbVolume();
            Run(thumb, 0.6f, 0.5f, 2.5f);
            Assert.IsTrue(thumb.IsChosen);
            Run(thumb, 0.6f + ThumbVolume.k_Leave * 0.7f, 0f, 2f);
            Assert.AreEqual(0.6f, thumb.Level, 0.01f, "a tremble");
            foreach (var wanted in new[] { 0.75f, 0.85f, 0.65f, 0.3f })
            {
                Run(thumb, wanted, 0f, 2f);
                Assert.AreEqual(wanted, thumb.Level, 0.03f);
            }
        }

        // As a phone sees it: the angle is off by several degrees every time, one in ten readings is quite wrong, one in five is none at all, and the wrist swings.
        [TestCase(0.95f)]
        [TestCase(0.8f)]
        [TestCase(0.7f)]
        [TestCase(0.6f)]
        [TestCase(0.35f)]
        [TestCase(0.1f)]
        public void PoorTrackingStillGivesASteadyVolume(float wanted)
        {
            var random = new System.Random(7);
            var thumb = new ThumbVolume();
            float? reading = null;
            float least = 1f, most = 0f;
            for (var frame = 0; frame < 360; frame++)
            {
                if (frame % 2 == 0)
                {
                    var chance = random.NextDouble();
                    var noise = (float)(random.NextDouble() + random.NextDouble() - 1.0) * 0.12f;
                    reading = chance < 0.2 ? null : Mathf.Clamp01(chance < 0.3 ? (float)random.NextDouble() : wanted + noise);
                }
                thumb.Update(reading, 0.5f, k_Frame, frame > 60 && frame % 50 < 4);
                if (frame > 50)
                    Assert.IsTrue(thumb.IsOn, $"frame {frame}");
                if (frame < 180)
                    continue;
                least = Mathf.Min(least, thumb.Level);
                most = Mathf.Max(most, thumb.Level);
            }
            Debug.Log($"{wanted}: from {least:F2} to {most:F2}");
            Assert.AreEqual(wanted, (least + most) / 2f, 0.05f);
            Assert.Less(most - least, 0.07f);
        }

        // Toward its fist, as it goes a little left of upright without the hand turning.
        [Test]
        public void ALeaningThumbStaysAThumbsUp()
        {
            foreach (var lean in new[] { 0f, 15f, 30f, 45f, 60f })
            {
                var joints = Hand(0f);
                for (var i = 3; i <= 4; i++)
                    joints[i] = joints[2] + Quaternion.AngleAxis(lean, Vector3.forward) * (joints[i] - joints[2]);
                var shown = ThumbVolume.Read(joints, Vector3.zero, true);
                Assert.IsTrue(shown.HasValue, $"{lean} degrees");
                Assert.AreEqual(1f - Mathf.InverseLerp(10f, 80f, lean), shown.Value, 0.1f, $"{lean} degrees");
            }
        }

        [Test]
        public void TheImageSaysTheAngleWhateverTheShapeAndTheHead()
        {
            foreach (var roll in new[] { 0f, 20f, -35f })
            foreach (var pitch in new[] { 0f, 40f, 65f })
            {
                var up = ThumbVolume.Seen.UpFor(Quaternion.Euler(pitch, 30f, roll));
                Assert.AreEqual(1f, up.magnitude, 1e-3f);
                Vector2 thumb = Quaternion.Euler(0f, 0f, 45f) * up * 60f;
                var shown = ThumbVolume.Read(Hand(0f), Vector3.zero, true, false, new ThumbVolume.Seen(thumb, up, 80f));
                Assert.AreEqual(0.5f, shown.Value, 0.02f, $"pitch {pitch}, roll {roll}");
            }
            Assert.AreEqual(Vector2.up, ThumbVolume.Seen.UpFor(Quaternion.Euler(90f, 0f, 0f)));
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

        // A palm that comes up for the menu doesn't click what's looked at, and only in doubtful moments does a pinch have to last.
        [Test]
        public void APalmComingUpClicksNothingAndAHandAtRestClicksAtOnce()
        {
            var guard = new GestureGuard();
            var joints = Hand(0f);
            Watch(guard, joints, -0.1f, 0.3f);
            Assert.AreEqual(GestureGuard.k_SureSeconds, guard.HoldSeconds, "it only just came");
            Watch(guard, joints, -0.1f, 0.5f);
            Assert.AreEqual(0f, guard.HoldSeconds, "at rest");
            Watch(guard, joints, 0.7f, 0.05f);
            Assert.IsFalse(guard.IsPalmUp, "a glimpse");
            Watch(guard, joints, 0.7f, 0.1f);
            Assert.IsTrue(guard.IsPalmUp, "before the button shows");
            Assert.Less(GestureGuard.k_PalmSeconds, PalmFacingState.k_ShowSeconds);
            Watch(guard, joints, 0f, 0.15f);
            Assert.IsTrue(guard.IsPalmUp, "still turning away");
            Watch(guard, joints, 0f, 0.2f);
            Assert.IsFalse(guard.IsPalmUp);
            Assert.AreEqual(GestureGuard.k_SureSeconds, guard.HoldSeconds, "on its way down");
            Watch(guard, joints, 0f, 0.9f);
            Assert.AreEqual(0f, guard.HoldSeconds);
            for (var i = 0; i < 20; i++)
            {
                for (var j = 0; j < joints.Length; j++)
                    joints[j].x += 0.55f * k_Frame;
                guard.Update(true, joints, Vector3.zero, 0f, k_Frame);
            }
            Assert.IsTrue(guard.MayPinch);
            Assert.AreEqual(GestureGuard.k_SureSeconds, guard.HoldSeconds, "on the move");
        }

        // The times are from the phone's logs: presses 0.10 to 0.16 s after the button showed weren't meant, those from 0.36 s on were.
        [Test]
        public void ThePalmsButtonWaitsForFingersThatOpened()
        {
            bool Pressed(float after, float gapBefore)
            {
                var gate = new PalmButtonGate();
                for (var t = 0f; t < after; t += k_Frame)
                    gate.Update(true, gapBefore, k_Frame);
                // The pinch itself has to last.
                for (var t = 0f; t < GestureGuard.k_SureSeconds; t += k_Frame)
                    gate.Update(true, 0.25f, k_Frame);
                return gate.IsReady;
            }
            foreach (var after in new[] { 0.10f, 0.13f, 0.16f })
                Assert.IsFalse(Pressed(after, 1.8f), $"after {after} s");
            foreach (var after in new[] { 0.36f, 0.40f, 0.68f, 1.39f })
                Assert.IsTrue(Pressed(after, 1.8f), $"after {after} s");
            Assert.IsFalse(Pressed(1f, 0.3f), "its fingers never opened");
            var hidden = new PalmButtonGate();
            hidden.Update(true, 2f, 1f);
            Assert.IsTrue(hidden.IsReady);
            hidden.Update(false, 2f, k_Frame);
            Assert.IsFalse(hidden.IsReady);
        }

        // In the logs a click 0.55 s after the menu closed wasn't meant. After it opens the user wants to wait no longer than half a second.
        [Test]
        public void TheMomentAfterTheMenuOpensOrClosesIsQuiet()
        {
            Assert.That(SettingsSummoner.k_QuietAfterOpening, Is.InRange(0.3f, 0.5f));
            Assert.That(SettingsSummoner.k_QuietAfterClosing, Is.InRange(0.56f, 1f));
            var gaze = new GameObject("Gaze").AddComponent<CardboardXR.Interaction.GazePointer>();
            try
            {
                PinchRouter.Quiet(5f);
                PinchRouter.Handler = new TakesAll();
                Assert.AreEqual(PinchRoute.Ignored, PinchRouter.Begin(PinchSource.Hand, gaze, true));
                Assert.AreEqual(PinchRoute.Demo, PinchRouter.Begin(PinchSource.Controller, gaze, false), "a controller's button");
                PinchRouter.Quiet(-1f);
                Assert.AreEqual(PinchRoute.Demo, PinchRouter.Begin(PinchSource.Hand, gaze, true));
            }
            finally
            {
                PinchRouter.Quiet(-1f);
                PinchRouter.Clear();
                Object.DestroyImmediate(gaze.gameObject);
            }
        }

        sealed class TakesAll : IPinchHandler
        {
            public bool TryBeginPinch(GameObject gazeTarget, PinchSource source) => true;
            public void EndPinch() { }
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
