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
            store.Save("one", new byte[] { 1, 2, 3 }, null, null);
            store.SetScreen(new RoomScreen { name = "Panel", position = new Vector3(1f, 2f, 3f), rotation = Quaternion.identity, size = 60f });

            var again = new RoomStore(m_Folder);
            Assert.IsTrue(again.HasRoom);
            Assert.AreEqual(new byte[] { 1, 2, 3 }, again.ReadMap());
            Assert.IsTrue(again.TryGetScreen("Panel", out var screen));
            Assert.AreEqual(new Vector3(1f, 2f, 3f), screen.position);
            Assert.AreEqual(60f, screen.size);
        }

        [Test]
        public void ANewScanOfAKnownRoomTakesItsPlaceWithItsNameAndScreens()
        {
            var store = new RoomStore(m_Folder);
            store.Save("one", new byte[] { 1 }, null, null);
            store.Rename("one");
            store.SetScreen(new RoomScreen { name = "Panel", position = Vector3.forward, rotation = Quaternion.identity });
            store.Save("two", new byte[] { 2 }, null, new Pose(Vector3.up, Quaternion.Euler(0f, 90f, 0f)));
            Assert.AreEqual(1, store.Rooms.Count);
            Assert.AreEqual("Bedroom", store.Current.name);
            Assert.IsFalse(File.Exists(Path.Combine(m_Folder, "one.map")));
            Assert.IsTrue(store.TryGetScreen("Panel", out var screen));
            Assert.Less(Vector3.Distance(new Vector3(1f, 1f, 0f), screen.position), 1e-4f, "where it was in the real room");
        }

        [Test]
        public void EveryRoomIsKeptAndOneCanBeDeletedWithoutTheOthers()
        {
            var store = new RoomStore(m_Folder);
            store.Save("one", new byte[] { 1 }, new byte[] { 7 }, null);
            store.SetScreen(new RoomScreen { name = "Panel" });
            store.Save("two", new byte[] { 2 }, new byte[] { 8 }, null);
            Assert.AreEqual("two", store.Id);
            Assert.IsFalse(store.TryGetScreen("Panel", out _), "another room's");
            store.Select("one");
            var again = new RoomStore(m_Folder);
            Assert.AreEqual(2, again.Rooms.Count);
            Assert.AreEqual("one", again.Id);
            Assert.AreEqual(new byte[] { 8 }, again.ReadMesh("two"));
            Assert.AreNotEqual(again.Rooms[0].name, again.Rooms[1].name);
            again.Delete("one");
            Assert.AreEqual("two", again.Id);
            Assert.IsFalse(File.Exists(Path.Combine(m_Folder, "one.map")));
            Assert.AreEqual(new byte[] { 2 }, again.ReadMap());
        }

        [Test]
        public void TheOneRoomFromBeforeIsStillThere()
        {
            Directory.CreateDirectory(m_Folder);
            File.WriteAllBytes(Path.Combine(m_Folder, "old.map"), new byte[] { 5 });
            File.WriteAllText(Path.Combine(m_Folder, "room.json"), "{\"id\":\"old\",\"savedAt\":1,\"screens\":[{\"name\":\"Panel\",\"size\":60}]}");
            var store = new RoomStore(m_Folder);
            Assert.AreEqual("old", store.Id);
            Assert.AreEqual("Room 1", store.Current.name);
            store.Save("new", new byte[] { 6 }, null, null);
            var again = new RoomStore(m_Folder);
            Assert.AreEqual(2, again.Rooms.Count);
            again.Select("old");
            Assert.AreEqual(new byte[] { 5 }, again.ReadMap());
            Assert.IsTrue(again.TryGetScreen("Panel", out _));
        }

        [Test]
        public void AListThatCantBeReadCostsNoRoomItsFiles()
        {
            Directory.CreateDirectory(m_Folder);
            File.WriteAllBytes(Path.Combine(m_Folder, "old.map"), new byte[] { 5 });
            File.WriteAllText(Path.Combine(m_Folder, "rooms.json"), "{\"current\":");
            var store = new RoomStore(m_Folder);
            store.Save("new", new byte[] { 6 }, null, null);
            Assert.AreEqual("new", store.Id);
            Assert.IsTrue(File.Exists(Path.Combine(m_Folder, "old.map")));
        }

        [Test]
        public void DeletingLeavesNothing()
        {
            var store = new RoomStore(m_Folder);
            store.Save("one", new byte[] { 1 }, null, null);
            store.Delete("one");
            Assert.IsFalse(store.HasRoom);
            Assert.AreEqual(new[] { "rooms.json" }, Array.ConvertAll(Directory.GetFiles(m_Folder), Path.GetFileName));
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
        public void ItGivesUpSoonerWhereTheShapeCanFindTheRoom()
        {
            var room = new RoomRecognition();
            room.Look(RoomRecognition.k_GiveUpSoonSeconds);
            Assert.AreEqual(RoomState.Looking, Run(room, false, RoomRecognition.k_GiveUpSoonSeconds - 0.5f));
            Assert.AreEqual(RoomState.NotRecognized, Run(room, false, 1f));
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
