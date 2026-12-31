using System.Collections.Generic;
using CardboardXR.Demos;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Virtual things among the room's real surfaces: a floor with a table on it, as a scanned room has them.
    public class RoomObjectTests
    {
        readonly List<Object> m_Made = new();
        Mesh m_Room;

        T Made<T>(T made) where T : Object
        {
            m_Made.Add(made);
            return made;
        }

        // A floor of 4 by 4 m, a table 0.6 m high across the middle that leaves a way around at one side, and a wall behind.
        [SetUp]
        public void SetUp()
        {
            var parts = new List<CombineInstance>();
            void Box(Vector3 middle, Vector3 size)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                parts.Add(new CombineInstance { mesh = cube.GetComponent<MeshFilter>().sharedMesh, transform = Matrix4x4.TRS(middle, Quaternion.identity, size) });
                Object.DestroyImmediate(cube);
            }
            Box(new Vector3(0f, -0.05f, 0f), new Vector3(4f, 0.1f, 4f));
            Box(new Vector3(-0.5f, 0.3f, 0f), new Vector3(3f, 0.6f, 0.6f));
            m_Room = Made(new Mesh { name = "Room" });
            m_Room.CombineMeshes(parts.ToArray());
            var room = Made(new GameObject("Room") { layer = RoomSurfaces.k_RoomLayer });
            room.AddComponent<MeshCollider>().sharedMesh = m_Room;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var made in m_Made)
                Object.DestroyImmediate(made);
            m_Made.Clear();
        }

        Collider Cube(Vector3 at)
        {
            var cube = Made(GameObject.CreatePrimitive(PrimitiveType.Cube));
            cube.transform.position = at;
            cube.transform.localScale = Vector3.one * 0.1f;
            Physics.SyncTransforms();
            return cube.GetComponent<Collider>();
        }

        [Test]
        public void WhatsLetGoOfInsideATableComesOutOnTop()
        {
            var eyes = new Vector3(0f, 1.5f, -1f);
            var free = RoomSurfaces.Free(Cube(new Vector3(-0.3f, 0.52f, 0f)), eyes);
            Assert.GreaterOrEqual(free.y, 0.6f + 0.049f, $"at {free}");
            Assert.Less(Vector3.Distance(free, new Vector3(-0.3f, 0.65f, 0f)), 0.12f);
            // Partly in it.
            free = RoomSurfaces.Free(Cube(new Vector3(0f, 0.62f, 0f)), eyes);
            Assert.AreEqual(0.65f, free.y, 0.01f);
            // In the air, resting, or put under the table on purpose, it stays.
            foreach (var at in new[] { new Vector3(0f, 1f, 0f), new Vector3(0f, 0.651f, 0f), new Vector3(1.6f, 0.051f, 0f) })
                Assert.Less(Vector3.Distance(at, RoomSurfaces.Free(Cube(at), eyes)), 0.004f, at.ToString());
        }

        [Test]
        public void TheShadowIsOnTheSurfaceUnderneathAndFadesWithHeight()
        {
            var shadow = new ContactShadow();
            var cube = Cube(new Vector3(0f, 0.8f, 0f));
            try
            {
                shadow.Update(cube.transform, cube, 0f);
                Assert.IsTrue(shadow.IsShown);
                Assert.AreEqual(0.6f, shadow.Patch.position.y, 0.005f, "the table's top, not the floor");
                cube.transform.position = new Vector3(0f, 2.5f, 0f);
                Physics.SyncTransforms();
                shadow.Update(cube.transform, cube, 1f);
                Assert.IsFalse(shadow.IsShown, "too high");
            }
            finally
            {
                shadow.Dispose();
            }
            Assert.Greater(ContactShadow.At(0f).dark, ContactShadow.At(0.2f).dark);
            Assert.Less(ContactShadow.At(0f).wide, ContactShadow.At(0.2f).wide);
            Assert.AreEqual(0f, ContactShadow.At(ContactShadow.k_Highest).dark);
        }

        [Test]
        public void TheWayLeadsAroundTheFurniture()
        {
            using var paths = new RoomPaths(m_Room, atOnce: true);
            Assert.IsTrue(paths.IsReady);
            var corners = new List<Vector3>();
            Assert.IsTrue(paths.TryFind(new Vector3(-0.5f, 0f, -1f), new Vector3(-0.5f, 0f, 1f), corners));
            Assert.Greater(corners.Count, 1);
            Assert.IsTrue(corners.Exists(at => at.x > 1f), "by the open side");
            Assert.IsTrue(corners.TrueForAll(at => at.y < 0.1f), "on the floor");
            // The table's top is a place too, but not one to walk up to.
            Assert.IsTrue(paths.TryNearest(new Vector3(0f, 0.62f, 0f), out var top));
            Assert.AreEqual(0.6f, top.y, 0.05f);
            Assert.IsFalse(paths.TryFind(new Vector3(-0.5f, 0f, -1f), top, corners));
        }

        [Test]
        public void AFigureWalksThereAndStopsAtAnEdge()
        {
            var figure = Made(new GameObject("Figure"));
            figure.transform.position = new Vector3(-1f, 0f, -1.5f);
            var walker = figure.AddComponent<RoomWalker>();
            typeof(RoomWalker).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(walker, null);
            var arrived = 0;
            walker.Arrived += () => arrived++;
            var to = new Vector3(0.5f, 0f, -1.2f);
            Assert.IsTrue(walker.WalkTo(to));
            var fastest = 0f;
            for (var i = 0; i < 1200 && arrived == 0; i++)
            {
                var before = figure.transform.position;
                walker.Step(1f / 60f);
                fastest = Mathf.Max(fastest, walker.Speed);
                Assert.Less(Vector3.Distance(before, figure.transform.position), 0.01f, "never a jump");
            }
            Assert.AreEqual(1, arrived);
            Assert.Less(Vector3.Distance(to, figure.transform.position), 0.03f);
            Assert.AreEqual(0.3f, fastest, 0.02f);
            // Off the end of the floor there's nothing to walk on.
            walker.WalkTo(new Vector3(0.5f, 0f, -4f));
            for (var i = 0; i < 1200 && arrived == 1; i++)
                walker.Step(1f / 60f);
            Assert.AreEqual(2, arrived);
            Assert.AreEqual(-2f, figure.transform.position.z, 0.03f);
            Assert.AreEqual(0f, figure.transform.position.y, 0.01f);
        }

        [Test]
        public void OnlyAQuickHandPushes()
        {
            Assert.IsFalse(HandTouch.Pushes(false, 0.3f), "reaching for something");
            Assert.IsTrue(HandTouch.Pushes(false, 0.8f));
            Assert.IsTrue(HandTouch.Pushes(true, 0.3f), "until it's still");
            Assert.IsFalse(HandTouch.Pushes(true, 0.1f));
        }

        [Test]
        public void AHandIsOnlyDrawnOverWindowsBehindIt()
        {
            Assert.IsTrue(HandOverWindows.IsNearer(0.5f, 1f, false));
            Assert.IsFalse(HandOverWindows.IsNearer(1.2f, 1f, false));
            Assert.IsFalse(HandOverWindows.IsNearer(0.97f, 1f, false), "too close to tell");
            Assert.IsTrue(HandOverWindows.IsNearer(0.97f, 1f, true), "so it doesn't go on and off");
        }
    }
}
