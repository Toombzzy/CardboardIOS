using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class RoomMeshTests
    {
        // A floor of small squares, as a scan's: every triangle's points are its own, so nothing is joined.
        static RoomMesh Floor(float size, float step, float height = 0f)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            var n = Mathf.RoundToInt(size / step);
            for (var x = 0; x < n; x++)
            {
                for (var z = 0; z < n; z++)
                {
                    var a = new Vector3(x * step, height, z * step);
                    foreach (var p in new[] { a, a + Vector3.forward * step, a + Vector3.right * step, a + Vector3.right * step, a + Vector3.forward * step, a + new Vector3(step, 0f, step) })
                    {
                        triangles.Add(points.Count);
                        points.Add(p);
                    }
                }
            }
            return new RoomMesh(points.ToArray(), triangles.ToArray());
        }

        [Test]
        public void SimplifyingKeepsTheRoomsSizeWithFarFewerTriangles()
        {
            var scan = Floor(4f, 0.03f);
            var simple = scan.Simplified();
            Assert.Less(simple.Triangles.Length, scan.Triangles.Length / 2);
            Assert.Less(simple.Points.Length, simple.Triangles.Length / 3, "the pieces are joined");
            var bounds = new Bounds(simple.Points[0], Vector3.zero);
            foreach (var p in simple.Points)
                bounds.Encapsulate(p);
            Assert.AreEqual(4f, bounds.size.x, 0.1f);
            Assert.AreEqual(4f, bounds.size.z, 0.1f);
        }

        // A floor with a step every 8 cm in its first meter, 3 cm high, as a rough thing on it would have.
        [Test]
        public void DetailIsKeptWhereThereIsAny()
        {
            var scan = Floor(3f, 0.025f);
            for (var i = 0; i < scan.Points.Length; i++)
            {
                var p = scan.Points[i];
                if (p.x < 1f && p.z < 1f)
                    scan.Points[i].y = Mathf.Floor((p.x + 0.001f) / 0.075f) % 2f * 0.03f;
            }
            var simple = scan.Simplified();
            int rough = 0, flat = 0;
            float lowest = 1f, highest = 0f;
            foreach (var p in simple.Points)
            {
                if (p.x < 0.9f && p.z < 0.9f)
                {
                    rough++;
                    lowest = Mathf.Min(lowest, p.y);
                    highest = Mathf.Max(highest, p.y);
                }
                else if (p.x is > 1.1f and < 2f && p.z is > 1.1f and < 2f)
                {
                    flat++;
                }
            }
            Assert.Greater(rough, 4 * flat);
            Assert.AreEqual(0.03f, highest - lowest, 0.002f, "as high as it was");
        }

        [Test]
        public void AFloorWithFewPointsIsStillTheFloor()
        {
            var floor = Floor(4f, 0.5f, -1.4f);
            var table = Floor(1f, 0.02f, -0.7f);
            var points = new List<Vector3>(floor.Points);
            var triangles = new List<int>(floor.Triangles);
            foreach (var i in table.Triangles)
                triangles.Add(points.Count + i);
            points.AddRange(table.Points);
            Assert.AreEqual(-1.4f, new RoomMesh(points.ToArray(), triangles.ToArray()).FloorHeight(), 1e-3f);
        }

        [Test]
        public void ABigRoomIsMadeSimpleEnough()
        {
            Assert.LessOrEqual(Floor(6f, 0.04f).Simplified(1000).Triangles.Length / 3, 1000);
        }

        [Test]
        public void ItComesBackFromItsFileOnlyForItsOwnRoom()
        {
            var room = Floor(0.4f, 0.1f, 0.5f);
            var bytes = room.ToBytes("one");
            var again = RoomMesh.FromBytes(bytes, "one");
            Assert.AreEqual(room.Points, again.Points);
            Assert.AreEqual(room.Triangles, again.Triangles);
            Assert.IsNull(RoomMesh.FromBytes(bytes, "two"));
            Assert.IsNull(RoomMesh.FromBytes(bytes[..^5], "one"), "cut short");
            Assert.IsNull(RoomMesh.FromBytes(new byte[] { 1, 2 }, "one"));
            Assert.IsNull(RoomMesh.FromBytes(null, "one"));
        }

        [Test]
        public void TheFloorIsFoundUnderAFewStrayPoints()
        {
            var points = new List<Vector3>(Floor(2f, 0.1f, -1.3f).Points) { new Vector3(0f, -4f, 0f) };
            for (var i = 0; i < 500; i++)
                points.Add(new Vector3(0f, i * 0.002f, 0f));
            Assert.AreEqual(-1.3f, new RoomMesh(points.ToArray(), Array.Empty<int>()).FloorHeight(), 1e-3f);
        }

        [Test]
        public void TheShapeIsSavedBesideTheMapAndGoesWithIt()
        {
            var folder = Path.Combine(Path.GetTempPath(), "RoomMeshTest" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new RoomStore(folder);
                store.Save("one", new byte[] { 1 }, new byte[] { 7, 8 }, null);
                var again = new RoomStore(folder);
                Assert.AreEqual("one", again.MeshId);
                Assert.AreEqual(new byte[] { 7, 8 }, again.ReadMesh(again.Id));
                again.Save("two", new byte[] { 2 }, null, Pose.identity);
                Assert.IsNull(again.MeshId);
                Assert.IsNull(again.ReadMesh(again.Id));
                Assert.AreEqual(2, Directory.GetFiles(folder).Length, "the old shape is gone");
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Test]
        public void TheTidyShapeIsKeptWithItsRoomOnly()
        {
            var folder = Path.Combine(Path.GetTempPath(), "RoomMeshTest" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new RoomStore(folder);
                store.Save("one", new byte[] { 1 }, new byte[] { 7, 8 }, null);
                Assert.IsNull(store.ReadTidy("one"));
                store.SaveTidy("one", new byte[] { 9 });
                Assert.AreEqual(new byte[] { 9 }, new RoomStore(folder).ReadTidy("one"));
                Assert.AreEqual(new byte[] { 7, 8 }, store.ReadMesh("one"), "the scan is as it was");
                store.Delete("one");
                store.SaveTidy("one", new byte[] { 9 });
                Assert.IsNull(store.ReadTidy("one"));
                Assert.IsEmpty(Directory.GetFiles(folder, "one.*"), "nothing of a deleted room is left");
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Test]
        public void HidingBehindFurnitureIsOffUnlessAskedFor() => Assert.AreEqual(0f, VisionSettings.HideBehind.Default);

        // A floor that faces up in Unity does in a CAD program too.
        [Test]
        public void A3DFileFacesTheRightWayAndIsInMeters()
        {
            var mesh = new RoomMesh(new[] { new Vector3(0f, 1.5f, 0f), new Vector3(0f, 1.5f, 2f), new Vector3(3f, 1.5f, 0f) }, new[] { 0, 1, 2 });
            Assert.Greater(Vector3.Cross(mesh.Points[1] - mesh.Points[0], mesh.Points[2] - mesh.Points[0]).y, 0f);
            using var into = new System.IO.StringWriter();
            mesh.WriteObj(into);
            StringAssert.Contains("v -3.0000 1.5000 0.0000\n", into.ToString());
            StringAssert.Contains("f 1 3 2\n", into.ToString());
            Assert.AreEqual("Kitchen 1-2.obj", SavedRoom.ObjName("Kitchen 1/2 "));
        }
    }
}
