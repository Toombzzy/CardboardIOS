using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class RoomLevelsTests
    {
        const int k_Wide = 64;
        const int k_High = 48;

        // A floor of 4 by 4 meters, and if asked a table top 0.75 m up that the scan has too.
        static RoomMesh Scan(bool withTop)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            Flat(-2f, 2f, -2f, 2f, 0f);
            if (withTop)
                Flat(-0.6f, 0.6f, 0.6f, 1.4f, 0.75f);
            return new RoomMesh(points.ToArray(), triangles.ToArray());

            void Flat(float x0, float x1, float z0, float z1, float y)
            {
                const float cell = 0.1f;
                for (var x = x0; x < x1 - 0.01f; x += cell)
                    for (var z = z0; z < z1 - 0.01f; z += cell)
                    {
                        var first = points.Count;
                        points.AddRange(new[] { new Vector3(x, y, z), new Vector3(x, y, z + cell), new Vector3(x + cell, y, z + cell), new Vector3(x + cell, y, z) });
                        triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                    }
            }
        }

        // What the sensor would see of the floor and the table, from these eyes, a centimeter off here and there.
        static Vector3[] Seen(Vector3 eyes, int seed)
        {
            var random = new System.Random(seed);
            var seen = new Vector3[k_Wide * k_High];
            var turn = Quaternion.LookRotation(new Vector3(0f, 0.75f, 1f) - eyes);
            for (var y = 0; y < k_High; y++)
                for (var x = 0; x < k_Wide; x++)
                {
                    var way = turn * new Vector3((x + 0.5f) / k_Wide * 1.4f - 0.7f, 0.52f - (y + 0.5f) / k_High * 1.04f, 1f);
                    var at = new Vector3(float.NaN, 0f, 0f);
                    if (way.y < 0f)
                    {
                        at = eyes + way * ((0.75f - eyes.y) / way.y);
                        if (Mathf.Abs(at.x) > 0.6f || at.z < 0.6f || at.z > 1.4f)
                            at = eyes + way * (-eyes.y / way.y);
                        at += ((float)random.NextDouble() * 0.01f - 0.005f) * way;
                    }
                    seen[y * k_Wide + x] = at;
                }
            return seen;
        }

        static RoomLevels Looked(int times)
        {
            var levels = new RoomLevels();
            for (var i = 0; i < times; i++)
            {
                var eyes = new Vector3(0.5f * Mathf.Sin(i), 1.6f, -0.3f + 0.2f * Mathf.Cos(i));
                levels.Add(Seen(eyes, i), k_Wide, eyes);
            }
            return levels;
        }

        [Test]
        public void ATableTheScanMissedIsAdded()
        {
            var whole = Looked(40).Copy().AddTo(Scan(false), out var added);
            Assert.AreEqual(0.96f, added, 0.15f);
            var top = 0;
            foreach (var point in whole.Points)
            {
                if (point.y < 0.1f)
                    continue;
                top++;
                Assert.AreEqual(0.75f, point.y, 0.02f);
                Assert.Less(Mathf.Abs(point.x), 0.68f);
                Assert.That(point.z, Is.InRange(0.5f, 1.5f));
            }
            Assert.Greater(top, 300);
            // It goes on into the tidy room as one whole top, also where no room can be made of the scan.
            var report = default(RoomModel.Report);
            RoomModel.WithTops(whole, ref report);
            Assert.AreEqual(1, report.Tops);
            Assert.AreEqual(0.96f, report.TopArea, 0.2f);
            // And faces up.
            var tidy = RoomTidy.Tidied(whole);
            var area = 0f;
            for (var i = 0; i < tidy.Triangles.Length; i += 3)
            {
                Vector3 a = tidy.Points[tidy.Triangles[i]], b = tidy.Points[tidy.Triangles[i + 1]], c = tidy.Points[tidy.Triangles[i + 2]];
                if (a.y > 0.7f)
                    area += 0.5f * Vector3.Cross(b - a, c - a).y;
            }
            Assert.AreEqual(0.96f, area, 0.2f);
        }

        [Test]
        public void WhatTheScanHasIsntAddedAgain()
        {
            Looked(40).AddTo(Scan(true), out var added);
            Assert.Less(added, 0.08f);
        }

        [Test]
        public void WhatWasSeenOnceOrTwiceIsnt()
        {
            var scan = Scan(false);
            Assert.AreSame(scan, Looked(1).AddTo(scan, out var added));
            Assert.AreEqual(0f, added);
        }

        [Test]
        public void ADarkPictureAmongLightOnesIsCounted()
        {
            var dark = new DarkPictures();
            foreach (var brightness in new[] { 0.4f, 0.41f, 0.05f, 0.4f, 0.39f, 0.2f, 0.1f, 0.05f, 0.05f, 0.3f })
                dark.Add(brightness);
            // Only the one alone; going over into the dark isn't a flash.
            Assert.AreEqual(1, dark.Count);
            Assert.AreEqual(10, dark.All);
        }
    }
}
