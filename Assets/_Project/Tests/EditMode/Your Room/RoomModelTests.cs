using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CardboardXR.Stereo.Tests
{
    // A room 4 m by 5 under a pitched roof, scanned as badly as rooms are: bumps, holes, a table seen only from above, and things seen through a window.
    public class RoomModelTests
    {
        const float k_Wide = 4f, k_Long = 5f, k_Eaves = 2.2f, k_Ridge = 3.4f, k_Table = 0.74f;
        readonly List<Vector3> m_Points = new();
        readonly List<int> m_Triangles = new();
        System.Random m_Random;

        [SetUp]
        public void SetUp()
        {
            m_Points.Clear();
            m_Triangles.Clear();
            m_Random = new System.Random(7);
        }

        // A flat sheet of triangles that face u x v, with bumps, but for where there's a hole.
        void Sheet(Vector3 from, Vector3 u, Vector3 v, Func<Vector3, bool> hole = null, float step = 0.05f)
        {
            int across = Mathf.RoundToInt(u.magnitude / step), up = Mathf.RoundToInt(v.magnitude / step), first = m_Points.Count;
            float Noise() => (float)(m_Random.NextDouble() + m_Random.NextDouble() - 1.0) * 0.008f;
            for (var i = 0; i <= across; i++)
                for (var j = 0; j <= up; j++)
                    m_Points.Add(from + u * i / across + v * j / up + new Vector3(Noise(), Noise(), Noise()));
            for (var i = 0; i < across; i++)
                for (var j = 0; j < up; j++)
                {
                    int a = first + i * (up + 1) + j, b = a + up + 1;
                    if (hole == null || !hole(from + u * (i + 0.5f) / across + v * (j + 0.5f) / up))
                        m_Triangles.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
        }

        RoomMesh Scan(float turn = 25f)
        {
            Vector3 x = Vector3.right, y = Vector3.up, z = Vector3.forward;
            bool Gable(Vector3 p) => p.y > k_Eaves + (k_Ridge - k_Eaves) * (1f - Mathf.Abs(p.x - k_Wide / 2f) / (k_Wide / 2f));
            // The floor behind the table and a good piece of a wall were never seen.
            Sheet(Vector3.zero, k_Long * z, k_Wide * x, p => p.x is > 1.4f and < 2.6f && p.z is > 2f and < 3.3f);
            Sheet(Vector3.zero, k_Eaves * y, k_Long * z, p => p.y is > 0.5f and < 1.6f && p.z is > 3f and < 4.2f);
            Sheet(k_Wide * x, k_Long * z, k_Eaves * y);
            Sheet(Vector3.zero, k_Wide * x, k_Ridge * y, Gable);
            Sheet(k_Long * z, k_Ridge * y, k_Wide * x, Gable);
            var slope = new Vector3(k_Wide / 2f, k_Ridge - k_Eaves, 0f);
            Sheet(k_Eaves * y, slope, k_Long * z);
            Sheet(k_Ridge * y + k_Wide / 2f * x, new Vector3(slope.x, -slope.y, 0f), k_Long * z);
            // The table: its top, and its four sides part of the way down.
            var table = new Vector3(1.5f, k_Table, 2.1f);
            Sheet(table, 1.1f * z, x);
            Sheet(table - 0.4f * y, 0.4f * y, x);
            Sheet(table - 0.4f * y + 1.1f * z, x, 0.4f * y);
            Sheet(table - 0.4f * y, 1.1f * z, 0.4f * y);
            Sheet(table - 0.4f * y + x, 0.4f * y, 1.1f * z);
            // A picture on the wall, 4 cm deep, and something outside.
            Sheet(new Vector3(k_Wide - 0.05f, 1f, 1f), 0.8f * z, 0.6f * y);
            Sheet(new Vector3(1f, 0.3f, -2.5f), 1.2f * x, y);
            var around = Quaternion.AngleAxis(turn, y);
            return new RoomMesh(m_Points.ConvertAll(p => around * p).ToArray(), m_Triangles.ToArray());
        }

        static Vector3 Back(Vector3 p, float turn = 25f) => Quaternion.AngleAxis(-turn, Vector3.up) * p;

        [Test]
        public void TheRoomIsWholeAndMeetsInSharedCorners()
        {
            var model = RoomModel.Modelled(Scan(), out var report);
            Assert.IsNotNull(model);
            TestContext.WriteLine($"{report.Surfaces} surfaces, {report.Cells} cells, {report.Space:F1} m3, {report.Seen:P0} seen, {report.ShellTriangles} and {model.Triangles.Length / 3 - report.ShellTriangles} triangles");
            Assert.AreEqual(k_Wide * k_Long * (k_Eaves + k_Ridge) / 2f, report.Space, 0.9f);
            // Every edge belongs to two triangles that go along it opposite ways, by the points' numbers: nothing's open, and nothing's only side by side.
            var edges = new Dictionary<(int, int), int>();
            for (var i = 0; i < 3 * report.ShellTriangles; i++)
            {
                int a = model.Triangles[i], b = model.Triangles[i % 3 == 2 ? i - 2 : i + 1];
                var key = a < b ? (a, b) : (b, a);
                edges.TryGetValue(key, out var sum);
                edges[key] = sum + (a < b ? 1 : -1);
            }
            foreach (var (edge, sum) in edges)
                Assert.AreEqual(0, sum, $"{model.Points[edge.Item1]} to {model.Points[edge.Item2]}");
        }

        [Test]
        public void WhatsOutsideIsLeftOutAndThePictureIsTheWall()
        {
            foreach (var point in RoomModel.Modelled(Scan()).Points)
            {
                var p = Back(point);
                Assert.That(p.x, Is.InRange(-0.03f, k_Wide + 0.03f));
                Assert.That(p.y, Is.InRange(-0.03f, k_Ridge + 0.05f));
                Assert.That(p.z, Is.InRange(-0.03f, k_Long + 0.03f));
                if (p.x > k_Wide - 0.3f)
                    Assert.Greater(p.x, k_Wide - 0.03f);
            }
        }

        // Dropped anywhere, a thing lands on the floor or on the table, and both are flat.
        [Test]
        public void ThingsLandFlatEverywhere()
        {
            var model = RoomModel.Modelled(Scan());
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var room = new GameObject("Room", typeof(MeshCollider));
            try
            {
                mesh.SetVertices(model.Points);
                mesh.SetTriangles(model.Triangles, 0);
                var collider = room.GetComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                var turn = Quaternion.AngleAxis(25f, Vector3.up);
                for (var x = 0.15f; x < k_Wide - 0.1f; x += 0.1f)
                    for (var z = 0.15f; z < k_Long - 0.1f; z += 0.1f)
                    {
                        // Beside the table's rim either will do.
                        float inX = Mathf.Min(x - 1.5f, 2.5f - x), inZ = Mathf.Min(z - 2.1f, 3.2f - z), within = Mathf.Min(inX, inZ);
                        if (Mathf.Abs(within) < 0.08f)
                            continue;
                        Assert.IsTrue(collider.Raycast(new Ray(turn * new Vector3(x, 1.5f, z), Vector3.down), out var hit, 3f), $"nothing under {x:F1}, {z:F1}");
                        Assert.AreEqual(within > 0f ? k_Table : 0f, hit.point.y, 0.012f, $"at {x:F1}, {z:F1}");
                        Assert.Greater(hit.normal.y, 0.995f, $"at {x:F1}, {z:F1}");
                    }
            }
            finally
            {
                Object.DestroyImmediate(room);
                Object.DestroyImmediate(mesh);
            }
        }

        // Seen only from above, a third of them missing and with holes, and the floor seen all the way under them: tables are whole all the same, and no larger than they are.
        [Test]
        public void TablesThatWereScannedBadlyAreWhole()
        {
            var misses = new System.Random(3);
            var round = new Vector3(3f, k_Table, 4.05f);
            bool Missed() => misses.NextDouble() < 0.33;
            Sheet(new Vector3(0.8f, 0.72f, 0.5f), 0.9f * Vector3.forward, 1.6f * Vector3.right,
                p => Missed() || p.x is > 1.3f and < 1.7f && p.z is > 0.7f and < 1f || p.x > 2.15f && p.z > 1.2f);
            Sheet(round - new Vector3(0.5f, 0f, 0.5f), Vector3.forward, Vector3.right, p => Missed() || (p - round).magnitude > 0.5f);
            // A counter around a corner.
            Sheet(new Vector3(0.05f, 0.9f, 3.9f), 0.9f * Vector3.forward, 0.5f * Vector3.right, _ => Missed());
            Sheet(new Vector3(0.55f, 0.9f, 4.3f), 0.5f * Vector3.forward, 0.8f * Vector3.right, _ => Missed());
            var model = RoomModel.Modelled(Scan(), out var report);
            TestContext.WriteLine($"{report.Tops} tops, {report.TopArea:F2} m2, {report.TopSeen:F2} of it seen");
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var room = new GameObject("Room", typeof(MeshCollider));
            try
            {
                mesh.SetVertices(model.Points);
                mesh.SetTriangles(model.Triangles, 0);
                var collider = room.GetComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                float Under(float x, float z) =>
                    collider.Raycast(new Ray(Quaternion.AngleAxis(25f, Vector3.up) * new Vector3(x, 1.5f, z), Vector3.down), out var hit, 3f) ? hit.point.y : -1f;
                for (var x = 0.88f; x < 2.33f; x += 0.05f)
                    for (var z = 0.58f; z < 1.33f; z += 0.05f)
                        Assert.AreEqual(0.72f, Under(x, z), 0.015f, $"the long table at {x:F2}, {z:F2}");
                for (var turn = 0; turn < 24; turn++)
                    for (var far = 0f; far < 0.43f; far += 0.06f)
                    {
                        var p = round + Quaternion.Euler(0f, 15f * turn, 0f) * (far * Vector3.forward);
                        Assert.AreEqual(k_Table, Under(p.x, p.z), 0.015f, $"the round table at {far:F2}");
                    }
                foreach (var (x, z) in new[] { (2.56f, 3.61f), (3.44f, 3.61f), (2.56f, 4.49f), (3.44f, 4.49f), (0.7f, 1.6f), (2.5f, 1f), (0.9f, 4.05f), (1.25f, 4.1f) })
                    Assert.AreEqual(0f, Under(x, z), 0.02f, $"the floor beside them at {x}, {z}");
                Assert.AreEqual(0.9f, Under(0.3f, 4.1f), 0.015f);
                Assert.AreEqual(0.9f, Under(1.1f, 4.6f), 0.015f);
            }
            finally
            {
                Object.DestroyImmediate(room);
                Object.DestroyImmediate(mesh);
            }
        }

        // The piece of wall nobody scanned is asked about, and only that: not the floor under the table. Left open, things go through just there.
        [Test]
        public void TheUnseenPieceOfWallIsAskedAboutAndCanBeOpened()
        {
            var model = RoomModel.Modelled(Scan(), out var report);
            Assert.AreEqual(1, report.Gaps.Count);
            var gap = report.Gaps[0];
            TestContext.WriteLine($"{Back(gap.position)}, {gap.size}");
            Assert.Less((Back(gap.position) - new Vector3(0f, 1.05f, 3.6f)).magnitude, 0.15f);
            Assert.AreEqual(1.2f, gap.size.x, 0.25f);
            Assert.AreEqual(1.1f, gap.size.y, 0.25f);
            // Into the wall, and upright.
            Assert.Less(Back(gap.rotation * Vector3.forward).x, -0.99f);
            Assert.Greater((gap.rotation * Vector3.up).y, 0.99f);

            Assert.AreSame(model, RoomGaps.Opened(model, report.Gaps), "nothing's cut before it's said");
            gap.choice = GapChoice.LeaveOpen;
            var opened = RoomGaps.Opened(model, report.Gaps);
            Assert.AreEqual(gap.size.x * gap.size.y, AreaOf(model) - AreaOf(opened), 0.01f);
            var before = model.Triangles.Length;
            gap.position += 0.5f * (gap.rotation * Vector3.forward);
            Assert.AreEqual(before, RoomGaps.Opened(model, report.Gaps).Triangles.Length, "another wall's");
        }

        static float AreaOf(RoomMesh mesh)
        {
            var sum = 0f;
            for (var i = 0; i < mesh.Triangles.Length; i += 3)
                sum += Vector3.Cross(mesh.Points[mesh.Triangles[i + 1]] - mesh.Points[mesh.Triangles[i]], mesh.Points[mesh.Triangles[i + 2]] - mesh.Points[mesh.Triangles[i]]).magnitude / 2f;
            return sum;
        }

        [Test]
        public void WhatWasSaidAboutAGapStaysThroughAnotherScan()
        {
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RoomModelTest" + Guid.NewGuid().ToString("N"));
            RoomGap Gap(float x) => new() { position = new Vector3(x, 1f, 0f), rotation = Quaternion.identity, size = Vector2.one };
            try
            {
                var store = new RoomStore(folder);
                store.Save("one", new byte[] { 1 }, new byte[] { 2 }, null);
                store.SetGaps("one", new List<RoomGap> { Gap(0f), Gap(2f) });
                store.ChooseGap("one", 1, GapChoice.LeaveOpen);
                Assert.AreEqual(GapChoice.LeaveOpen, new RoomStore(folder).Gaps("one")[1].choice);
                // Scanned again, a meter along, and its gaps in another order.
                store.Save("two", new byte[] { 1 }, new byte[] { 2 }, new Pose(Vector3.right, Quaternion.identity));
                store.SetGaps("two", new List<RoomGap> { Gap(3.1f), Gap(1f) });
                Assert.AreEqual(GapChoice.LeaveOpen, store.Gaps("two")[0].choice);
                Assert.AreEqual(GapChoice.Undecided, store.Gaps("two")[1].choice);
                Assert.IsEmpty(store.Gaps("one"));
            }
            finally
            {
                if (System.IO.Directory.Exists(folder))
                    System.IO.Directory.Delete(folder, true);
            }
        }

        [Test]
        public void HalfAScanIsLeftToTheOtherWay()
        {
            Sheet(Vector3.zero, 2f * Vector3.forward, 2f * Vector3.right);
            Sheet(Vector3.zero, 2f * Vector3.right, 1.5f * Vector3.up);
            Assert.IsNull(RoomModel.Modelled(new RoomMesh(m_Points.ToArray(), m_Triangles.ToArray())));
            Assert.IsNull(RoomModel.Modelled(null));
            Assert.IsNull(RoomModel.Modelled(new RoomMesh(new Vector3[0], new int[0])));
        }

        // AR's own surfaces: the floor the scan has too is left to the scan, a table that's new since is solid.
        [Test]
        public void ThingsStandOnTheScanWhereARHasTheSameSurface()
        {
            var made = new List<GameObject>();
            BoxCollider Box(Vector3 at, Vector3 size)
            {
                made.Add(new GameObject("Box", typeof(BoxCollider)));
                made[^1].transform.position = at;
                var box = made[^1].GetComponent<BoxCollider>();
                box.size = size;
                return box;
            }
            try
            {
                var scanned = Box(new Vector3(0f, -0.5f, 0f), new Vector3(4f, 1f, 4f));
                var same = Box(new Vector3(0f, 0.015f, 0f), new Vector3(2f, 0.01f, 2f));
                var table = Box(new Vector3(1f, 0.7f, 0f), new Vector3(0.8f, 0.01f, 0.8f));
                Physics.SyncTransforms();
                RoomSurfaces.Scanned = scanned;
                PlaneCollider.LeaveOut(same);
                PlaneCollider.LeaveOut(table);
                Assert.AreEqual(1, same.excludeLayers.value);
                Assert.AreEqual(0, table.excludeLayers.value);
                // The room isn't known any more: AR's is all there is.
                RoomSurfaces.Scanned = null;
                PlaneCollider.LeaveOut(same);
                Assert.AreEqual(0, same.excludeLayers.value);
            }
            finally
            {
                RoomSurfaces.Scanned = null;
                foreach (var one in made)
                    Object.DestroyImmediate(one);
            }
        }

        [Test]
        public void ItTakesAMoment()
        {
            var scan = Scan();
            var clock = Stopwatch.StartNew();
            RoomModel.Modelled(scan);
            TestContext.WriteLine($"{scan.Triangles.Length / 3} triangles in {clock.ElapsedMilliseconds} ms");
            Assert.Less(clock.ElapsedMilliseconds, 12000);
        }
    }
}
