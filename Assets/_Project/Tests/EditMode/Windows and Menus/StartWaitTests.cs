using CardboardXR.Demos;
using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    public class StartWaitTests
    {
        const float k_Frame = 1f / 60f;

        static float Run(StartWait wait, bool tracks, bool isLive, bool isDeep, float seconds, bool moved = false, bool arranged = true)
        {
            var t = 0f;
            for (; t < seconds && !wait.IsOver; t += k_Frame)
                wait.Update(tracks, isLive, isDeep, arranged, moved, k_Frame);
            return t;
        }

        [Test]
        public void AQuickStartShowsNoFace()
        {
            var wait = new StartWait();
            Run(wait, false, false, false, 1f);
            Assert.AreEqual(1f, wait.Black);
            Assert.Less(Run(wait, true, true, true, 2f), 0.4f);
            Assert.IsTrue(wait.IsOver);
            Assert.AreEqual(0f, wait.Face);
            for (var i = 0; i < 20; i++)
                wait.Update(true, true, true, true, false, k_Frame);
            Assert.IsTrue(wait.IsGone);
            Assert.AreEqual(0f, wait.Black);
        }

        [Test]
        public void ASlowOneDoesAndItGoesWithTheBlack()
        {
            var wait = new StartWait();
            Run(wait, false, true, true, StartWait.k_FaceSeconds - 0.1f);
            Assert.AreEqual(0f, wait.Face);
            Run(wait, false, true, true, 0.6f);
            Assert.AreEqual(1f, wait.Face);
            Run(wait, true, true, true, 1f);
            for (var i = 0; i < 20; i++)
            {
                wait.Update(true, true, true, true, false, k_Frame);
                Assert.LessOrEqual(wait.Face, wait.Black + 1e-4f);
            }
            Assert.AreEqual(0f, wait.Face);
        }

        [Test]
        public void ItWaitsForTheViewToStopMoving()
        {
            var wait = new StartWait();
            Run(wait, true, true, true, 1f, moved: true);
            Assert.IsFalse(wait.IsOver);
            Run(wait, true, true, true, 0.8f);
            Assert.IsTrue(wait.IsOver);
        }

        // The floor, the eyes and the saved room moved in plain view once.
        [Test]
        public void ItWaitsForEverythingToHaveItsPlaceButNotForever()
        {
            var wait = new StartWait();
            Run(wait, true, true, true, StartWait.k_ArrangeSeconds - 0.5f, arranged: false);
            Assert.IsFalse(wait.IsOver);
            Assert.Less(Run(wait, true, true, true, 5f), 0.8f);
            wait = new StartWait();
            Assert.AreEqual(StartWait.k_ArrangeSeconds + StartWait.k_SettledSeconds, Run(wait, true, true, true, 60f, arranged: false), 0.2f);
            Assert.IsFalse(wait.RanOut);
        }

        [Test]
        public void NothingLeavesItBlackForGood()
        {
            var wait = new StartWait();
            Assert.AreEqual(StartWait.k_MostSeconds, Run(wait, false, false, false, 60f), 0.1f);
            Assert.IsTrue(wait.RanOut);
            // A phone without LiDAR has no real depth to wait for.
            wait = new StartWait();
            Assert.Less(Run(wait, true, true, false, 60f), 3.3f);
            Assert.IsFalse(wait.RanOut);
        }
    }
}
