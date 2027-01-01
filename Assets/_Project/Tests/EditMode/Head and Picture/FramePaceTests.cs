using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    public class FramePaceTests
    {
        const float k_Scale = 1.4f;

        // So many seconds of frames that take this long, with this much graphics; how often something changed.
        static int Run(FramePace pace, float seconds, float rate, float graphics, bool hot = false)
        {
            var changes = 0;
            for (var t = 0f; t < seconds; t += 1f / rate)
                changes += pace.Update(1f / rate, graphics, hot, k_Scale) ? 1 : 0;
            return changes;
        }

        [Test]
        public void NothingChangesWhileItKeepsUp()
        {
            var pace = new FramePace();
            Assert.AreEqual(0, Run(pace, 300f, 60f, 7f));
            Assert.AreEqual(1, pace.Queue);
            Assert.AreEqual(k_Scale, pace.Scale(k_Scale));
        }

        // The crash of 2027-01-01: one was asked for before the iPhone had what takes it, and iOS ended the app.
        [Test]
        public void OneFrameAtATimeIsOnlyAskedForWhenItCanBeTaken()
        {
            Assert.AreEqual(2, FramePace.Allowed(1, 2, false));
            Assert.AreEqual(2, FramePace.Allowed(1, 3, false));
            Assert.AreEqual(1, FramePace.Allowed(1, 2, true));
            Assert.AreEqual(1, FramePace.Allowed(1, 1, false), "nothing is asked for, so it stays");
            Assert.AreEqual(2, FramePace.Allowed(2, 1, false));
        }

        // As in the log of 2026-12-31: a fine 7 ms became 30 frames a second for good.
        [Test]
        public void LateFramesFirstGetASecondFramesTime()
        {
            var pace = new FramePace();
            Run(pace, 2.5f, 30f, 24f);
            Assert.AreEqual(2, pace.Queue);
            Assert.AreEqual(k_Scale, pace.Scale(k_Scale), "the picture is as fine as before");
            Assert.AreEqual(0, Run(pace, 60f, 60f, 12f), "and that was enough");
        }

        [Test]
        public void ThenTheEyesAreDrawnSmallerButNeverUnderTheScreensOwnPixels()
        {
            var pace = new FramePace();
            Run(pace, 60f, 35f, 40f);
            Assert.AreEqual(1f, pace.Scale(k_Scale), 1e-4f);
            Assert.AreEqual(0.8f, pace.Scale(0.8f), "one the user has set lower stays");
            Assert.AreEqual(0, Run(pace, 60f, 35f, 40f), "there's no more to be had");
        }

        [Test]
        public void DrawingLessIsNoHelpWhenItIsntTheGraphics()
        {
            var pace = new FramePace();
            Run(pace, 60f, 35f, 5f);
            Assert.AreEqual(0, pace.Step);
        }

        [Test]
        public void WithRoomToSpareItGoesBackAndLessEagerlyEachTimeItWasWrong()
        {
            var pace = new FramePace();
            Run(pace, 2.5f, 30f, 24f);
            Run(pace, FramePace.k_FirstHold + 3f, 60f, 6f);
            Assert.AreEqual(1, pace.Queue);
            Run(pace, 2.5f, 30f, 24f);
            Assert.AreEqual(2, pace.Queue);
            Run(pace, FramePace.k_FirstHold + 3f, 60f, 6f);
            Assert.AreEqual(2, pace.Queue, "not again so soon");
            Run(pace, FramePace.k_FirstHold + 3f, 60f, 6f);
            Assert.AreEqual(1, pace.Queue);
        }

        // As in the log of 2026-12-31, second one: 13 ms at the smallest size, for minutes, and it never got its sharpness back.
        [Test]
        public void SharpnessComesBackWhenItWouldFit()
        {
            var pace = new FramePace();
            Run(pace, 60f, 35f, 40f);
            var step = pace.Step;
            Assert.Greater(step, 0);
            Run(pace, FramePace.k_FirstHold + 3f, 60f, 15.5f);
            Assert.AreEqual(step, pace.Step, "it wouldn't fit");
            Run(pace, FramePace.k_FirstHold + 3f, 60f, 11f);
            Assert.AreEqual(step - 1, pace.Step);
            Run(pace, 200f, 60f, 11f);
            Assert.AreEqual(k_Scale, pace.Scale(k_Scale));
            Assert.AreEqual(2, pace.Queue, "one at a time needs more room than that");
        }

        // As in the log of 2026-12-31: a Joy-Con connected, and the picture stopped for a second, twice.
        [Test]
        public void ADeviceThatConnectsGetsASpareFrameForAWhileAndNothingElseChanges()
        {
            var pace = new FramePace();
            Run(pace, 5f, 60f, 7f);
            pace.Spare();
            Assert.AreEqual(2, pace.Queue, "at once");
            pace.Update(1f, 7f, false, k_Scale);
            Assert.AreEqual(0, Run(pace, FramePace.k_SpareSeconds - 0.5f, 60f, 7f));
            Assert.AreEqual(2, pace.Queue, "the stop itself doesn't use it up");
            Assert.AreEqual(1, Run(pace, 1f, 60f, 7f), "it's told once");
            Assert.AreEqual(1, pace.Queue);
            Assert.AreEqual(k_Scale, pace.Scale(k_Scale));
            // Slow frames meanwhile say nothing about the rest.
            pace.Spare();
            Run(pace, FramePace.k_SpareSeconds + 0.1f, 30f, 24f);
            Assert.AreEqual(1, pace.Queue);
            Assert.AreEqual(0, pace.Step);
        }

        [Test]
        public void AHotPhoneIsntGivenMoreAndLoadingDoesntCount()
        {
            var pace = new FramePace();
            Run(pace, 2.5f, 30f, 24f);
            Assert.AreEqual(0, Run(pace, 120f, 60f, 6f, hot: true));
            pace = new FramePace();
            for (var i = 0; i < 20; i++)
            {
                pace.Update(0.6f, 5f, false, k_Scale);
                Run(pace, 0.5f, 60f, 5f);
            }
            Assert.AreEqual(1, pace.Queue);
        }
    }
}
