using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // The level surfaces LiDAR sees while a room is scanned: table tops, desks, seats. ARKit's own shape of the room, which a scan otherwise is, leaves out much of them: a thin top, a
    // dark or shiny one and a chair's seat come out with holes or not at all, however long they're looked at (2027-01-01). So the depth images themselves are gone through
    // for what faces up (RoomFinder), and what was seen there several times and isn't in the scan is added to it (SavedRoom.Save). Plain arithmetic; for use on another
    // thread while the scan goes on, take a Copy.
    public sealed class RoomLevels
    {
        // Squares across, and steps in height, in meters.
        const float k_Cell = 0.04f;
        const float k_Step = 0.03f;
        // So often a square has to be seen at about one height.
        const int k_Times = 4;
        const float k_Up = 0.9f;
        // Two places beside each other in the image are on one surface if they're no farther apart than this, in meters.
        const float k_Beside = 0.14f;
        // What's nearer to the floor than this is the floor, and what's higher is a shelf or the top of a cupboard nobody sees on.
        const float k_Lowest = 0.2f;
        const float k_Highest = 1.4f;
        // Smaller pieces than this, in squares, are left out: 0.06 square meters.
        const int k_LeastPiece = 38;
        const float k_SameLevel = 0.03f;
        const float k_Level = 0.015f;

        readonly Dictionary<(int x, int y, int z), (int times, float height)> m_Seen;

        public RoomLevels() => m_Seen = new();
        RoomLevels(RoomLevels other) => m_Seen = new(other.m_Seen);
        public RoomLevels Copy() => new(this);

        readonly HashSet<(int, int, int)> m_InThis = new();
        bool[] m_Level;

        public int Count => m_Seen.Count;
        public void Clear() => m_Seen.Clear();

        // What one depth image saw, in rows of wide, in the room's axes; x is NaN where it saw nothing. eyes: where it was seen from.
        public void Add(Vector3[] points, int wide, Vector3 eyes)
        {
            const int off = 2;
            var high = points.Length / wide;
            m_InThis.Clear();
            if (m_Level == null || m_Level.Length != points.Length)
                m_Level = new bool[points.Length];
            System.Array.Clear(m_Level, 0, m_Level.Length);
            for (var y = off; y < high - off; y++)
                for (var x = off; x < wide - off; x++)
                {
                    var at = y * wide + x;
                    Vector3 p = points[at], left = points[at - off], right = points[at + off], over = points[at - off * wide], under = points[at + off * wide];
                    if (float.IsNaN(p.x) || p.y > eyes.y || !IsBeside(p, left) || !IsBeside(p, right) || !IsBeside(p, over) || !IsBeside(p, under))
                        continue;
                    var way = Vector3.Cross(right - left, under - over);
                    if (Mathf.Abs(way.y) < k_Up * way.magnitude)
                        continue;
                    // With those around it at its height, or the edges of a table would be left out.
                    for (var v = -off; v <= off; v++)
                        for (var u = -off; u <= off; u++)
                        {
                            var near = at + v * wide + u;
                            if (!m_Level[near] && Mathf.Abs(points[near].y - p.y) < k_Level && IsBeside(p, points[near]))
                                m_Level[near] = true;
                        }
                }
            // Afterwards, as each is beside two dozen others and would be looked up for every one of them.
            for (var at = 0; at < m_Level.Length; at++)
            {
                if (!m_Level[at])
                    continue;
                var p = points[at];
                var key = (Mathf.FloorToInt(p.x / k_Cell), Mathf.FloorToInt(p.y / k_Step), Mathf.FloorToInt(p.z / k_Cell));
                // Once for each image.
                if (!m_InThis.Add(key))
                    continue;
                m_Seen.TryGetValue(key, out var seen);
                m_Seen[key] = (seen.times + 1, seen.height + p.y);
            }
        }

        // False for NaN too.
        static bool IsBeside(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < k_Beside * k_Beside;

        // The scan with what it's missing. added: in square meters.
        public RoomMesh AddTo(RoomMesh scan, out float added)
        {
            added = 0f;
            if (scan == null || scan.IsEmpty || m_Seen.Count == 0)
                return scan;
            var floor = scan.FloorHeight();
            var known = Known(scan);
            var heights = new Dictionary<(int x, int z, int level), float>();
            foreach (var (key, seen) in m_Seen)
            {
                // With the steps over and under it, as a surface may lie right between two; only the one that was seen most.
                var (times, height) = seen;
                var isMost = true;
                for (var side = -1; side <= 1; side += 2)
                {
                    if (!m_Seen.TryGetValue((key.x, key.y + side, key.z), out var other))
                        continue;
                    isMost &= other.times < seen.times || other.times == seen.times && side > 0;
                    times += other.times;
                    height += other.height;
                }
                height /= times;
                if (isMost && times >= k_Times && height > floor + k_Lowest && height < floor + k_Highest)
                    heights[(key.x, key.z, key.y)] = height;
            }
            var points = new List<Vector3>(scan.Points);
            var triangles = new List<int>(scan.Triangles);
            var taken = new HashSet<(int, int, int)>();
            var piece = new List<(int x, int z, int level)>();
            // The corners of a piece's squares, which they share, at the middle of their heights.
            var corners = new Dictionary<(int x, int z), (int name, int count)>();
            foreach (var start in heights.Keys)
            {
                if (!taken.Add(start))
                    continue;
                piece.Clear();
                piece.Add(start);
                for (var i = 0; i < piece.Count; i++)
                    foreach (var near in Near(piece[i], heights))
                        if (taken.Add(near))
                            piece.Add(near);
                if (piece.Count < k_LeastPiece)
                    continue;
                corners.Clear();
                foreach (var at in piece)
                {
                    // Over several squares, as a single one is off by a centimeter.
                    float sum = heights[at], count = 1f;
                    foreach (var near in Near(at, heights))
                    {
                        sum += heights[near];
                        count++;
                    }
                    var height = sum / count;
                    if (known.Contains((at.x, LevelOf(height), at.z)))
                        continue;
                    added += k_Cell * k_Cell;
                    int a = Corner(at.x, at.z, height), b = Corner(at.x, at.z + 1, height), c = Corner(at.x + 1, at.z + 1, height), d = Corner(at.x + 1, at.z, height);
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                }
            }
            return added > 0f ? new RoomMesh(points.ToArray(), triangles.ToArray()) : scan;

            int Corner(int x, int z, float height)
            {
                if (!corners.TryGetValue((x, z), out var corner))
                {
                    corner = (points.Count, 0);
                    points.Add(new Vector3(x * k_Cell, 0f, z * k_Cell));
                }
                var at = points[corner.name];
                at.y += (height - at.y) / (corner.count + 1);
                points[corner.name] = at;
                corners[(x, z)] = (corner.name, corner.count + 1);
                return corner.name;
            }
        }

        static IEnumerable<(int, int, int)> Near((int x, int z, int level) at, Dictionary<(int x, int z, int level), float> heights)
        {
            var own = heights[at];
            for (var x = -1; x <= 1; x++)
                for (var z = -1; z <= 1; z++)
                    for (var level = -1; level <= 1; level++)
                    {
                        var near = (at.x + x, at.z + z, at.level + level);
                        if ((x != 0 || z != 0) && heights.TryGetValue(near, out var height) && Mathf.Abs(height - own) < k_SameLevel)
                            yield return near;
                    }
        }

        static int LevelOf(float height) => Mathf.FloorToInt(height / k_Step);

        // Where the scan has something that faces up already, with the steps over and under it.
        static HashSet<(int, int, int)> Known(RoomMesh scan)
        {
            var known = new HashSet<(int, int, int)>();
            for (var i = 0; i + 2 < scan.Triangles.Length; i += 3)
            {
                Vector3 a = scan.Points[scan.Triangles[i]], b = scan.Points[scan.Triangles[i + 1]] - a, c = scan.Points[scan.Triangles[i + 2]] - a;
                var way = Vector3.Cross(b, c);
                if (way.y < 0.7f * way.magnitude)
                    continue;
                var parts = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(b.magnitude, c.magnitude) / (0.7f * k_Cell)), 1, 40);
                for (var u = 0; u <= parts; u++)
                    for (var v = 0; u + v <= parts; v++)
                    {
                        var p = a + (float)u / parts * b + (float)v / parts * c;
                        for (var step = -1; step <= 1; step++)
                            known.Add((Mathf.FloorToInt(p.x / k_Cell), LevelOf(p.y) + step, Mathf.FloorToInt(p.z / k_Cell)));
                    }
            }
            return known;
        }
    }
}
