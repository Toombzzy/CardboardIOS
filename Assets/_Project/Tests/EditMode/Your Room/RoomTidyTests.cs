using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // A room of known shape, scanned badly: a floor and a wall in one piece, a table on it, a cushion on that, and a crumb in the air.
    public class RoomTidyTests
    {
        readonly List<Vector3> m_Points = new();
        readonly List<int> m_Triangles = new();
        System.Random m_Random;

        const float k_Table = 0.72f;
        const float k_Cushion = 0.18f;
        static readonly Vector3 k_CushionAt = new(1.6f, 1.5f, 1.6f);

        [SetUp]
        public void SetUp()
        {
            m_Points.Clear();
            m_Triangles.Clear();
            m_Random = new System.Random(5);
        }

        // About as far off as a scan is, in meters, usually.
        Vector3 Noise(float off)
        {
            float One() => (float)(m_Random.NextDouble() + m_Random.NextDouble() + m_Random.NextDouble() + m_Random.NextDouble() - 2.0) * 1.7f * off;
            return new Vector3(One(), One(), One());
        }

        // A line of corners drawn out along x, with points this far apart.
        void Sheet(float fromX, float toX, float step, float noise, params Vector2[] corners)
        {
            var line = new List<Vector2>();
            for (var i = 0; i + 1 < corners.Length; i++)
            {
                var count = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(corners[i], corners[i + 1]) / step));
                for (var j = 0; j < count; j++)
                    line.Add(Vector2.Lerp(corners[i], corners[i + 1], (float)j / count));
            }
            line.Add(corners[^1]);
            var across = Mathf.RoundToInt((toX - fromX) / step);
            var first = m_Points.Count;
            for (var x = 0; x <= across; x++)
                foreach (var at in line)
                    m_Points.Add(new Vector3(Mathf.Lerp(fromX, toX, (float)x / across), at.y, at.x) + Noise(noise));
            for (var x = 0; x < across; x++)
            {
                for (var i = 0; i + 1 < line.Count; i++)
                {
                    int a = first + x * line.Count + i, b = a + 1, c = a + line.Count, d = c + 1;
                    m_Triangles.AddRange(new[] { a, b, c, c, b, d });
                }
            }
        }

        void Ball(Vector3 middle, float radius, float noise)
        {
            const int around = 28, up = 14;
            var first = m_Points.Count;
            for (var v = 0; v <= up; v++)
                for (var u = 0; u < around; u++)
                {
                    float turn = u * 2f * Mathf.PI / around, high = (0.02f + 0.96f * v / up) * Mathf.PI;
                    m_Points.Add(middle + radius * new Vector3(Mathf.Sin(high) * Mathf.Cos(turn), Mathf.Cos(high), Mathf.Sin(high) * Mathf.Sin(turn)) + Noise(noise));
                }
            for (var v = 0; v < up; v++)
                for (var u = 0; u < around; u++)
                {
                    int a = first + v * around + u, b = first + v * around + (u + 1) % around, c = a + around, d = b + around;
                    m_Triangles.AddRange(new[] { a, b, c, c, b, d });
                }
        }

        RoomMesh Scan(float step = 0.04f, float noise = 0.005f)
        {
            Sheet(0f, 4f, step, noise, new Vector2(0f, 0f), new Vector2(3f, 0f), new Vector2(3f, 2.4f));
            Sheet(1f, 2.4f, step, noise, new Vector2(1.2f, 0.1f), new Vector2(1.2f, k_Table), new Vector2(2f, k_Table), new Vector2(2f, 0.1f));
            Ball(k_CushionAt, k_Cushion, noise * 0.4f);
            Sheet(3.4f, 3.5f, 0.03f, 0f, new Vector2(0.5f, 1.2f), new Vector2(0.6f, 1.2f));
            return new RoomMesh(m_Points.ToArray(), m_Triangles.ToArray());
        }

        // How far a place is from the room as it really is.
        static float Off(Vector3 p)
        {
            static float Flat(float off, float u, float fromU, float toU, float v, float fromV, float toV) =>
                new Vector3(off, u - Mathf.Clamp(u, fromU, toU), v - Mathf.Clamp(v, fromV, toV)).magnitude;
            var least = Mathf.Abs((p - k_CushionAt).magnitude - k_Cushion);
            least = Mathf.Min(least, Flat(p.y, p.x, 0f, 4f, p.z, 0f, 3f));
            least = Mathf.Min(least, Flat(p.z - 3f, p.x, 0f, 4f, p.y, 0f, 2.4f));
            least = Mathf.Min(least, Flat(p.y - k_Table, p.x, 1f, 2.4f, p.z, 1.2f, 2f));
            least = Mathf.Min(least, Flat(p.z - 1.2f, p.x, 1f, 2.4f, p.y, 0.1f, k_Table));
            return Mathf.Min(least, Flat(p.z - 2f, p.x, 1f, 2.4f, p.y, 0.1f, k_Table));
        }

        // Over the triangles, by their size.
        static (float usual, float worst) Off(RoomMesh mesh)
        {
            double sum = 0, all = 0;
            var worst = 0f;
            for (var i = 0; i < mesh.Triangles.Length; i += 3)
            {
                Vector3 a = mesh.Points[mesh.Triangles[i]], b = mesh.Points[mesh.Triangles[i + 1]], c = mesh.Points[mesh.Triangles[i + 2]];
                var area = Vector3.Cross(b - a, c - a).magnitude;
                var off = Off((a + b + c) / 3f);
                sum += area * off;
                all += area;
                worst = Mathf.Max(worst, off);
            }
            return ((float)(sum / all), worst);
        }

        static Vector3 Face(RoomMesh mesh, int i) => Vector3.Cross(mesh.Points[mesh.Triangles[i + 1]] - mesh.Points[mesh.Triangles[i]],
            mesh.Points[mesh.Triangles[i + 2]] - mesh.Points[mesh.Triangles[i]]);

        static float Area(RoomMesh mesh, System.Func<Vector3, bool> where)
        {
            var sum = 0f;
            for (var i = 0; i < mesh.Triangles.Length; i += 3)
            {
                var middle = (mesh.Points[mesh.Triangles[i]] + mesh.Points[mesh.Triangles[i + 1]] + mesh.Points[mesh.Triangles[i + 2]]) / 3f;
                sum += where(middle) ? Face(mesh, i).magnitude / 2f : 0f;
            }
            return sum;
        }

        [Test]
        public void ItsNearerToTheRealRoomThanTheScanAndMuchSimpler()
        {
            var scan = Scan();
            var tidy = RoomTidy.Tidied(scan);
            var (before, after) = (Off(scan), Off(tidy));
            TestContext.WriteLine($"Usually {before.usual * 1000f:F1} mm off and at worst {before.worst * 1000f:F0}, then {after.usual * 1000f:F1} and {after.worst * 1000f:F0}; " +
                                  $"{scan.Triangles.Length / 3} triangles, then {tidy.Triangles.Length / 3}");
            Assert.Less(after.usual, before.usual / 2.5f);
            Assert.Less(after.worst, 0.03f);
            Assert.Less(tidy.Triangles.Length, scan.Triangles.Length / 2);
        }

        [Test]
        public void FloorsWallsAndTablesAreFlatAndWhole()
        {
            var tidy = RoomTidy.Tidied(Scan());
            float floor = 0f, straight = 0f, all = 0f;
            for (var i = 0; i < tidy.Triangles.Length; i += 3)
            {
                var face = Face(tidy, i);
                var middle = (tidy.Points[tidy.Triangles[i]] + tidy.Points[tidy.Triangles[i + 1]] + tidy.Points[tidy.Triangles[i + 2]]) / 3f;
                if ((middle - k_CushionAt).magnitude < k_Cushion + 0.03f)
                    continue;
                all += face.magnitude;
                var way = face / Mathf.Max(face.magnitude, 1e-12f);
                straight += Mathf.Abs(way.y) > 0.9999f || Mathf.Abs(way.y) < 0.01f ? face.magnitude : 0f;
                if (middle.y < 0.05f && middle.z < 2.9f && middle.z > 0.1f && way.y < 0f)
                    floor += face.magnitude;
            }
            Assert.Greater(straight / all, 0.97f, "level or upright");
            Assert.Less(floor / all, 0.001f, "none turned over");
            // No holes, and nothing twice.
            Assert.AreEqual(12f, Area(tidy, p => p.y < 0.05f && p.z < 2.98f), 0.25f, "the floor");
            Assert.AreEqual(9.6f, Area(tidy, p => p.z > 2.97f && p.y > 0.02f), 0.25f, "the wall");
            Assert.AreEqual(1.12f, Area(tidy, p => Mathf.Abs(p.y - k_Table) < 0.01f && p.z is > 1.2f and < 2f), 0.06f, "the table");
        }

        [Test]
        public void WhatsRoundStaysRoundAndACrumbGoes()
        {
            var tidy = RoomTidy.Tidied(Scan());
            int cushion = 0, crumbs = 0;
            var worst = 0f;
            foreach (var p in tidy.Points)
            {
                var from = (p - k_CushionAt).magnitude;
                if (from < k_Cushion + 0.05f)
                {
                    cushion++;
                    worst = Mathf.Max(worst, Mathf.Abs(from - k_Cushion));
                }
                if (p.y is > 1.1f and < 1.3f && p.z < 1f)
                    crumbs++;
            }
            Assert.Greater(cushion, 300);
            Assert.Less(worst, 0.012f);
            Assert.AreEqual(0, crumbs);
        }

        // A floor that slopes, as an old house's, isn't made level: things would sink into its lower end.
        [Test]
        public void ARealSlopeStays()
        {
            Sheet(0f, 4f, 0.05f, 0.003f, new Vector2(0f, 0f), new Vector2(3f, 0.12f));
            foreach (var p in RoomTidy.Tidied(new RoomMesh(m_Points.ToArray(), m_Triangles.ToArray())).Points)
                Assert.AreEqual(0.04f * p.z, p.y, 0.006f);
        }

        [Test]
        public void AWholeHomeTakesAMoment()
        {
            Scan(0.016f, 0.004f);
            var scan = new RoomMesh(m_Points.ToArray(), m_Triangles.ToArray());
            var clock = Stopwatch.StartNew();
            var tidy = RoomTidy.Tidied(scan);
            TestContext.WriteLine($"{scan.Triangles.Length / 3} triangles, then {tidy.Triangles.Length / 3}, in {clock.ElapsedMilliseconds} ms");
            Assert.Less(clock.ElapsedMilliseconds, 6000);
        }

        [Test]
        public void NothingIsLostOnAnEmptyRoom()
        {
            Assert.IsNull(RoomTidy.Tidied(null));
            Assert.IsTrue(RoomTidy.Tidied(new RoomMesh(new Vector3[0], new int[0])).IsEmpty);
        }
    }
}
