using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class ExposureLimitTests
    {
        const float k_Fifty = 1f / 100f;
        // 30% Motion blur, as in the log of 2026-12-31.
        const float k_Short = 0.005f;

        // A camera as that log has it: with short images it needs several times as much as with long ones. light is what it needs (seconds times gain) with the longest.
        static int Run(ExposureLimit limit, int seconds, System.Func<int, float> light, float flicker = k_Fifty)
        {
            var changes = 0;
            for (var i = 0; i < seconds; i++)
            {
                var time = limit.Seconds(k_Short, flicker);
                var needed = light(i) * Mathf.Pow(0.033f / time, 1.1f);
                var gain = Mathf.Min(5184f, needed / time);
                changes += limit.Update(time, gain, Mathf.Log(needed / time / gain, 2f), k_Short, flicker) ? 1 : 0;
            }
            return changes;
        }

        [Test]
        public void InADarkRoomItGoesLongerAndStays([Values(6.4f, 10f, 15f, 20f, 27f, 60f, 150f)] float light)
        {
            var limit = new ExposureLimit();
            Assert.LessOrEqual(Run(limit, 1200, _ => light), 2);
            Assert.AreEqual(0, Run(limit, 1200, _ => light), "and then nothing changes anymore");
        }

        [Test]
        public void LookingAroundInTheDarkDoesntSendItBackAndForth()
        {
            var limit = new ExposureLimit();
            Assert.LessOrEqual(Run(limit, 1200, i => 14f + 8f * Mathf.Sin(i * 0.3f)), 6);
            Assert.LessOrEqual(Run(new ExposureLimit(), 1200, i => i / 15 % 2 == 0 ? 4f : 20f), 14, "from a lit corner to a dark one every 15 seconds");
        }

        [Test]
        public void OnlyDaylightGetsLessThanOneFlicker()
        {
            var limit = new ExposureLimit();
            Assert.AreEqual(k_Fifty, limit.Seconds(k_Short, k_Fifty), "from the start");
            Run(limit, 60, _ => 6f);
            Assert.GreaterOrEqual(limit.Step, 1, "a lamp");
            limit.Reset();
            Run(limit, 60, _ => 0.05f);
            Assert.AreEqual(k_Short, limit.Seconds(k_Short, k_Fifty));
            Run(limit, 30, _ => 6f);
            Assert.GreaterOrEqual(limit.Step, 1, "indoors again");
        }

        [Test]
        public void EveryLimitIsAWholeNumberOfFlickers([Values("GB", "US")] string region)
        {
            var flicker = ExposureLimit.Flicker(region);
            var limit = new ExposureLimit();
            for (var i = 0; i < 100; i++)
            {
                var flickers = limit.Seconds(k_Short, flicker) / flicker;
                Assert.AreEqual(Mathf.Round(flickers), flickers, 1e-3f);
                Assert.LessOrEqual(limit.Seconds(k_Short, flicker), 0.0334f);
                Run(limit, 1, _ => 500f, flicker);
            }
            Assert.AreEqual(3, limit.Step);
        }

        [Test]
        public void ItComesBackWhenTheLightDoes()
        {
            var limit = new ExposureLimit();
            Run(limit, 60, _ => 100f);
            Assert.AreEqual(3, limit.Step);
            Run(limit, 300, _ => 1f);
            Assert.AreEqual(1, limit.Step);
        }
    }
}
