using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    public class PictureWatchTests
    {
        const float k_Frame = 1f / 60f;

        static PictureWatch.Step Run(PictureWatch watch, bool hasNew, bool canCome, float most, out float seconds)
        {
            for (seconds = 0f; seconds < most; seconds += k_Frame)
            {
                var step = watch.Update(hasNew, canCome, k_Frame);
                if (step != PictureWatch.Step.None)
                    return step;
            }
            return PictureWatch.Step.None;
        }

        [Test]
        public void NothingIsDoneWhileItComesOrCant()
        {
            var watch = new PictureWatch();
            Assert.AreEqual(PictureWatch.Step.None, Run(watch, true, true, 30f, out _));
            Assert.AreEqual(PictureWatch.Step.None, Run(watch, false, false, 30f, out _));
            // Back from another app.
            Assert.AreEqual(PictureWatch.Step.None, watch.Update(false, true, 600f));
        }

        [Test]
        public void FirstThePictureThenARThenAgain()
        {
            var watch = new PictureWatch();
            Assert.AreEqual(PictureWatch.Step.Picture, Run(watch, false, true, 60f, out var seconds));
            Assert.AreEqual(PictureWatch.k_PictureSeconds, seconds, 0.05f);
            Assert.AreEqual(PictureWatch.Step.Session, Run(watch, false, true, 60f, out seconds));
            Assert.AreEqual(PictureWatch.k_SessionSeconds, seconds, 0.05f);
            Assert.AreEqual(PictureWatch.Step.Session, Run(watch, false, true, 60f, out seconds));
            Assert.AreEqual(PictureWatch.k_AgainSeconds, seconds, 0.05f);
            watch.Update(true, true, k_Frame);
            Assert.AreEqual(PictureWatch.Step.Picture, Run(watch, false, true, 60f, out _), "from the start the next time");
        }
    }
}
