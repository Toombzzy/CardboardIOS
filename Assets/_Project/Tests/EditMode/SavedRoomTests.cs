using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo.Tests
{
    public class SavedRoomTests
    {
        string m_Folder;

        [SetUp]
        public void SetUp() => m_Folder = Path.Combine(Path.GetTempPath(), "RoomTest" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_Folder))
                Directory.Delete(m_Folder, true);
        }

        [Test]
        public void ItsKeptOutOfDocumentsOnAnIPhone()
        {
            var folder = RoomStore.FolderFor("/app/Documents", true).Replace('\\', '/');
            Assert.AreEqual("/app/Library/Application Support/Room", folder);
        }

        [Test]
        public void ARoomAndItsScreensAreThereAfterARestart()
        {
            var store = new RoomStore(m_Folder);
            Assert.IsFalse(store.HasRoom);
            store.Save("one", new byte[] { 1, 2, 3 }, null, false);
            store.SetScreen(new RoomScreen { name = "Panel", position = new Vector3(1f, 2f, 3f), rotation = Quaternion.identity, size = 60f });

            var again = new RoomStore(m_Folder);
            Assert.IsTrue(again.HasRoom);
            Assert.AreEqual(new byte[] { 1, 2, 3 }, again.ReadMap());
            Assert.IsTrue(again.TryGetScreen("Panel", out var screen));
            Assert.AreEqual(new Vector3(1f, 2f, 3f), screen.position);
            Assert.AreEqual(60f, screen.size);
        }

        [Test]
        public void ANewScanReplacesTheOldAndKeepsScreensOnlyInTheSameAxes()
        {
            var store = new RoomStore(m_Folder);
            store.Save("one", new byte[] { 1 }, null, false);
            store.SetScreen(new RoomScreen { name = "Panel" });
            store.Save("two", new byte[] { 2 }, null, true);
            Assert.IsTrue(store.TryGetScreen("Panel", out _));
            Assert.IsFalse(File.Exists(Path.Combine(m_Folder, "one.map")));
            store.Save("three", new byte[] { 3 }, null, false);
            Assert.IsFalse(store.TryGetScreen("Panel", out _));
            Assert.AreEqual(new byte[] { 3 }, new RoomStore(m_Folder).ReadMap());
        }

        [Test]
        public void DeletingLeavesNothing()
        {
            var store = new RoomStore(m_Folder);
            store.Save("one", new byte[] { 1 }, null, false);
            store.Delete();
            Assert.IsFalse(store.HasRoom);
            Assert.IsEmpty(Directory.GetFiles(m_Folder));
            Assert.IsNull(store.ReadMap());
        }

        [Test]
        public void ADamagedFileIsNoRoom()
        {
            Directory.CreateDirectory(m_Folder);
            File.WriteAllText(Path.Combine(m_Folder, "room.json"), "{\"id\":\"gone\"}");
            Assert.IsFalse(new RoomStore(m_Folder).HasRoom);
        }

        static RoomState Run(RoomRecognition room, bool tracking, float seconds)
        {
            for (var t = 0f; t < seconds; t += 0.1f)
                room.Update(tracking, 0.1f);
            return room.State;
        }

        [Test]
        public void TheRoomIsRecognizedOnceArTracksAgain()
        {
            var room = new RoomRecognition();
            room.Look();
            Assert.AreEqual(RoomState.Looking, Run(room, true, 1f), "still tracking from before");
            Assert.AreEqual(RoomState.Looking, Run(room, false, 5f));
            Assert.AreEqual(RoomState.Recognized, Run(room, true, 1f));
        }

        [Test]
        public void ItGivesUpAfterFifteenSecondsButNotForTimeAway()
        {
            var room = new RoomRecognition();
            room.Look();
            room.Update(false, 600f);
            Assert.AreEqual(RoomState.Looking, room.State);
            Assert.AreEqual(RoomState.Looking, Run(room, false, 14f));
            Assert.AreEqual(RoomState.NotRecognized, Run(room, false, 2f));
        }

        [Test]
        public void ItCanBeSavedOnlyOnceTheRoomIsKnownWell()
        {
            Assert.IsFalse(RoomScanAdvice.CanSave(true, RoomMapping.Mapped, 2f));
            Assert.IsTrue(RoomScanAdvice.CanSave(true, RoomMapping.Mapped, 12f));
            Assert.IsFalse(RoomScanAdvice.CanSave(false, RoomMapping.Mapped, 12f));
            Assert.IsFalse(RoomScanAdvice.CanSave(true, RoomMapping.Extending, 12f));
            Assert.IsTrue(RoomScanAdvice.CanSave(true, RoomMapping.Extending, 60f));
            Assert.IsFalse(RoomScanAdvice.CanSave(true, RoomMapping.Limited, 60f));
            StringAssert.Contains("dark", RoomScanAdvice.Text(false, NotTrackingReason.InsufficientLight, RoomMapping.None, 0f));
        }

        [Test]
        public void APlaceInTheRoomComesBackWhenTheWorldIsElsewhere()
        {
            var world = new Pose(new Vector3(1f, 0.2f, 2f), Quaternion.Euler(0f, 30f, 0f));
            var before = new Pose(new Vector3(0.5f, -0.1f, 0f), Quaternion.Euler(0f, 70f, 0f));
            var inRoom = SavedRoom.InRoom(world, before);
            var back = inRoom.GetTransformedBy(before);
            Assert.Less(Vector3.Distance(world.position, back.position), 1e-4f);
            Assert.Less(Quaternion.Angle(world.rotation, back.rotation), 0.1f);
        }
    }
}
