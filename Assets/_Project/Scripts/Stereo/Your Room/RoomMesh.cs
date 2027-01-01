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
        // A scan has several hundred thousand triangles, with points about 3 cm apart. All of them are kept where there's any
        // shape, as on furniture, and fewer on flat walls and floors, which need none. A recent phone can draw this many twice a frame and
        // collide with them.
        public const int k_MostTriangles = 250000;
        const float k_Cell = 0.02f;
        // Flat places are in cubes this many times larger: within this much of a plane, in meters, and facing one way.
        const int k_FlatCells = 3;
        const float k_FlatMeters = 0.006f;
        const float k_FlatFacing = 0.985f;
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
            var flat = FlatCubes(cell * k_FlatCells);
            var clusters = new Dictionary<(int, int, int, bool), int>();
            var clusterOf = new int[Points.Length];
            var sums = new List<Vector3>();
            var counts = new List<int>();
            for (var i = 0; i < Points.Length; i++)
            {
                var p = Points[i];
                var cube = CubeOf(p, cell * k_FlatCells);
                var isFlat = flat.Contains(cube);
                var (x, y, z) = isFlat ? cube : CubeOf(p, cell);
                var key = (x, y, z, isFlat);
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

        static (int, int, int) CubeOf(Vector3 p, float size) => (Mathf.FloorToInt(p.x / size), Mathf.FloorToInt(p.y / size), Mathf.FloorToInt(p.z / size));

        // The cubes of this size in which the surface is flat.
        HashSet<(int, int, int)> FlatCubes(float size)
        {
            // Of the triangles that touch each: which way they face, by their size, how large they are together, and their middle.
            var cubes = new Dictionary<(int, int, int), (Vector3 face, float area, Vector3 middle)>();
            for (var i = 0; i + 2 < Triangles.Length; i += 3)
            {
                Vector3 a = Points[Triangles[i]], b = Points[Triangles[i + 1]], c = Points[Triangles[i + 2]];
                var face = Vector3.Cross(b - a, c - a);
                var area = face.magnitude;
                for (var corner = 0; corner < 3; corner++)
                {
                    var p = Points[Triangles[i + corner]];
                    var cube = CubeOf(p, size);
                    cubes.TryGetValue(cube, out var sum);
                    cubes[cube] = (sum.face + face, sum.area + area, sum.middle + p * area);
                }
            }
            var flat = new HashSet<(int, int, int)>();
            foreach (var (cube, sum) in cubes)
            {
                if (sum.area > 0f && sum.face.magnitude > k_FlatFacing * sum.area)
                    flat.Add(cube);
            }
            foreach (var p in Points)
            {
                var cube = CubeOf(p, size);
                if (!flat.Contains(cube))
                    continue;
                var (face, area, middle) = cubes[cube];
                // Vector3.normalized takes small ones for nothing.
                if (Mathf.Abs(Vector3.Dot(p - middle / area, face / face.magnitude)) > k_FlatMeters)
                    flat.Remove(cube);
            }
            return flat;
        }

        static (int, int, int) Sorted(int a, int b, int c)
        {
            if (a > b) (a, b) = (b, a);
            if (b > c) (b, c) = (c, b);
            if (a > b) (a, b) = (b, a);
            return (a, b, c);
        }

        // About where the floor is: a scan has a few stray points below it. By how large the surfaces are, as a flat floor has few points.
        public float FloorHeight()
        {
            if (Points.Length == 0)
                return 0f;
            if (Triangles.Length > 0)
            {
                var levels = new float[Triangles.Length / 3];
                var areas = new float[levels.Length];
                var all = 0f;
                for (var i = 0; i < levels.Length; i++)
                {
                    Vector3 a = Points[Triangles[i * 3]], b = Points[Triangles[i * 3 + 1]], c = Points[Triangles[i * 3 + 2]];
                    levels[i] = (a.y + b.y + c.y) / 3f;
                    all += areas[i] = Vector3.Cross(b - a, c - a).magnitude;
                }
                Array.Sort(levels, areas);
                var below = 0f;
                for (var i = 0; i < levels.Length; i++)
                {
                    below += areas[i];
                    if (below >= all / 50f)
                        return levels[i];
                }
            }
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

        // As an OBJ file, which 3D and CAD programs open: in meters, with Y up, and mirrored back, as Unity's axes are left-handed and theirs aren't.
        public void WriteObj(TextWriter into)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var p in Points)
                into.Write(string.Format(culture, "v {0:F4} {1:F4} {2:F4}\n", -p.x, p.y, p.z));
            for (var i = 0; i < Triangles.Length; i += 3)
                into.Write(string.Format(culture, "f {0} {1} {2}\n", Triangles[i] + 1, Triangles[i + 2] + 1, Triangles[i + 1] + 1));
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
