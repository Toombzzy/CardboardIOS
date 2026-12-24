using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    public class StabilityTests
    {
        [Test]
        public void NothingMovingIsSteady()
        {
            var record = new StabilityRecord();
            Assert.AreEqual("Steady", record.Tracking(10f));
            Assert.AreEqual("Not moved", record.Screens(10f));
        }

        [Test]
        public void EventsAreCountedWithTheBiggest()
        {
            var record = new StabilityRecord();
            record.Add(StabilityEvent.Jump, 0.05f, 1f);
            record.Add(StabilityEvent.Jump, 0.14f, 2f);
            record.Add(StabilityEvent.Lost, 0f, 3f);
            record.Add(StabilityEvent.ScreenMoved, 0f, 4f);
            Assert.AreEqual("2 jumps up to 14 cm, 1 loss, 0 shifts", record.Tracking(5f));
            Assert.AreEqual("1 move, 0 resizes, 0 recenters", record.Screens(5f));
        }

        [Test]
        public void OldEventsAreForgotten()
        {
            var record = new StabilityRecord();
            record.Add(StabilityEvent.Jump, 0.5f, 0f);
            record.Add(StabilityEvent.Jump, 0.1f, 200f);
            Assert.AreEqual(1, record.Count(StabilityEvent.Jump, StabilityRecord.k_WindowSeconds + 1f, out var largest));
            Assert.AreEqual(0.1f, largest);
            for (var i = 0; i < 1000; i++)
                record.Add(StabilityEvent.Lost, 0f, 201f);
            Assert.AreEqual(256, record.Count(StabilityEvent.Lost, 202f, out _));
        }
    }
}
