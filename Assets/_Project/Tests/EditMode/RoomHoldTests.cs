using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class RoomHoldTests
    {
        const float k_Frame = 1f / 60f;
        static readonly Pose k_Room = new(new Vector3(1f, -1.5f, 2f), Quaternion.Euler(0f, 30f, 0f));
        static readonly Pose k_Cube = new(new Vector3(0.4f, -0.7f, 1.1f), Quaternion.Euler(0f, 75f, 0f));

        static RoomHold Resting(Pose at)
        {
            var hold = new RoomHold();
            for (var t = 0f; t < RoomHold.k_RestSeconds + 0.1f; t += k_Frame)
                hold.Update(at, true, "a", k_Room, false, 0f, k_Frame, out _);
            Assert.IsTrue(hold.IsHeld);
            return hold;
        }

        [Test]
        public void AnchorDriftIsUndone()
        {
            var hold = Resting(k_Cube);
            // AR corrects its map, and takes the anchor with it.
            var drifted = new Pose(k_Cube.position + new Vector3(0.06f, 0f, -0.03f), k_Cube.rotation * Quaternion.Euler(0f, 4f, 0f));
            Assert.IsTrue(hold.Update(drifted, true, "a", k_Room, false, 0f, k_Frame, out var place));
            Assert.Less(Vector3.Distance(k_Cube.position, place.position), 1e-4f);
            Assert.Less(Quaternion.Angle(k_Cube.rotation, place.rotation), 0.1f);
            Assert.IsTrue(RoomHold.IsOff(drifted, place));
            Assert.IsFalse(RoomHold.IsOff(k_Cube, place));
        }

        [Test]
        public void ItGoesWhereTheRoomGoes()
        {
            var hold = Resting(k_Cube);
            var turn = new Pose(new Vector3(0.5f, 0f, 0.2f), Quaternion.Euler(0f, 90f, 0f));
            Assert.IsTrue(hold.Update(k_Cube, true, "a", k_Room.GetTransformedBy(turn), false, 0f, k_Frame, out var place));
            Assert.Less(Vector3.Distance(k_Cube.GetTransformedBy(turn).position, place.position), 1e-4f);
        }

        [Test]
        public void NothingIsHeldBeforeItRests()
        {
            var hold = new RoomHold();
            // Let go in the air: falling, though it starts from standstill.
            Assert.IsFalse(hold.Update(k_Cube, true, "a", k_Room, false, 0f, k_Frame, out _));
            for (var speed = 0.1f; speed < 0.24f; speed += 0.01f)
                Assert.IsFalse(hold.Update(k_Cube, true, "a", k_Room, false, speed, k_Frame, out _));
            Assert.IsFalse(hold.IsHeld);
        }

        [TestCase(true, 0f)]
        [TestCase(false, 0.5f)]
        public void CarryingOrKnockingLetsGo(bool carried, float speed)
        {
            var hold = Resting(k_Cube);
            Assert.IsFalse(hold.Update(k_Cube, true, "a", k_Room, carried, speed, k_Frame, out _));
            Assert.IsFalse(hold.IsHeld);
        }

        [Test]
        public void ItComesBackWhenTheRoomIsKnownAgain()
        {
            var hold = Resting(k_Cube);
            var away = new Pose(k_Cube.position + Vector3.right, k_Cube.rotation);
            for (var i = 0; i < 100; i++)
                Assert.IsFalse(hold.Update(away, false, "a", k_Room, false, 0f, k_Frame, out _));
            Assert.IsTrue(hold.Update(away, true, "a", k_Room, false, 0f, k_Frame, out var place));
            Assert.Less(Vector3.Distance(k_Cube.position, place.position), 1e-4f);
        }

        [Test]
        public void AnotherRoomDoesNotTakeIt()
        {
            var hold = Resting(k_Cube);
            Assert.IsFalse(hold.Update(k_Cube, true, "b", Pose.identity, false, 0f, k_Frame, out _));
        }
    }
}
