using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // The scanned room's shape: plain points and triangles, in the room's own axes, so it can be made simpler, saved and
    // read away from the main thread. The file starts with the saved room's ID, so a mesh never goes with
    // another scan's map.
    public sealed class RoomMesh
    {
        // A scan has several hundred thousand triangles, with points about 3 cm apart. This many keeps the shape of the
        // furniture, and a recent phone can still draw it twice a frame and collide with it.
        public const int k_MostTriangles = 150000;
        const float k_Cell = 0.045f;
        const int k_FileMark = 0x4D525843;
        const int k_FileVersion = 1;
        const int k_MostPoints = 4000000;

        public Vector3[] Points { get; private set; }
        public int[] Triangles { get; private set; }

        public bool IsEmpty => Triangles.Length == 0;

        public RoomMesh(Vector3[] points, int[] triangles)
        {
            Points = points;
            Triangles = triangles;
        }

        // With all the points in each small cube made one, in bigger cubes until it's simple enough. That also joins the
        // scan's separate pieces.
        public RoomMesh Simplified(int most = k_MostTriangles)
        {
            var cell = k_Cell;
            var simple = Clustered(cell);
            while (simple.Triangles.Length / 3 > most)
            {
                cell *= 1.25f;
                simple = Clustered(cell);
            }
            return simple;
        }

        RoomMesh Clustered(float cell)
        {
            var clusters = new Dictionary<(int, int, int), int>();
            var clusterOf = new int[Points.Length];
            var sums = new List<Vector3>();
            var counts = new List<int>();
            for (var i = 0; i < Points.Length; i++)
            {
                var p = Points[i];
                var key = (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
                if (!clusters.TryGetValue(key, out var cluster))
                {
                    clusters[key] = cluster = sums.Count;
                    sums.Add(Vector3.zero);
                    counts.Add(0);
                }
                clusterOf[i] = cluster;
                sums[cluster] += p;
                counts[cluster]++;
            }

            var triangles = new List<int>();
            var seen = new HashSet<(int, int, int)>();
            var newIndex = new int[sums.Count];
            Array.Fill(newIndex, -1);
            var points = new List<Vector3>();
            for (var i = 0; i + 2 < Triangles.Length; i += 3)
            {
                int a = clusterOf[Triangles[i]], b = clusterOf[Triangles[i + 1]], c = clusterOf[Triangles[i + 2]];
                if (a == b || b == c || a == c || !seen.Add(Sorted(a, b, c)))
                    continue;
                triangles.Add(Use(a));
                triangles.Add(Use(b));
                triangles.Add(Use(c));
            }
            return new RoomMesh(points.ToArray(), triangles.ToArray());

            int Use(int cluster)
            {
                if (newIndex[cluster] < 0)
                {
                    newIndex[cluster] = points.Count;
                    points.Add(sums[cluster] / counts[cluster]);
                }
                return newIndex[cluster];
            }
        }

        static (int, int, int) Sorted(int a, int b, int c)
        {
            if (a > b) (a, b) = (b, a);
            if (b > c) (b, c) = (c, b);
            if (a > b) (a, b) = (b, a);
            return (a, b, c);
        }

        // About where the floor is: a scan has a few stray points below it.
        public float FloorHeight()
        {
            if (Points.Length == 0)
                return 0f;
            var heights = new float[Points.Length];
            for (var i = 0; i < heights.Length; i++)
                heights[i] = Points[i].y;
            Array.Sort(heights);
            return heights[heights.Length / 50];
        }

        // The middle of the room, across the floor.
        public Vector3 Middle()
        {
            if (Points.Length == 0)
                return Vector3.zero;
            var bounds = new Bounds(Points[0], Vector3.zero);
            foreach (var p in Points)
                bounds.Encapsulate(p);
            return new Vector3(bounds.center.x, 0f, bounds.center.z);
        }

        public byte[] ToBytes(string id)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(k_FileMark);
            writer.Write(k_FileVersion);
            writer.Write(id);
            writer.Write(Points.Length);
            writer.Write(Triangles.Length);
            foreach (var p in Points)
            {
                writer.Write(p.x);
                writer.Write(p.y);
                writer.Write(p.z);
            }
            foreach (var i in Triangles)
                writer.Write(i);
            writer.Flush();
            return stream.ToArray();
        }

        // Null if it isn't this room's, or is damaged.
        public static RoomMesh FromBytes(byte[] bytes, string id)
        {
            if (bytes == null)
                return null;
            try
            {
                using var reader = new BinaryReader(new MemoryStream(bytes));
                if (reader.ReadInt32() != k_FileMark || reader.ReadInt32() != k_FileVersion || reader.ReadString() != id)
                    return null;
                var pointCount = reader.ReadInt32();
                var indexCount = reader.ReadInt32();
                if (pointCount < 0 || pointCount > k_MostPoints || indexCount < 0 || indexCount % 3 != 0 ||
                    reader.BaseStream.Length - reader.BaseStream.Position != pointCount * 12L + indexCount * 4L)
                    return null;
                var points = new Vector3[pointCount];
                for (var i = 0; i < pointCount; i++)
                    points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var triangles = new int[indexCount];
                for (var i = 0; i < indexCount; i++)
                {
                    triangles[i] = reader.ReadInt32();
                    if (triangles[i] < 0 || triangles[i] >= pointCount)
                        return null;
                }
                return new RoomMesh(points, triangles);
            }
            catch (IOException)
            {
                return null;
            }
        }
    }
}
