using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // A scanned room built anew, as someone would model it: floor, walls and roof are whole flat surfaces that meet in straight edges, whatever of them the scanner missed, and what
    // stands in the room is closed and smooth. What was seen through windows and doors is left out. RoomTidy only makes flat what was scanned, so its rooms have the scan's holes.
    //   The room's large flat surfaces, drawn out to all sides, cut space into cells (CutCells). Each cell is open or solid: by what can be seen from it, by which side of its borders
    // was scanned, and by how few unseen borders that takes (Cut). The borders between open and solid are the room's shell, which can't have holes. What the scan has besides
    // the shell becomes solid in small cubes, and a smooth surface goes around it (Things).
    //   Null where the room can't be made out, as from half a scan: RoomTidy's has to do then. Plain arithmetic, for a background thread. Like RoomTidy's it's never used to find the room.
    public static class RoomModel
    {
        // Surfaces smaller than this, in square meters, aren't the room's own. So many at most, and cells.
        const float k_LeastSurface = 0.9f;
        const int k_MostSurfaces = 40;
        const int k_MostCells = 5000;
        // Surfaces that face one way and are this near are one, in meters; slopes are less alike.
        const float k_Same = 0.06f;
        const float k_SameSlope = 0.16f;
        static readonly float k_Straight = Mathf.Cos(7f * Mathf.Deg2Rad);
        static readonly float k_Alike = Mathf.Cos(6f * Mathf.Deg2Rad);
        // A wall at least this large that stops short of the roof may have a top nobody could see.
        const float k_LeastWithTop = 1.3f;
        const float k_TopApart = 0.2f;
        const float k_Margin = 0.3f;
        // What a square meter of shell costs that the scan hasn't seen, and any.
        const float k_Unseen = 0.5f;
        const float k_Any = 0.02f;
        // How much what's seen from a cell counts, by its size in cubic meters, up to so much.
        const float k_VotePerCubicMeter = 3f;
        const float k_MostVotes = 6f;
        // A room has at least this much space, in cubic meters, and so much of its shell was seen.
        const float k_LeastSpace = 3f;
        const float k_LeastSeen = 0.45f;
        // And so much of what was scanned has to be in it or on its shell: of a room of which only a part was scanned, all that could be closed was once a corner of 6 cubic meters.
        const float k_LeastHeld = 0.7f;

        // The cubes for seeing and for things, in meters, and how many there may be of them.
        const float k_See = 0.05f;
        const float k_Cube = 0.04f;
        const int k_MostCubes = 3000000;
        // The scan within this much of the shell is the shell; a little farther if it faces the same way.
        const float k_IsShell = 0.035f;
        const float k_IsShellFacing = 0.07f;
        // Things with less surface than this, in square meters, that stands out from the shell, are left out.
        const float k_LeastThing = 0.15f;
        // What nowhere stands out from the shell by this much, in meters, is part of it, as a picture or a door's frame. What does takes along what's within so many cubes of it.
        const float k_StandsOut = 0.1f;
        const int k_Beside = 3;
        // How many cubes around what was scanned are judged, and how far from it its own distance counts.
        const int k_Near = 7;
        const int k_Reach = 2;
        const int k_Rays = 48;
        const int k_Roundings = 8;
        const int k_ThingRays = 26;
        // How thick a table's top is made, in cubes: thinner than one it could fall between two.
        const float k_TopThick = 1.6f;

        struct Surface
        {
            public Vector3 Way;
            public float At;
            public float Area;
            public float Top;
            public bool IsGuess;
        }

        sealed class Cell
        {
            // Its sides: which surface each is on (below 0: the end of the world) and its corners.
            public readonly List<(int surface, Vector3[] corners)> Sides = new();
            public Vector3 Middle;
            public float Size;
        }

        struct Border
        {
            // The cells in front of and behind the surface.
            public int Front, Back;
            public int Surface;
            public Vector3[] Corners;
            public float Area;
            // How much of it was scanned from the front and from behind.
            public float SeenFront, SeenBack;
        }

        // What came of it, for the log and tests.
        public struct Report
        {
            public int Surfaces, Cells, ShellTriangles, Tops;
            // Tops: of tables and the like, in square meters, and how much of them was scanned.
            public float Space, Shell, Seen, TopArea, TopSeen;
            // How much of what was scanned is in it.
            public float Held;
            // What only the user can tell about, in the scan's axes.
            public List<RoomGap> Gaps;
        }

        public static RoomMesh Modelled(RoomMesh scan) => Modelled(scan, out _);

        public static RoomMesh Modelled(RoomMesh scan, out Report report)
        {
            report = default;
            if (scan == null || scan.IsEmpty)
                return null;
            var flats = RoomTidy.Flats(scan);
            var turn = Turn(flats);
            var points = new Vector3[scan.Points.Length];
            for (var i = 0; i < points.Length; i++)
                points[i] = turn * scan.Points[i];
            var surfaces = Surfaces(flats, turn);
            int floors = 0, walls = 0;
            foreach (var surface in surfaces)
            {
                floors += surface.Way.y > 0.9f && !surface.IsGuess ? 1 : 0;
                walls += Mathf.Abs(surface.Way.y) < 0.1f ? 1 : 0;
            }
            if (floors == 0 || walls < 2)
                return null;
            var (least, most) = Bounds(flats, turn, surfaces);
            var samples = Samples(points, scan.Triangles);
            var cells = CutCells(surfaces, least, most);
            var seen = new Grid(least - 0.1f * Vector3.one, most + 0.1f * Vector3.one, k_See);
            foreach (var sample in samples)
                seen.Add(sample);
            seen.Settle();
            var borders = Borders(cells, surfaces, seen);
            var open = Cut(cells, borders, Votes(cells, seen));
            report.Surfaces = surfaces.Count;
            report.Cells = cells.Count;
            for (var i = 0; i < cells.Count; i++)
                report.Space += open[i] ? cells[i].Size : 0f;
            var shell = new List<Border>();
            var looked = 0f;
            foreach (var border in borders)
            {
                if (open[border.Front] == open[border.Back])
                    continue;
                shell.Add(border);
                report.Shell += border.Area;
                looked += border.Area * (open[border.Front] ? border.SeenFront : border.SeenBack);
            }
            report.Seen = looked / Mathf.Max(report.Shell, 1e-6f);
            if (report.Space < k_LeastSpace || report.Seen < k_LeastSeen)
                return null;
            report.Held = Held(samples, surfaces, cells, open);
            if (report.Held < k_LeastHeld)
                return null;

            var builtPoints = new List<Vector3>();
            var built = new List<int>();
            foreach (var border in shell)
                AddSide(builtPoints, built, border, surfaces[border.Surface].Way, open[border.Front]);
            report.ShellTriangles = built.Count / 3;
            var things = Things(samples, surfaces, cells, shell, open, ref report);
            if (things != null)
            {
                // Table tops flat, and fewer triangles on them.
                things = RoomTidy.Tidied(things);
                var first = builtPoints.Count;
                builtPoints.AddRange(things.Points);
                foreach (var corner in things.Triangles)
                    built.Add(first + corner);
            }
            var back = Quaternion.Inverse(turn);
            report.Gaps = FindGaps(shell, surfaces, open, seen);
            foreach (var gap in report.Gaps)
            {
                gap.position = back * gap.position;
                gap.rotation = back * gap.rotation;
            }
            for (var i = 0; i < builtPoints.Count; i++)
                builtPoints[i] = back * builtPoints[i];
            return new RoomMesh(builtPoints.ToArray(), built.ToArray());
        }

        static float Held(List<Sample> samples, List<Surface> surfaces, List<Cell> cells, bool[] open)
        {
            var bySides = new Dictionary<ulong, bool>();
            for (var i = 0; i < cells.Count; i++)
                bySides[SidesOf(cells[i].Middle, surfaces)] = open[i];
            float held = 0f, all = 0f;
            foreach (var sample in samples)
            {
                all += sample.Area;
                // Before it, as the shell itself is neither in nor out.
                if (bySides.TryGetValue(SidesOf(sample.At + 0.1f * sample.Way, surfaces), out var isOpen) && isOpen)
                    held += sample.Area;
            }
            return held / Mathf.Max(all, 1e-6f);
        }

        // For a scan no room can be made of: as it is, but with its tables whole (RoomTops). floor: the scan's own. report: gets how many there were.
        public static RoomMesh WithTops(RoomMesh scan, ref Report report)
        {
            report.Tops = 0;
            report.TopArea = report.TopSeen = 0f;
            if (scan == null || scan.IsEmpty)
                return scan;
            var samples = Samples(scan.Points, scan.Triangles);
            Vector3 least = float.MaxValue * Vector3.one, most = -least;
            var seen = new List<RoomTops.Seen>(samples.Count);
            foreach (var sample in samples)
            {
                least = Vector3.Min(least, sample.At);
                most = Vector3.Max(most, sample.At);
                seen.Add(new RoomTops.Seen { At = sample.At, Way = sample.Way, Area = sample.Area });
            }
            least -= 5f * k_Cube * Vector3.one;
            int wide = Mathf.CeilToInt((most.x - least.x) / k_Cube) + 5, deep = Mathf.CeilToInt((most.z - least.z) / k_Cube) + 5;
            // A few stray points far off don't make a room.
            if (wide * (long)deep > 400000)
                return scan;
            var tops = RoomTops.Find(seen, scan.FloorHeight(), new Vector2(least.x, least.z), k_Cube, wide, deep);
            if (tops.Count == 0)
                return scan;
            var points = new List<Vector3>(scan.Points);
            var triangles = new List<int>(scan.Triangles.Length);
            for (var i = 0; i + 2 < scan.Triangles.Length; i += 3)
            {
                Vector3 a = scan.Points[scan.Triangles[i]], b = scan.Points[scan.Triangles[i + 1]], c = scan.Points[scan.Triangles[i + 2]];
                var middle = (a + b + c) / 3f;
                int x = (int)((middle.x - least.x) / k_Cube), z = (int)((middle.z - least.z) / k_Cube);
                var isTop = false;
                if (x >= 0 && z >= 0 && x < wide && z < deep)
                    foreach (var top in tops)
                        isTop |= Mathf.Abs(middle.y - top.Height) < k_IsShell && IsBare(top, x * deep + z);
                // The new top takes its place.
                if (!isTop)
                    triangles.AddRange(new[] { scan.Triangles[i], scan.Triangles[i + 1], scan.Triangles[i + 2] });
            }
            foreach (var top in tops)
            {
                report.Tops++;
                report.TopArea += top.Area;
                report.TopSeen += Mathf.Min(top.SeenArea, top.Area);
                var names = new Dictionary<int, int>();
                for (var at = 0; at < top.Out.Length; at++)
                {
                    if (!IsBare(top, at))
                        continue;
                    int x = at / deep, z = at % deep, a = Corner(x, z), b = Corner(x, z + 1), c = Corner(x + 1, z + 1), d = Corner(x + 1, z);
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                }

                int Corner(int x, int z)
                {
                    var key = x * (deep + 1) + z;
                    if (names.TryGetValue(key, out var name))
                        return name;
                    names[key] = points.Count;
                    points.Add(new Vector3(least.x + x * k_Cube, top.Height, least.z + z * k_Cube));
                    return points.Count - 1;
                }
            }
            return new RoomMesh(points.ToArray(), triangles.ToArray());

            static bool IsBare(RoomTops.Top top, int at) => top.Out[at] < 0f && !top.Holds[at];
        }

        // Turns the room so that most walls lie along the axes: four times the angle is the same for all of them.
        static Quaternion Turn(List<RoomTidy.FlatPlace> flats)
        {
            float x = 0f, y = 0f;
            foreach (var flat in flats)
            {
                if (Mathf.Abs(flat.Way.y) > 0.15f)
                    continue;
                var angle = 4f * Mathf.Atan2(flat.Way.z, flat.Way.x);
                x += flat.Area * Mathf.Cos(angle);
                y += flat.Area * Mathf.Sin(angle);
            }
            return Quaternion.AngleAxis(Mathf.Atan2(y, x) / 4f * Mathf.Rad2Deg, Vector3.up);
        }

        // The room's large surfaces: one for all the flat places in it that lie in one plane.
        static List<Surface> Surfaces(List<RoomTidy.FlatPlace> flats, Quaternion turn)
        {
            flats.Sort((a, b) => b.Area.CompareTo(a.Area));
            var groups = new List<(Surface surface, Vector3 ways, float ats)>();
            foreach (var flat in flats)
            {
                var middle = turn * flat.Middle;
                var way = Straightened(turn * flat.Way, out var straight);
                var found = -1;
                for (var i = 0; i < groups.Count && found < 0; i++)
                {
                    var surface = groups[i].surface;
                    if (Vector3.Dot(surface.Way, way) > k_Alike && Mathf.Abs(Vector3.Dot(middle, surface.Way) - surface.At) < (straight ? k_Same : k_SameSlope))
                        found = i;
                }
                var top = flat.Area > 0.3f ? flat.Top : float.MinValue;
                if (found < 0)
                {
                    groups.Add((new Surface { Way = way, At = Vector3.Dot(middle, way), Area = flat.Area, Top = top }, flat.Area * way, flat.Area * Vector3.Dot(middle, way)));
                    continue;
                }
                var (known, ways, ats) = groups[found];
                known.Area += flat.Area;
                known.Top = Mathf.Max(known.Top, top);
                groups[found] = (known, ways + flat.Area * way, ats + flat.Area * Vector3.Dot(middle, known.Way));
            }
            var surfaces = new List<Surface>();
            foreach (var (group, _, ats) in groups)
            {
                var surface = group;
                surface.At = ats / surface.Area;
                if (surface.Area >= k_LeastSurface)
                    surfaces.Add(surface);
            }
            surfaces.Sort((a, b) => b.Area.CompareTo(a.Area));
            if (surfaces.Count > k_MostSurfaces)
                surfaces.RemoveRange(k_MostSurfaces, surfaces.Count - k_MostSurfaces);
            var real = surfaces.Count;
            for (var i = 0; i < real; i++)
            {
                var wall = surfaces[i];
                if (Mathf.Abs(wall.Way.y) > 0.1f || wall.Area < k_LeastWithTop || wall.Top == float.MinValue)
                    continue;
                var isKnown = false;
                foreach (var other in surfaces)
                    isKnown |= Mathf.Abs(other.Way.y) > 0.9f && Mathf.Abs(other.At * other.Way.y - wall.Top) < k_TopApart;
                if (!isKnown)
                    surfaces.Add(new Surface { Way = Vector3.up, At = wall.Top, IsGuess = true });
            }
            return surfaces;
        }

        static Vector3 Straightened(Vector3 way, out bool straight)
        {
            straight = true;
            if (Mathf.Abs(way.x) > k_Straight)
                return new Vector3(Mathf.Sign(way.x), 0f, 0f);
            if (Mathf.Abs(way.y) > k_Straight)
                return new Vector3(0f, Mathf.Sign(way.y), 0f);
            if (Mathf.Abs(way.z) > k_Straight)
                return new Vector3(0f, 0f, Mathf.Sign(way.z));
            straight = false;
            return way;
        }

        static (Vector3, Vector3) Bounds(List<RoomTidy.FlatPlace> flats, Quaternion turn, List<Surface> surfaces)
        {
            Vector3 least = float.MaxValue * Vector3.one, most = float.MinValue * Vector3.one;
            foreach (var flat in flats)
            {
                var (way, middle) = (Straightened(turn * flat.Way, out _), turn * flat.Middle);
                var isIn = false;
                foreach (var surface in surfaces)
                    isIn |= !surface.IsGuess && Vector3.Dot(surface.Way, way) > k_Alike && Mathf.Abs(Vector3.Dot(middle, surface.Way) - surface.At) < k_SameSlope;
                if (!isIn)
                    continue;
                foreach (var point in flat.Points)
                {
                    var p = turn * point;
                    least = Vector3.Min(least, p);
                    most = Vector3.Max(most, p);
                }
            }
            return (least - k_Margin * Vector3.one, most + k_Margin * Vector3.one);
        }

        struct Sample
        {
            public Vector3 At;
            public Vector3 Way;
            public float Area;
            // How far it is in front of the shell, once that's known.
            public float Out;
        }

        // The scan as small pieces that each face one way.
        static List<Sample> Samples(Vector3[] points, int[] triangles)
        {
            var samples = new List<Sample>(triangles.Length / 3);
            for (var i = 0; i + 2 < triangles.Length; i += 3)
                Add(points[triangles[i]], points[triangles[i + 1]], points[triangles[i + 2]], 0);
            return samples;

            void Add(Vector3 a, Vector3 b, Vector3 c, int depth)
            {
                float ab = (b - a).sqrMagnitude, bc = (c - b).sqrMagnitude, ca = (a - c).sqrMagnitude;
                var longest = Mathf.Max(ab, Mathf.Max(bc, ca));
                if (longest > 0.0016f && depth < 12)
                {
                    // Halved across its longest side.
                    if (longest == ab)
                    {
                        Add(a, (a + b) / 2f, c, depth + 1);
                        Add((a + b) / 2f, b, c, depth + 1);
                    }
                    else if (longest == bc)
                    {
                        Add(a, b, (b + c) / 2f, depth + 1);
                        Add(a, (b + c) / 2f, c, depth + 1);
                    }
                    else
                    {
                        Add(a, b, (c + a) / 2f, depth + 1);
                        Add((c + a) / 2f, b, c, depth + 1);
                    }
                    return;
                }
                var face = Vector3.Cross(b - a, c - a);
                var size = face.magnitude;
                if (size > 1e-10f)
                    samples.Add(new Sample { At = (a + b + c) / 3f, Way = face / size, Area = size / 2f });
            }
        }

        // Small cubes, and which way what was scanned in each faces.
        sealed class Grid
        {
            public readonly Vector3 From;
            public readonly float Cube;
            public readonly int X, Y, Z;
            public readonly Vector3[] Ways;

            public Grid(Vector3 least, Vector3 most, float cube)
            {
                From = least;
                var size = most - least;
                while (size.x / cube * (size.y / cube) * (size.z / cube) > k_MostCubes)
                    cube *= 1.1f;
                Cube = cube;
                X = Mathf.CeilToInt(size.x / cube) + 1;
                Y = Mathf.CeilToInt(size.y / cube) + 1;
                Z = Mathf.CeilToInt(size.z / cube) + 1;
                Ways = new Vector3[X * Y * Z];
            }

            public int IndexOf(Vector3 p)
            {
                float x = (p.x - From.x) / Cube, y = (p.y - From.y) / Cube, z = (p.z - From.z) / Cube;
                return x < 0f || y < 0f || z < 0f || x >= X || y >= Y || z >= Z ? -1 : ((int)x * Y + (int)y) * Z + (int)z;
            }

            public Vector3 MiddleOf(int x, int y, int z) => From + Cube * new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);

            public void Add(in Sample sample)
            {
                var i = IndexOf(sample.At);
                if (i >= 0)
                    Ways[i] += sample.Area * sample.Way;
            }

            // Ways of length 1, or none where there's next to nothing.
            public void Settle()
            {
                var least = 0.06f * Cube * Cube;
                for (var i = 0; i < Ways.Length; i++)
                {
                    var size = Ways[i].magnitude;
                    Ways[i] = size > least ? Ways[i] / size : Vector3.zero;
                }
            }

            // What's first met that way: 1 if it faces here, -1 if that's its back, otherwise 0. inside: where what's beyond doesn't count; leaving it gives outside.
            public float Look(Vector3 from, Vector3 way, bool[] inside, float outside)
            {
                var step = 0.8f * Cube * way;
                var p = from + step;
                for (var i = 1; i < 2000; i++, p += step)
                {
                    var at = IndexOf(p);
                    if (at < 0)
                        return outside;
                    if (inside != null && !inside[at])
                        return outside;
                    var found = Ways[at];
                    if (found.x == 0f && found.y == 0f && found.z == 0f)
                        continue;
                    var facing = Vector3.Dot(found, way);
                    return facing < -0.05f ? 1f : facing > 0.05f ? -1f : 0f;
                }
                return outside;
            }
        }

        // All around, evenly.
        static Vector3[] AllAround(int count)
        {
            var ways = new Vector3[count];
            for (var i = 0; i < count; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / count, turn = Mathf.PI * (1f + Mathf.Sqrt(5f)) * (i + 0.5f), around = Mathf.Sqrt(1f - y * y);
                ways[i] = new Vector3(around * Mathf.Cos(turn), y, around * Mathf.Sin(turn));
            }
            return ways;
        }

        // ---- The shell

        static List<Cell> CutCells(List<Surface> surfaces, Vector3 a, Vector3 b)
        {
            var world = new Cell();
            world.Sides.Add((-1, new[] { a, new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, a.y, b.z) }));
            world.Sides.Add((-1, new[] { new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), b, new Vector3(b.x, b.y, a.z) }));
            world.Sides.Add((-1, new[] { a, new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, a.y, a.z) }));
            world.Sides.Add((-1, new[] { new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), b, new Vector3(a.x, b.y, b.z) }));
            world.Sides.Add((-1, new[] { a, new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z) }));
            world.Sides.Add((-1, new[] { new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), b, new Vector3(b.x, a.y, b.z) }));
            var cells = new List<Cell> { world };
            for (var i = 0; i < surfaces.Count && cells.Count < k_MostCells; i++)
            {
                var next = new List<Cell>(cells.Count * 3 / 2);
                foreach (var cell in cells)
                    Split(cell, i, surfaces[i], next);
                cells = next;
            }
            foreach (var cell in cells)
            {
                var count = 0;
                foreach (var (_, corners) in cell.Sides)
                    foreach (var corner in corners)
                    {
                        cell.Middle += corner;
                        count++;
                    }
                cell.Middle /= count;
                foreach (var (_, corners) in cell.Sides)
                    for (var j = 1; j + 1 < corners.Length; j++)
                        cell.Size += Mathf.Abs(Vector3.Dot(corners[0] - cell.Middle, Vector3.Cross(corners[j] - cell.Middle, corners[j + 1] - cell.Middle))) / 6f;
            }
            return cells;
        }

        static void Split(Cell cell, int name, in Surface surface, List<Cell> into)
        {
            const float touches = 1e-3f;
            float least = float.MaxValue, most = float.MinValue;
            foreach (var (_, corners) in cell.Sides)
                foreach (var corner in corners)
                {
                    var off = Vector3.Dot(corner, surface.Way) - surface.At;
                    least = Mathf.Min(least, off);
                    most = Mathf.Max(most, off);
                }
            if (least > -touches || most < touches)
            {
                into.Add(cell);
                return;
            }
            var edge = new List<Vector3>();
            foreach (var side in new[] { 1f, -1f })
            {
                var half = new Cell();
                foreach (var (other, corners) in cell.Sides)
                {
                    var clipped = Clipped(corners, side * surface.Way, side * surface.At, side > 0f ? edge : null);
                    if (clipped.Length > 2 && AreaOf(clipped) > 1e-7f)
                        half.Sides.Add((other, clipped));
                }
                if (edge.Count > 2)
                    half.Sides.Add((name, InOrder(edge, surface.Way)));
                into.Add(half);
            }
        }

        // The part of it, which has no dents, on this side of a plane. edge: also gives where the plane goes through it.
        public static Vector3[] Clipped(Vector3[] corners, Vector3 way, float at, List<Vector3> edge)
        {
            const float on = 1e-5f;
            var kept = new List<Vector3>(corners.Length + 1);
            for (var i = 0; i < corners.Length; i++)
            {
                Vector3 p = corners[i], q = corners[(i + 1) % corners.Length];
                float offP = Vector3.Dot(p, way) - at, offQ = Vector3.Dot(q, way) - at;
                if (offP >= -on)
                    kept.Add(p);
                if (Mathf.Abs(offP) <= on)
                {
                    Note(p);
                }
                else if (offP > on && offQ < -on || offP < -on && offQ > on)
                {
                    var cut = Vector3.Lerp(p, q, offP / (offP - offQ));
                    kept.Add(cut);
                    Note(cut);
                }
            }
            return kept.ToArray();

            void Note(Vector3 p)
            {
                if (edge == null)
                    return;
                foreach (var known in edge)
                    if ((known - p).sqrMagnitude < 1e-8f)
                        return;
                edge.Add(p);
            }
        }

        static Vector3[] InOrder(List<Vector3> corners, Vector3 way)
        {
            var middle = Vector3.zero;
            foreach (var corner in corners)
                middle += corner / corners.Count;
            var x = Vector3.Cross(way, Mathf.Abs(way.x) < 0.8f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(way, x);
            var turns = new float[corners.Count];
            var ordered = corners.ToArray();
            for (var i = 0; i < turns.Length; i++)
                turns[i] = Mathf.Atan2(Vector3.Dot(ordered[i] - middle, y), Vector3.Dot(ordered[i] - middle, x));
            Array.Sort(turns, ordered);
            return ordered;
        }

        public static float AreaOf(Vector3[] corners)
        {
            var sum = Vector3.zero;
            for (var i = 1; i + 1 < corners.Length; i++)
                sum += Vector3.Cross(corners[i] - corners[0], corners[i + 1] - corners[0]);
            return sum.magnitude / 2f;
        }

        // Where two cells touch. Every surface cuts every cell, so each side is exactly one other cell's.
        static List<Border> Borders(List<Cell> cells, List<Surface> surfaces, Grid seen)
        {
            var bySurface = new List<(Vector3 middle, int cell, Vector3[] corners)>[surfaces.Count];
            for (var i = 0; i < cells.Count; i++)
                foreach (var (surface, corners) in cells[i].Sides)
                {
                    if (surface < 0)
                        continue;
                    var middle = Vector3.zero;
                    foreach (var corner in corners)
                        middle += corner / corners.Length;
                    (bySurface[surface] ??= new List<(Vector3, int, Vector3[])>()).Add((middle, i, corners));
                }
            var borders = new List<Border>();
            for (var surface = 0; surface < bySurface.Length; surface++)
            {
                var sides = bySurface[surface];
                if (sides == null)
                    continue;
                var (way, at) = (surfaces[surface].Way, surfaces[surface].At);
                var behind = new List<int>();
                for (var i = 0; i < sides.Count; i++)
                    if (Vector3.Dot(cells[sides[i].cell].Middle, way) < at)
                        behind.Add(i);
                foreach (var (middle, cell, corners) in sides)
                {
                    if (Vector3.Dot(cells[cell].Middle, way) < at)
                        continue;
                    foreach (var other in behind)
                    {
                        if ((sides[other].middle - middle).sqrMagnitude > 4e-6f)
                            continue;
                        var (front, back) = HowSeen(corners, way, seen);
                        borders.Add(new Border { Front = cell, Back = sides[other].cell, Surface = surface, Corners = corners, Area = AreaOf(corners), SeenFront = front, SeenBack = back });
                        break;
                    }
                }
            }
            return borders;
        }

        // Which share of it was scanned, from in front and from behind.
        static (float front, float back) HowSeen(Vector3[] corners, Vector3 way, Grid seen)
        {
            int all = 0, front = 0, back = 0;
            for (var i = 1; i + 1 < corners.Length; i++)
            {
                Vector3 a = corners[0], b = corners[i] - a, c = corners[i + 1] - a;
                var count = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Vector3.Cross(b, c).magnitude) / 0.07f), 1, 60);
                for (var u = 0; u < count; u++)
                    for (var v = 0; v < count; v++)
                    {
                        float x = (u + 0.5f) / count, y = (v + 0.5f) / count;
                        if (x + y > 1f)
                            (x, y) = (1f - x, 1f - y);
                        var p = a + x * b + y * c;
                        bool isFront = false, isBack = false;
                        for (var off = -1.5f; off < 1.6f; off++)
                        {
                            var at = seen.IndexOf(p + off * seen.Cube * way);
                            var facing = at < 0 ? 0f : Vector3.Dot(seen.Ways[at], way);
                            isFront |= facing > 0.7f;
                            isBack |= facing < -0.7f;
                        }
                        all++;
                        front += isFront ? 1 : 0;
                        back += isBack ? 1 : 0;
                    }
            }
            return ((float)front / all, (float)back / all);
        }

        // From 1, where only fronts are seen, as in the open, to -1, where only backs are.
        static float[] Votes(List<Cell> cells, Grid seen)
        {
            var random = new System.Random(1);
            var ways = AllAround(k_Rays);
            var votes = new float[cells.Count];
            for (var i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                var count = Mathf.Clamp((int)(12f * cell.Size), 4, 40);
                var sum = 0f;
                for (var j = 0; j < count; j++)
                {
                    // Somewhere on the way from its middle to somewhere on its sides: it has no dents, so that's in it.
                    var corners = cell.Sides[random.Next(cell.Sides.Count)].corners;
                    var k = 1 + random.Next(corners.Length - 2);
                    float u = (float)random.NextDouble(), v = (float)random.NextDouble();
                    if (u + v > 1f)
                        (u, v) = (1f - u, 1f - v);
                    var side = corners[0] + u * (corners[k] - corners[0]) + v * (corners[k + 1] - corners[0]);
                    var from = Vector3.Lerp(cell.Middle, side, 0.95f * Mathf.Pow((float)random.NextDouble(), 1f / 3f));
                    foreach (var way in ways)
                        sum += seen.Look(from, way, null, 0f);
                }
                votes[i] = sum / (count * ways.Length);
            }
            return votes;
        }

        // Which cells are open: the choice that goes against the least of what was seen, with the least shell that wasn't. Found as the narrowest place between the open and the solid
        // in a net of pipes as wide as each border is worth.
        static bool[] Cut(List<Cell> cells, List<Border> borders, float[] votes)
        {
            var wants = new float[cells.Count];
            for (var i = 0; i < wants.Length; i++)
                wants[i] = votes[i] * Mathf.Min(k_MostVotes, k_VotePerCubicMeter * cells[i].Size);
            var net = new Net(cells.Count + 2);
            int source = cells.Count, sink = cells.Count + 1;
            foreach (var border in borders)
            {
                var toFront = border.Area * (border.SeenFront - border.SeenBack);
                wants[border.Front] += toFront;
                wants[border.Back] -= toFront;
                var width = border.Area * (k_Unseen * (1f - Mathf.Max(border.SeenFront, border.SeenBack)) + k_Any);
                net.Add(border.Front, border.Back, width, width);
            }
            for (var i = 0; i < wants.Length; i++)
            {
                foreach (var (surface, _) in cells[i].Sides)
                    if (surface < 0)
                        wants[i] = -1e4f;
                if (wants[i] > 0f)
                    net.Add(source, i, wants[i], 0f);
                else
                    net.Add(i, sink, -wants[i], 0f);
            }
            return net.Reached(source, sink);
        }

        // Dinic's way of filling the pipes.
        sealed class Net
        {
            const float k_None = 1e-5f;
            readonly List<int> m_To = new();
            readonly List<float> m_Left = new();
            readonly List<int>[] m_From;
            readonly int[] m_Level;
            readonly int[] m_Next;

            public Net(int count)
            {
                m_From = new List<int>[count];
                for (var i = 0; i < count; i++)
                    m_From[i] = new List<int>();
                m_Level = new int[count];
                m_Next = new int[count];
            }

            public void Add(int a, int b, float there, float back)
            {
                m_From[a].Add(m_To.Count);
                m_To.Add(b);
                m_Left.Add(there);
                m_From[b].Add(m_To.Count);
                m_To.Add(a);
                m_Left.Add(back);
            }

            public bool[] Reached(int source, int sink)
            {
                while (Levels(source) && m_Level[sink] >= 0)
                {
                    Array.Clear(m_Next, 0, m_Next.Length);
                    while (Push(source, sink, float.MaxValue) > 0f)
                    {
                    }
                }
                var reached = new bool[m_From.Length - 2];
                for (var i = 0; i < reached.Length; i++)
                    reached[i] = m_Level[i] >= 0;
                return reached;
            }

            bool Levels(int source)
            {
                Array.Fill(m_Level, -1);
                m_Level[source] = 0;
                var line = new Queue<int>();
                line.Enqueue(source);
                while (line.Count > 0)
                {
                    var at = line.Dequeue();
                    foreach (var pipe in m_From[at])
                    {
                        if (m_Left[pipe] <= k_None || m_Level[m_To[pipe]] >= 0)
                            continue;
                        m_Level[m_To[pipe]] = m_Level[at] + 1;
                        line.Enqueue(m_To[pipe]);
                    }
                }
                return true;
            }

            // As deep as there are cells on the way, which is a few dozen.
            float Push(int at, int sink, float most)
            {
                if (at == sink)
                    return most;
                for (; m_Next[at] < m_From[at].Count; m_Next[at]++)
                {
                    var pipe = m_From[at][m_Next[at]];
                    var to = m_To[pipe];
                    if (m_Left[pipe] <= k_None || m_Level[to] != m_Level[at] + 1)
                        continue;
                    var through = Push(to, sink, Mathf.Min(most, m_Left[pipe]));
                    if (through <= 0f)
                        continue;
                    m_Left[pipe] -= through;
                    m_Left[pipe ^ 1] += through;
                    return through;
                }
                return 0f;
            }
        }

        static void AddSide(List<Vector3> points, List<int> triangles, in Border border, Vector3 way, bool front)
        {
            var corners = border.Corners;
            // Sides that meet share their corners, so nothing that slides over the edge between two can catch on it.
            var names = new int[corners.Length];
            for (var i = 0; i < corners.Length; i++)
            {
                names[i] = points.FindIndex(p => (p - corners[i]).sqrMagnitude < 1e-6f);
                if (names[i] >= 0)
                    continue;
                names[i] = points.Count;
                points.Add(corners[i]);
            }
            var face = Vector3.zero;
            for (var i = 1; i + 1 < corners.Length; i++)
                face += Vector3.Cross(corners[i] - corners[0], corners[i + 1] - corners[0]);
            // Towards the open.
            var turned = Vector3.Dot(face, way) > 0f != front;
            for (var i = 1; i + 1 < corners.Length; i++)
            {
                int a = names[0], b = names[turned ? i + 1 : i], c = names[turned ? i : i + 1];
                if (a == b || b == c || c == a)
                    continue;
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
        }

        // ---- Where the shell is only a guess

        // So fine it's looked at, in meters; a gap has room for a square of so many of these each way, and this much area.
        const float k_GapCell = 0.1f;
        const int k_GapSquare = 4;
        const float k_LeastGap = 0.35f;
        const int k_MostGaps = 8;
        // What stands this near in front hides the wall behind it, which is then a wall.
        const float k_Hides = 0.9f;
        const float k_ToEnd = 0.2f;

        // The large places in walls and roof that weren't scanned though nothing stood before them. Never the floor: that's under things, and something has to hold them up.
        static List<RoomGap> FindGaps(List<Border> shell, List<Surface> surfaces, bool[] open, Grid seen)
        {
            var gaps = new List<RoomGap>();
            var sides = new Dictionary<(int, bool), List<Border>>();
            foreach (var border in shell)
            {
                var key = (border.Surface, open[border.Front]);
                if (!sides.TryGetValue(key, out var borders))
                    sides[key] = borders = new List<Border>();
                borders.Add(border);
            }
            foreach (var ((surface, front), borders) in sides)
            {
                var way = surfaces[surface].Way;
                var toRoom = front ? way : -way;
                if (toRoom.y > 0.5f)
                    continue;
                var rotation = Quaternion.LookRotation(-toRoom, Mathf.Abs(toRoom.y) > 0.95f ? Vector3.forward : Vector3.up);
                Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up;
                Vector2 least = float.MaxValue * Vector2.one, most = -least;
                foreach (var border in borders)
                    foreach (var corner in border.Corners)
                    {
                        var at = new Vector2(Vector3.Dot(corner, right), Vector3.Dot(corner, up));
                        least = Vector2.Min(least, at);
                        most = Vector2.Max(most, at);
                    }
                int wide = Mathf.CeilToInt((most.x - least.x) / k_GapCell), high = Mathf.CeilToInt((most.y - least.y) / k_GapCell);
                var unseen = new bool[wide, high];
                for (var x = 0; x < wide; x++)
                    for (var y = 0; y < high; y++)
                    {
                        var p = surfaces[surface].At * way + (least.x + (x + 0.5f) * k_GapCell) * right + (least.y + (y + 0.5f) * k_GapCell) * up;
                        var isOn = false;
                        foreach (var border in borders)
                            isOn = isOn || IsOver(p, border, way, 0f);
                        unseen[x, y] = isOn && !IsSeen(p, toRoom, seen);
                    }
                FindIn(unseen, wide, high, (from, to) =>
                {
                    Vector2 a = least + k_GapCell * (Vector2)from, b = least + k_GapCell * (Vector2)to;
                    // A doorway goes down to the floor.
                    a = new Vector2(a.x - least.x < k_ToEnd ? least.x : a.x, a.y - least.y < k_ToEnd ? least.y : a.y);
                    b = new Vector2(most.x - b.x < k_ToEnd ? most.x : b.x, most.y - b.y < k_ToEnd ? most.y : b.y);
                    var middle = (a + b) / 2f;
                    gaps.Add(new RoomGap { position = surfaces[surface].At * way + middle.x * right + middle.y * up, rotation = rotation, size = b - a });
                });
            }
            gaps.Sort((a, b) => (b.size.x * b.size.y).CompareTo(a.size.x * a.size.y));
            if (gaps.Count > k_MostGaps)
                gaps.RemoveRange(k_MostGaps, gaps.Count - k_MostGaps);
            return gaps;
        }

        // Scanned, or behind something that was.
        static bool IsSeen(Vector3 p, Vector3 toRoom, Grid seen)
        {
            for (var off = -2f; off * seen.Cube < k_Hides; off += 0.8f)
            {
                var at = seen.IndexOf(p + off * seen.Cube * toRoom);
                if (at >= 0 && seen.Ways[at] != Vector3.zero)
                    return true;
            }
            return false;
        }

        // Each place where squares of these are free, as a rectangle around most of it.
        static void FindIn(bool[,] free, int wide, int high, Action<Vector2Int, Vector2Int> found)
        {
            var isIn = new bool[wide, high];
            for (var x = 0; x + k_GapSquare <= wide; x++)
                for (var y = 0; y + k_GapSquare <= high; y++)
                {
                    var all = true;
                    for (var i = 0; i < k_GapSquare * k_GapSquare && all; i++)
                        all = free[x + i % k_GapSquare, y + i / k_GapSquare];
                    for (var i = 0; i < k_GapSquare * k_GapSquare && all; i++)
                        isIn[x + i % k_GapSquare, y + i / k_GapSquare] = true;
                }
            var line = new List<Vector2Int>();
            var steps = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            for (var i = 0; i < wide * high; i++)
            {
                var start = new Vector2Int(i % wide, i / wide);
                if (!isIn[start.x, start.y])
                    continue;
                line.Clear();
                line.Add(start);
                isIn[start.x, start.y] = false;
                for (var j = 0; j < line.Count; j++)
                    foreach (var step in steps)
                    {
                        var next = line[j] + step;
                        if (next.x < 0 || next.y < 0 || next.x >= wide || next.y >= high || !isIn[next.x, next.y])
                            continue;
                        isIn[next.x, next.y] = false;
                        line.Add(next);
                    }
                if (line.Count * k_GapCell * k_GapCell < k_LeastGap)
                    continue;
                Vector2Int from = start, to = start;
                foreach (var at in line)
                {
                    from = Vector2Int.Min(from, at);
                    to = Vector2Int.Max(to, at);
                }
                to += Vector2Int.one;
                // Without the thin ends.
                while (to.x - from.x > k_GapSquare && 2 * line.FindAll(p => p.x == from.x).Count < to.y - from.y)
                    from.x++;
                while (to.x - from.x > k_GapSquare && 2 * line.FindAll(p => p.x == to.x - 1).Count < to.y - from.y)
                    to.x--;
                while (to.y - from.y > k_GapSquare && 2 * line.FindAll(p => p.y == from.y && p.x >= from.x && p.x < to.x).Count < to.x - from.x)
                    from.y++;
                while (to.y - from.y > k_GapSquare && 2 * line.FindAll(p => p.y == to.y - 1 && p.x >= from.x && p.x < to.x).Count < to.x - from.x)
                    to.y--;
                found(from, to);
            }
        }

        // ---- What stands in it

        static RoomMesh Things(List<Sample> samples, List<Surface> surfaces, List<Cell> cells, List<Border> shell, bool[] open, ref Report report)
        {
            Vector3 least = float.MaxValue * Vector3.one, most = float.MinValue * Vector3.one;
            foreach (var border in shell)
                foreach (var corner in border.Corners)
                {
                    least = Vector3.Min(least, corner);
                    most = Vector3.Max(most, corner);
                }
            var grid = new Grid(least - 3f * k_Cube * Vector3.one, most + 3f * k_Cube * Vector3.one, k_Cube);
            var inside = Inside(grid, surfaces, cells, open);
            var things = new List<Sample>();
            foreach (var sample in samples)
            {
                grid.Add(sample);
                var at = grid.IndexOf(sample.At);
                if (at < 0 || !inside[at] || IsShell(sample, surfaces, shell, open, out var out_))
                    continue;
                var thing = sample;
                thing.Out = out_;
                things.Add(thing);
            }
            grid.Settle();
            things = WithoutCrumbs(things, grid);
            var tops = Tops(samples, surfaces, shell, open, grid, inside);
            if (things.Count == 0 && tops.Count == 0)
                return null;
            report.Tops = tops.Count;
            foreach (var top in tops)
            {
                report.TopArea += top.Area;
                report.TopSeen += Mathf.Min(top.SeenArea, top.Area);
            }
            var field = Field(things, grid, inside);
            foreach (var top in tops)
                Lay(top, field, grid, inside);
            Closed(field, grid, inside);
            return Surrounded(field, grid, inside, surfaces, shell);
        }

        static List<RoomTops.Top> Tops(List<Sample> samples, List<Surface> surfaces, List<Border> shell, bool[] open, Grid grid, bool[] inside)
        {
            float floor = 0f, largest = 0f;
            foreach (var border in shell)
                if (Mathf.Abs(surfaces[border.Surface].Way.y) > 0.95f && open[border.Front] == surfaces[border.Surface].Way.y > 0f && border.Area > largest)
                    (floor, largest) = (surfaces[border.Surface].At * Mathf.Sign(surfaces[border.Surface].Way.y), border.Area);
            var seen = new List<RoomTops.Seen>();
            foreach (var sample in samples)
            {
                var at = grid.IndexOf(sample.At);
                // What's on the edge of the room is in it as well as not.
                if (at >= 0 && (inside[at] || at + 2 * grid.Z < inside.Length && inside[at + 2 * grid.Z]))
                    seen.Add(new RoomTops.Seen { At = sample.At, Way = sample.Way, Area = sample.Area });
            }
            return largest > 0f ? RoomTops.Find(seen, floor, new Vector2(grid.From.x, grid.From.z), grid.Cube, grid.X, grid.Z) : new List<RoomTops.Top>();
        }

        // Makes a top solid: flat above, but for what stands on it, and with an edge all around.
        static void Lay(RoomTops.Top top, float[] field, Grid grid, bool[] inside)
        {
            var high = (top.Height - grid.From.y) / grid.Cube;
            for (var x = 0; x < grid.X; x++)
                for (var z = 0; z < grid.Z; z++)
                {
                    var column = x * grid.Z + z;
                    var out_ = top.Out[column] / grid.Cube;
                    if (out_ >= 1f)
                        continue;
                    for (var y = Mathf.Max(0, (int)high - 4); y <= Mathf.Min(grid.Y - 1, (int)high + 3); y++)
                    {
                        var at = (x * grid.Y + y) * grid.Z + z;
                        if (!inside[at])
                            continue;
                        float over = y + 0.5f - high, off = Mathf.Max(over, Mathf.Max(-over - k_TopThick, out_));
                        field[at] = out_ < -0.25f && over > -1f && !top.Holds[column] ? Mathf.Clamp(over, -1f, 1f) : Mathf.Min(field[at], Mathf.Clamp(off, -1f, 1f));
                    }
                }
        }

        // Which cubes are in the open cells. Which side of every surface a place is on says which cell it's in.
        static bool[] Inside(Grid grid, List<Surface> surfaces, List<Cell> cells, bool[] open)
        {
            var bySides = new Dictionary<ulong, bool>();
            for (var i = 0; i < cells.Count; i++)
                bySides[SidesOf(cells[i].Middle, surfaces)] = open[i];
            var inside = new bool[grid.Ways.Length];
            var at = 0;
            for (var x = 0; x < grid.X; x++)
                for (var y = 0; y < grid.Y; y++)
                {
                    var (last, lastIs) = (ulong.MaxValue, false);
                    for (var z = 0; z < grid.Z; z++, at++)
                    {
                        var sides = SidesOf(grid.MiddleOf(x, y, z), surfaces);
                        if (sides != last)
                            (last, lastIs) = (sides, bySides.TryGetValue(sides, out var isOpen) && isOpen);
                        inside[at] = lastIs;
                    }
                }
            return inside;
        }

        static ulong SidesOf(Vector3 p, List<Surface> surfaces)
        {
            var sides = 0ul;
            for (var i = 0; i < surfaces.Count && i < 63; i++)
            {
                var surface = surfaces[i];
                if (p.x * surface.Way.x + p.y * surface.Way.y + p.z * surface.Way.z > surface.At)
                    sides |= 1ul << i;
            }
            return sides;
        }

        // out_: if it isn't, how far in front of it, in meters.
        static bool IsShell(in Sample sample, List<Surface> surfaces, List<Border> shell, bool[] open, out float out_)
        {
            out_ = float.MaxValue;
            foreach (var border in shell)
            {
                var surface = surfaces[border.Surface];
                var side = open[border.Front] ? 1f : -1f;
                var off = side * (Vector3.Dot(sample.At, surface.Way) - surface.At);
                if (off > k_StandsOut || off < -k_IsShellFacing || !IsOver(sample.At, border, surface.Way, 0.03f))
                    continue;
                if (off <= k_IsShell || off <= k_IsShellFacing && side * Vector3.Dot(sample.Way, surface.Way) >= 0.8f)
                    return true;
                out_ = Mathf.Min(out_, off);
            }
            return false;
        }

        // Whether a place is over a side, or this near to being.
        static bool IsOver(Vector3 p, in Border border, Vector3 way, float beside)
        {
            var corners = border.Corners;
            var turn = 0f;
            for (var i = 0; i < corners.Length; i++)
            {
                Vector3 from = corners[i], along = corners[(i + 1) % corners.Length] - from;
                var length = along.magnitude;
                if (length < 1e-5f)
                    continue;
                var off = Vector3.Dot(Vector3.Cross(way, along), p - from) / length;
                if (turn == 0f)
                    turn = Vector3.Dot(Vector3.Cross(way, along), corners[(i + 2) % corners.Length] - from) >= 0f ? 1f : -1f;
                if (turn * off < -beside)
                    return false;
            }
            return true;
        }

        // Those of pieces that are large enough to be something, by what of them stands out from the shell; two that are within two cubes are one piece. What's nearer to the shell
        // is only kept right beside those, as the foot of a cupboard is: elsewhere it's the wall itself, measured a little off.
        static List<Sample> WithoutCrumbs(List<Sample> samples, Grid grid)
        {
            var areas = new Dictionary<int, float>();
            foreach (var sample in samples)
            {
                if (sample.Out < k_StandsOut)
                    continue;
                var at = grid.IndexOf(sample.At);
                areas.TryGetValue(at, out var area);
                areas[at] = area + sample.Area;
            }
            var seen = new HashSet<int>();
            var isKept = new HashSet<int>();
            var line = new List<int>();
            foreach (var start in areas.Keys)
            {
                if (!seen.Add(start))
                    continue;
                line.Clear();
                line.Add(start);
                var sum = 0f;
                for (var i = 0; i < line.Count; i++)
                {
                    sum += areas[line[i]];
                    for (var x = -2; x <= 2; x++)
                        for (var y = -2; y <= 2; y++)
                            for (var z = -2; z <= 2; z++)
                            {
                                var other = line[i] + (x * grid.Y + y) * grid.Z + z;
                                if (areas.ContainsKey(other) && seen.Add(other))
                                    line.Add(other);
                            }
                }
                if (sum < k_LeastThing)
                    continue;
                foreach (var cube in line)
                    for (var x = -k_Beside; x <= k_Beside; x++)
                        for (var y = -k_Beside; y <= k_Beside; y++)
                            for (var z = -k_Beside; z <= k_Beside; z++)
                                if (x * x + y * y + z * z <= k_Beside * k_Beside)
                                    isKept.Add(cube + (x * grid.Y + y) * grid.Z + z);
            }
            var kept = new List<Sample>();
            foreach (var sample in samples)
            {
                var at = grid.IndexOf(sample.At);
                // What stands out but belongs to nothing large is left out too.
                if (isKept.Contains(at))
                    kept.Add(sample);
            }
            return kept;
        }

        // How far each cube is outside things, in cubes and up to 1; less than 0 within them.
        static float[] Field(List<Sample> things, Grid grid, bool[] inside)
        {
            var count = grid.Ways.Length;
            var field = new float[count];
            Array.Fill(field, 1f);
            // By the nearest of what was scanned: how far to its front.
            var offs = new float[count];
            var weights = new float[count];
            var nearest = new byte[count];
            int stepX = grid.Y * grid.Z, stepY = grid.Z;
            foreach (var sample in things)
            {
                var p = (sample.At - grid.From) / grid.Cube;
                int cx = (int)p.x, cy = (int)p.y, cz = (int)p.z;
                for (var x = Mathf.Max(0, cx - k_Reach); x <= Mathf.Min(grid.X - 1, cx + k_Reach); x++)
                    for (var y = Mathf.Max(0, cy - k_Reach); y <= Mathf.Min(grid.Y - 1, cy + k_Reach); y++)
                        for (var z = Mathf.Max(0, cz - k_Reach); z <= Mathf.Min(grid.Z - 1, cz + k_Reach); z++)
                        {
                            var off = new Vector3(x + 0.5f - p.x, y + 0.5f - p.y, z + 0.5f - p.z);
                            var far = off.sqrMagnitude;
                            if (far > 4f)
                                continue;
                            var weight = sample.Area * Mathf.Exp(-1.3f * far);
                            var at = x * stepX + y * stepY + z;
                            weights[at] += weight;
                            offs[at] += weight * Vector3.Dot(off, sample.Way);
                            // 255 on it, 0 two cubes away.
                            var near = (byte)(255f * (1f - Mathf.Sqrt(far) / 2f));
                            if (near > nearest[at])
                                nearest[at] = near;
                        }
            }
            var judged = Around(things, grid, inside);
            // Away from that, by what can be seen from there, for every other cube each way: that changes slowly.
            var ways = AllAround(k_ThingRays);
            var votes = new Dictionary<int, float>();
            foreach (var at in judged)
            {
                int x = at / stepX, y = at % stepX / stepY, z = at % stepY;
                var own = nearest[at] / 127.5f;
                // How much the scan itself counts here: all of it within 0.9 cubes, nothing beyond 1.5.
                var share = Mathf.Clamp01((own - 0.5f) / 0.6f);
                var value = weights[at] > 0f ? Mathf.Clamp(offs[at] / weights[at], -1f, 1f) : 0f;
                if (share < 1f)
                {
                    var block = ((x >> 1) * grid.Y + (y >> 1)) * grid.Z + (z >> 1);
                    if (!votes.TryGetValue(block, out var vote))
                    {
                        var from = grid.MiddleOf(x, y, z);
                        foreach (var way in ways)
                            vote += grid.Look(from, way, inside, -0.4f);
                        votes[block] = vote /= ways.Length;
                    }
                    value = share * value + (1f - share) * Mathf.Clamp(3f * (vote + 0.05f), -1f, 1f);
                }
                field[at] = value;
            }
            Smoothed(field, judged, stepX, stepY);
            return field;
        }

        // The cubes within so many of things, in the room.
        static List<int> Around(List<Sample> things, Grid grid, bool[] inside)
        {
            var far = new Dictionary<int, int>();
            var line = new List<int>();
            foreach (var sample in things)
                if (far.TryAdd(grid.IndexOf(sample.At), 0))
                    line.Add(grid.IndexOf(sample.At));
            var steps = new[] { grid.Y * grid.Z, -grid.Y * grid.Z, grid.Z, -grid.Z, 1, -1 };
            for (var i = 0; i < line.Count; i++)
            {
                var away = far[line[i]];
                if (away >= k_Near)
                    continue;
                foreach (var step in steps)
                {
                    var next = line[i] + step;
                    if (next >= 0 && next < inside.Length && inside[next] && far.TryAdd(next, away + 1))
                        line.Add(next);
                }
            }
            return line;
        }

        static void Smoothed(float[] field, List<int> where, int stepX, int stepY)
        {
            var next = new float[where.Count];
            for (var i = 0; i < next.Length; i++)
            {
                var at = where[i];
                next[i] = 0.4f * field[at] + 0.1f * (Of(at + stepX) + Of(at - stepX) + Of(at + stepY) + Of(at - stepY) + Of(at + 1) + Of(at - 1));
            }
            for (var i = 0; i < next.Length; i++)
                field[where[i]] = next[i];

            float Of(int at) => at >= 0 && at < field.Length ? field[at] : 1f;
        }

        // Without the scan's bumps, and no thinner for it: every other step is back out. What's on the shell stays there.
        static Vector3[] Rounded(List<Vector3> from, List<int> triangles, List<bool> stays)
        {
            var points = from.ToArray();
            var sums = new Vector3[points.Length];
            var counts = new int[points.Length];
            for (var step = 0; step < 2 * k_Roundings; step++)
            {
                Array.Clear(sums, 0, sums.Length);
                Array.Clear(counts, 0, counts.Length);
                for (var i = 0; i < triangles.Count; i++)
                {
                    int a = triangles[i], b = triangles[i % 3 == 2 ? i - 2 : i + 1];
                    sums[a] += points[b];
                    sums[b] += points[a];
                    counts[a]++;
                    counts[b]++;
                }
                var share = step % 2 == 0 ? 0.5f : -0.53f;
                for (var i = 0; i < points.Length; i++)
                    if (!stays[i] && counts[i] > 0)
                        points[i] += share * (sums[i] / counts[i] - points[i]);
            }
            return points;
        }

        // Fills what's hollow, and has what touches the shell go into it, so nothing's left between them.
        static void Closed(float[] field, Grid grid, bool[] inside)
        {
            var steps = new[] { grid.Y * grid.Z, -grid.Y * grid.Z, grid.Z, -grid.Z, 1, -1 };
            var name = new int[field.Length];
            var line = new List<int>();
            int names = 0, largest = 0, largestSize = 0;
            for (var start = 0; start < field.Length; start++)
            {
                if (name[start] != 0 || !inside[start] || field[start] < 0f)
                    continue;
                names++;
                line.Clear();
                line.Add(start);
                name[start] = names;
                for (var i = 0; i < line.Count; i++)
                    foreach (var step in steps)
                    {
                        var next = line[i] + step;
                        if (next < 0 || next >= field.Length || name[next] != 0 || !inside[next] || field[next] < 0f)
                            continue;
                        name[next] = names;
                        line.Add(next);
                    }
                if (line.Count > largestSize)
                    (largest, largestSize) = (names, line.Count);
            }
            for (var i = 0; i < field.Length; i++)
            {
                if (inside[i])
                {
                    if (name[i] != largest && field[i] >= 0f)
                        field[i] = -0.5f;
                    continue;
                }
                foreach (var step in steps)
                {
                    var next = i + step;
                    if (next >= 0 && next < field.Length && inside[next] && field[next] < 0f)
                        field[i] = -0.5f;
                }
            }
        }

        // A surface between the cubes that are in things and those that aren't: one point in the middle of every eight that differ ("surface nets"), and a square across every two.
        static RoomMesh Surrounded(float[] field, Grid grid, bool[] inside, List<Surface> surfaces, List<Border> shell)
        {
            int stepX = grid.Y * grid.Z, stepY = grid.Z;
            var corner = new int[8];
            for (var i = 0; i < 8; i++)
                corner[i] = (i & 1) * stepX + (i >> 1 & 1) * stepY + (i >> 2 & 1);
            var names = new Dictionary<int, int>();
            var points = new List<Vector3>();
            var triangles = new List<int>();
            var onShell = new List<bool>();
            for (var x = 1; x + 1 < grid.X; x++)
                for (var y = 1; y + 1 < grid.Y; y++)
                    for (var z = 1; z + 1 < grid.Z; z++)
                    {
                        var at = x * stepX + y * stepY + z;
                        var isIn = field[at] < 0f;
                        if (!inside[at])
                            continue;
                        Across(at, stepX, stepY, 1, isIn);
                        Across(at, stepY, 1, stepX, isIn);
                        Across(at, 1, stepX, stepY, isIn);
                    }
            return new RoomMesh(Rounded(points, triangles, onShell), triangles.ToArray());

            void Across(int at, int way, int u, int v, bool isIn)
            {
                var next = at + way;
                if (!inside[next] || field[next] < 0f == isIn)
                    return;
                int a = Point(at), b = Point(at - u), c = Point(at - u - v), d = Point(at - v);
                if (isIn)
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                else
                    triangles.AddRange(new[] { a, c, b, a, d, c });
            }

            int Point(int at)
            {
                if (names.TryGetValue(at, out var name))
                    return name;
                var sum = Vector3.zero;
                var count = 0;
                var touches = false;
                for (var i = 0; i < 8; i++)
                {
                    touches |= !inside[at + corner[i]];
                    for (var axis = 1; axis < 8; axis <<= 1)
                    {
                        if ((i & axis) != 0)
                            continue;
                        float from = field[at + corner[i]], to = field[at + corner[i | axis]];
                        if (from < 0f == to < 0f)
                            continue;
                        var share = from / (from - to);
                        sum += new Vector3((i & 1) + (axis == 1 ? share : 0f), (i >> 1 & 1) + (axis == 2 ? share : 0f), (i >> 2 & 1) + (axis == 4 ? share : 0f));
                        count++;
                    }
                }
                var place = grid.MiddleOf(at / stepX, at % stepX / stepY, at % stepY) + grid.Cube * sum / Mathf.Max(1, count);
                names[at] = points.Count;
                points.Add(touches ? OnShell(place) : place);
                onShell.Add(touches);
                return points.Count - 1;
            }

            // On the nearest part of the shell, if it's about there.
            Vector3 OnShell(Vector3 p)
            {
                var (best, bestOff) = (Vector3.zero, 1.5f * grid.Cube);
                foreach (var border in shell)
                {
                    var surface = surfaces[border.Surface];
                    var off = Vector3.Dot(p, surface.Way) - surface.At;
                    if (Mathf.Abs(off) >= Mathf.Abs(bestOff) || !IsOver(p, border, surface.Way, grid.Cube))
                        continue;
                    (best, bestOff) = (off * surface.Way, off);
                }
                return p - best;
            }
        }
    }
}
