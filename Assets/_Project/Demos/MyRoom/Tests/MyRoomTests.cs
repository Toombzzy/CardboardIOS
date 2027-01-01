using CardboardXR.Stereo;
using NUnit.Framework;

namespace CardboardXR.Demos.MyRoom.Tests
{
    public class MyRoomTests
    {
        [Test]
        public void ItOnlyInvitesWalkingWhenTheRoomIsLinedUp()
        {
            StringAssert.Contains("where the real ones are", MyRoomDemo.Status(true, true, true, RoomState.Recognized, true, true));
            StringAssert.Contains("don't walk", MyRoomDemo.Status(true, true, true, RoomState.Looking, true, false));
            StringAssert.Contains("don't walk", MyRoomDemo.Status(true, true, true, RoomState.NotRecognized, true, false));
        }

        [Test]
        public void TheListSaysWhichRoomTheUserIsIn()
        {
            var day = new System.DateTime(2026, 12, 24);
            StringAssert.Contains("you're here", MyRoomDemo.RowLabel("Bedroom", day, true, true));
            StringAssert.Contains("showing", MyRoomDemo.RowLabel("Kitchen", day, false, true));
            StringAssert.DoesNotContain("showing", MyRoomDemo.RowLabel("Kitchen", day, false, false));
        }

        [Test]
        public void OneButtonShowsTheTidyCopyThenTheScanThenNeither()
        {
            Assert.AreEqual("Tidy copy", MyRoomDemo.CompareLabel(false, false));
            Assert.AreEqual("Raw scan", MyRoomDemo.CompareLabel(true, true));
            Assert.AreEqual("Hide", MyRoomDemo.CompareLabel(true, false));
        }

        [Test]
        public void ItSaysHowWellTheRoomFitsOnlyWhenThatWasJustChecked()
        {
            StringAssert.Contains("91%", MyRoomDemo.CompareStatus(true, false, 0.91f, 0.012f, 1f));
            StringAssert.Contains("tidy copy", MyRoomDemo.CompareStatus(true, false, 0.91f, 0.012f, 1f));
            StringAssert.Contains("Look around", MyRoomDemo.CompareStatus(false, false, 0.91f, 0.012f, 30f));
            StringAssert.Contains("ready", MyRoomDemo.CompareStatus(false, true, 0.91f, 0.012f, 1f));
        }

        [Test]
        public void ItAsksOnlyAboutGapsThatWerentAnswered()
        {
            var gaps = new[] { new RoomGap(), new RoomGap { choice = GapChoice.Fill }, new RoomGap { choice = GapChoice.LeaveOpen }, new RoomGap() };
            Assert.AreEqual(2, GapCards.Unanswered(gaps));
            StringAssert.Contains("2 orange places", MyRoomDemo.GapStatus(2, true));
            StringAssert.Contains("One orange place", MyRoomDemo.GapStatus(1, true));
            StringAssert.DoesNotContain("don't walk", MyRoomDemo.GapStatus(1, true));
            StringAssert.Contains("don't walk", MyRoomDemo.GapStatus(1, false));
        }

        [Test]
        public void ItSaysWhatsMissing()
        {
            StringAssert.Contains("Scan your room first", MyRoomDemo.Status(true, false, false, RoomState.None, false, false));
            StringAssert.Contains("iPhone", MyRoomDemo.Status(false, false, false, RoomState.None, false, false));
            StringAssert.Contains("LiDAR", MyRoomDemo.Status(true, true, false, RoomState.Recognized, false, false));
        }
    }
}
