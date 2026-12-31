using CardboardXR.Demos;
using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    // A demo's log lines reach the session log by its scene's name, with no list of demo tags to keep.
    public class DemoLogTagTests
    {
        [Test]
        public void TagIsTheScenesName()
        {
            Assert.AreEqual("[Portal]", DemoCatalog.Entry.LogTagFor("Assets/_Project/Demos/Portal/Portal.unity"));
            Assert.AreEqual("[Video]", new DemoCatalog.Entry { ScenePath = "Assets/_Project/Demos/Video/Video.unity" }.LogTag);
            Assert.IsNull(new DemoCatalog.Entry().LogTag);
        }

        [Test]
        public void KeptTagsAreKept()
        {
            // A new tag every time: the session log's tags last until scripts reload, through several test runs.
            var tag = $"[LogTagTest {System.Guid.NewGuid():N}]";
            Assert.IsFalse(SessionLog.IsTagged(tag + " Ready"));
            SessionLog.KeepTag(tag);
            SessionLog.KeepTag(tag);
            Assert.IsTrue(SessionLog.IsTagged(tag + " Ready"));
            Assert.IsFalse(SessionLog.IsTagged("Ready " + tag));
        }

        // The same error with every image, 4,000 times in a minute, is a few lines.
        [Test]
        public void RepeatedErrorsAreCounted()
        {
            var written = 0;
            for (var times = 1; times <= 4000; times++)
                written += SessionLog.IsWritten(times) ? 1 : 0;
            Assert.AreEqual(8, written);
            Assert.IsTrue(SessionLog.IsWritten(1000));
            Assert.IsFalse(SessionLog.IsWritten(2000));
        }

        [Test]
        public void CoreTagsAreKeptAndEmptyOnesIgnored()
        {
            SessionLog.KeepTag(null);
            SessionLog.KeepTag("");
            Assert.IsTrue(SessionLog.IsTagged("[Demos] Entering portal"));
            Assert.IsFalse(SessionLog.IsTagged("Untagged line"));
        }
    }
}
