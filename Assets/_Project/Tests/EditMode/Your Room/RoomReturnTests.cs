using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class RoomReturnTests
    {
        const float k_Frame = 1f / 60f;
        static readonly Pose k_Anchor = new(new Vector3(0.3f, 1.4f, 0.2f), Quaternion.Euler(0f, 25f, 0f));
        static readonly Vector3 k_Eyes = new(1f, 1.6f, -2f);

        static void Run(RoomReturn room, Pose sessionToWorld, Pose anchor, float seconds, bool trusted = true)
        {
            for (var t = 0f; t < seconds; t += k_Frame)
                room.Update(sessionToWorld, anchor, k_Eyes, trusted, k_Frame);
        }

        static RoomReturn Settled(Pose sessionToWorld)
        {
            var room = new RoomReturn();
            Run(room, sessionToWorld, k_Anchor, RoomReturn.k_SettleSeconds + 1f);
            Assert.IsTrue(room.IsSettled);
            Assert.IsFalse(room.IsReturning);
            return room;
        }

        // The mapping moved and turned about the eyes as HeadPoseFusion does it, by what the return asks for.
        static Pose Apply(RoomReturn room, Pose map)
        {
            var eyes = map.position + map.rotation * k_Eyes;
            var rotation = Quaternion.Euler(0f, room.Turn, 0f) * map.rotation;
            return new Pose(eyes + room.Way - rotation * k_Eyes, rotation);
        }

        [Test]
        public void OnlyWhatIsFarOffMovesInPlainSight()
        {
            Assert.IsFalse(HeadPoseFusion.GoesAtOnce(0.12f, 3f));
            Assert.IsTrue(HeadPoseFusion.GoesAtOnce(0.6f, 0f));
            Assert.IsTrue(HeadPoseFusion.GoesAtOnce(0f, -25f));
        }

        [Test]
        public void WalkingAwayForgetsWhatWasSeen()
        {
            Assert.IsFalse(RoomMemory.IsElsewhere(Vector3.one, Vector3.one + Vector3.right * 0.05f));
            Assert.IsTrue(RoomMemory.IsElsewhere(Vector3.one, Vector3.one + Vector3.back * 0.2f));
        }

        [Test]
        public void WhatAJumpLeftIsPutRightInFullHeadingToo()
        {
            var right = new Pose(new Vector3(0.5f, 0.1f, 1f), Quaternion.Euler(0f, 70f, 0f));
            var room = Settled(right);
            var left = new Pose(new Vector3(0.9f, 0.1f, 0.7f), Quaternion.Euler(0f, 58f, 0f));
            Run(room, left, k_Anchor, 0.1f);
            Assert.AreEqual(12f, room.Turn, 0.01f);
            var back = Apply(room, left);
            Assert.Less(Vector3.Distance(right.position, back.position), 1e-3f);
            Assert.Less(Quaternion.Angle(right.rotation, back.rotation), 0.05f);
        }

        [Test]
        public void TheScannedRoomsOriginDoesAsWellAsAnAnchor()
        {
            // RoomAnchor gives AR's own origin once the scan is recognized. It never moves, and may be far from the eyes.
            var right = new Pose(new Vector3(-3f, 0.1f, 4f), Quaternion.Euler(0f, -40f, 0f));
            var room = new RoomReturn();
            Run(room, right, Pose.identity, RoomReturn.k_SettleSeconds + 1f);
            var left = new Pose(new Vector3(-2.8f, 0.1f, 4.1f), Quaternion.Euler(0f, -43f, 0f));
            Run(room, left, Pose.identity, 0.1f);
            Assert.IsTrue(room.IsReturning);
            var back = Apply(room, left);
            Assert.Less(Vector3.Distance(right.position, back.position), 1e-3f);
            Assert.Less(Quaternion.Angle(right.rotation, back.rotation), 0.05f);
        }

        [Test]
        public void ARTurningItsOwnSpaceIsFollowedByTheAnchor()
        {
            var room = Settled(Pose.identity);
            // The same real spot has new coordinates, and the view carried on with the old mapping.
            var moved = new Pose(k_Anchor.position + new Vector3(0.4f, 0f, 0f), k_Anchor.rotation);
            Run(room, Pose.identity, moved, 1f);
            Assert.IsFalse(room.IsReturning, "not until AR has been steady for a while");
            Run(room, Pose.identity, moved, RoomReturn.k_SettleSeconds);
            Assert.IsTrue(room.IsReturning);
            Assert.AreEqual(-0.4f, room.Way.x, 1e-3f);
        }

        [Test]
        public void NothingIsPutRightWhileARIsUnsure()
        {
            var room = Settled(Pose.identity);
            var off = new Pose(new Vector3(0.3f, 0f, 0f), Quaternion.identity);
            Run(room, off, k_Anchor, 20f, trusted: false);
            Assert.IsFalse(room.IsReturning);
            // An anchor still on the move isn't to be believed either.
            for (var t = 0f; t < 10f; t += k_Frame)
                room.Update(off, new Pose(k_Anchor.position + new Vector3(0.1f * t, 0f, 0f), k_Anchor.rotation), k_Eyes, true, k_Frame);
            Assert.IsFalse(room.IsReturning);
        }

        [Test]
        public void RecenteringIsKept()
        {
            var room = Settled(Pose.identity);
            var recentered = new Pose(new Vector3(2f, 0f, 1f), Quaternion.Euler(0f, 120f, 0f));
            room.Accept(recentered);
            Run(room, recentered, k_Anchor, 10f);
            Assert.IsFalse(room.IsReturning);
            Assert.Less(room.Way.magnitude, 1e-3f);
        }

        [Test]
        public void LockedToARItOnlyMovesForWhatIsPlainlyOff()
        {
            var room = new RoomReturn(0.05f, 2f);
            Run(room, Pose.identity, k_Anchor, RoomReturn.k_SettleSeconds + 1f);
            Run(room, new Pose(new Vector3(0.04f, 0f, 0f), Quaternion.identity), k_Anchor, 10f);
            Assert.IsFalse(room.IsReturning, "as much as a scan's place wavers");
            Run(room, new Pose(new Vector3(0.2f, 0f, 0f), Quaternion.identity), k_Anchor, 0.1f);
            Assert.IsTrue(room.IsReturning);
            // AR putting its place right is the same space; a restart isn't. And the floor is met again only if it was wrong.
            Assert.IsFalse(HeadPoseFusion.IsOtherSpace(new Vector3(0.4f, 0f, 0.3f), 5f));
            Assert.IsTrue(HeadPoseFusion.IsOtherSpace(new Vector3(2f, 0f, 0f), 0f));
            Assert.IsTrue(HeadPoseFusion.IsOtherSpace(Vector3.zero, -90f));
            Assert.IsFalse(HeadPoseFusion.IsFloorWrong(0.04f));
            Assert.IsTrue(HeadPoseFusion.IsFloorWrong(-0.5f));
        }

        [Test]
        public void ALittleIsLeftAlone()
        {
            var room = Settled(Pose.identity);
            Run(room, new Pose(new Vector3(0.01f, 0f, 0f), Quaternion.identity), k_Anchor, 10f);
            Assert.IsFalse(room.IsReturning);
        }
    }
}
