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
        public void ItSaysWhatsMissing()
        {
            StringAssert.Contains("Scan your room first", MyRoomDemo.Status(true, false, false, RoomState.None, false, false));
            StringAssert.Contains("iPhone", MyRoomDemo.Status(false, false, false, RoomState.None, false, false));
            StringAssert.Contains("LiDAR", MyRoomDemo.Status(true, true, false, RoomState.Recognized, false, false));
        }
    }
}
