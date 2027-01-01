using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // A scanned room as someone would have drawn it: what's nearly flat, as floors, walls and table tops, is made truly flat, two of those meet in a straight
    // edge, crumbs in the air are left out, and flat places need far fewer triangles. What has a shape of its own, as a cushion, keeps it. Things then rest, slide and walk on a table
    // rather than on the sensor's bumps, and My Room has straight walls. Nothing moves by more than the sensor is off by. It's only for that (RoomMeshView): where
    // the room is gets found by the scan as it was measured (RoomFinder), whose clutter and bumps are what's recognized. Plain arithmetic, for a background thread.
    public static class RoomTidy
    {
        // How far from flat a surface's points may be, in meters, and on average.
        const float k_Off = 0.022f;
        const float k_UsuallyOff = 0.011f;
        // How far around from the way it faces its bumps may face.
        static readonly float k_Facing = Mathf.Cos(28f * Mathf.Deg2Rad);
        static readonly float k_SeedFacing = Mathf.Cos(14f * Mathf.Deg2Rad);
        // Smaller than this, in square meters, a flat place is left as it is, and a loose piece is a crumb.
        const float k_LeastFlat = 0.1f;
        const float k_Crumb = 0.03f;
        // This near level or upright it's meant to be, unless that would take its points this much farther off.
        static readonly float k_Straight = Mathf.Cos(5f * Mathf.Deg2Rad);
        const float k_Straightened = 0.003f;
        // Two pieces of one plane, as the floor on both sides of a bed.
        static readonly float k_Same = Mathf.Cos(2f * Mathf.Deg2Rad);
        const float k_SameOff = 0.012f;
        // Two flat places that meet at more than this have an edge, and points this near it go on it, in meters.
        static readonly float k_EdgeFacing = Mathf.Cos(20f * Mathf.Deg2Rad);
        const float k_ToEdge = 0.045f;
        // How far what isn't flat is smoothed at most.
        const float k_Smoothed = 0.006f;
        // The longest side of a triangle on a flat place, and the thinnest it may be.
        const float k_Longest = 0.8f;
        const float k_Thinnest = 0.12f;
        const int k_MostAround = 14;
        const int k_Passes = 6;
        const float k_On = 0.0005f;

        struct Flat
        {
            public Vector3 Middle;
            public Vector3 Way;
            public float Area;
            // How its points are spread: the averages of their products, around the middle.
            public float XX, YY, ZZ, XY, XZ, YZ;

            public float Off(Vector3 p) => Vector3.Dot(p - Middle, Way);

            // How far its points are from a plane, usually.
            public float UsuallyOff(Vector3 way, Vector3 on)
            {
                var spread = way.x * way.x * XX + way.y * way.y * YY + way.z * way.z * ZZ + 2f * (way.x * way.y * XY + way.x * way.z * XZ + way.y * way.z * YZ);
                var off = Vector3.Dot(Middle - on, way);
                return Mathf.Sqrt(Mathf.Max(0f, spread) + off * off);
            }
        }

        public static RoomMesh Tidied(RoomMesh scan)
        {
            if (scan == null || scan.IsEmpty)
                return scan;
            var points = (Vector3[])scan.Points.Clone();
            var triangles = WithoutCrumbs(points, scan.Triangles);
            var around = new Around(points.Length, triangles);
            var (ways, areas) = Ways(points, triangles, around);
            var on = new int[points.Length];
            var flats = FindFlats(points, ways, areas, around, on);
            Flatten(points, on, flats, around);
            Smooth(points, on, around);
            return Fewer(points, triangles, on, flats);
        }

        // A flat place in the scan, for RoomModel: its middle, which way it faces, how large it is, and its points.
        public struct FlatPlace
        {
            public Vector3 Middle;
            public Vector3 Way;
            public float Area;
            public float Top;
            public List<Vector3> Points;
        }

        public static List<FlatPlace> Flats(RoomMesh scan)
        {
            var triangles = WithoutCrumbs(scan.Points, scan.Triangles);
            var around = new Around(scan.Points.Length, triangles);
            var (ways, areas) = Ways(scan.Points, triangles, around);
            var on = new int[scan.Points.Length];
            var flats = FindFlats(scan.Points, ways, areas, around, on, false);
            var places = new List<FlatPlace>();
            foreach (var flat in flats)
                places.Add(new FlatPlace { Middle = flat.Middle, Way = flat.Way, Area = flat.Area, Top = float.MinValue, Points = new List<Vector3>() });
            for (var i = 0; i < on.Length; i++)
            {
                if (on[i] < 0)
                    continue;
                var place = places[on[i]];
                place.Top = Mathf.Max(place.Top, scan.Points[i].y);
                place.Points.Add(scan.Points[i]);
                places[on[i]] = place;
            }
            return places;
        }

        // The triangles at each point.
        sealed class Around
        {
            readonly int[] m_From;
            readonly int[] m_At;
            readonly int[] m_Triangles;

            public Around(int points, int[] triangles)
            {
                m_Triangles = triangles;
                m_From = new int[points + 1];
                foreach (var p in triangles)
                    m_From[p + 1]++;
                for (var i = 0; i < points; i++)
                    m_From[i + 1] += m_From[i];
                var next = new int[points];
                Array.Copy(m_From, next, points);
                m_At = new int[triangles.Length];
                for (var i = 0; i < triangles.Length; i++)
                    m_At[next[triangles[i]]++] = i / 3 * 3;
            }

            // The points beside one, each as often as it shares a triangle with it.
            public void Beside(int point, List<int> into)
            {
                into.Clear();
                for (var i = m_From[point]; i < m_From[point + 1]; i++)
                    for (var corner = 0; corner < 3; corner++)
                        if (m_Triangles[m_At[i] + corner] != point)
                            into.Add(m_Triangles[m_At[i] + corner]);
            }
        }

        static int[] WithoutCrumbs(Vector3[] points, int[] triangles)
        {
            var piece = new int[points.Length];
            for (var i = 0; i < piece.Length; i++)
                piece[i] = i;
            for (var i = 0; i < triangles.Length; i += 3)
            {
                piece[Root(triangles[i])] = Root(triangles[i + 1]);
                piece[Root(triangles[i + 1])] = Root(triangles[i + 2]);
            }
            var areas = new float[points.Length];
            for (var i = 0; i < triangles.Length; i += 3)
                areas[Root(triangles[i])] += Face(points, triangles, i).magnitude / 2f;
            var kept = new List<int>(triangles.Length);
            for (var i = 0; i < triangles.Length; i += 3)
            {
                if (areas[Root(triangles[i])] < k_Crumb)
                    continue;
                kept.Add(triangles[i]);
                kept.Add(triangles[i + 1]);
                kept.Add(triangles[i + 2]);
            }
            return kept.ToArray();

            int Root(int i)
            {
                while (piece[i] != i)
                    i = piece[i] = piece[piece[i]];
                return i;
            }
        }

        static Vector3 Face(Vector3[] points, int[] triangles, int i) =>
            Vector3.Cross(points[triangles[i + 1]] - points[triangles[i]], points[triangles[i + 2]] - points[triangles[i]]);

        // Vector3.normalized takes small ones for nothing.
        static Vector3 Unit(Vector3 way)
        {
            var length = way.magnitude;
            return length > 1e-12f ? way / length : Vector3.zero;
        }

        // Which way the surface faces at each point, over the bumps, and how much of it is that point's.
        static (Vector3[] ways, float[] areas) Ways(Vector3[] points, int[] triangles, Around around)
        {
            var sums = new Vector3[points.Length];
            var areas = new float[points.Length];
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var face = Face(points, triangles, i);
                var area = face.magnitude / 6f;
                for (var corner = 0; corner < 3; corner++)
                {
                    sums[triangles[i + corner]] += face;
                    areas[triangles[i + corner]] += area;
                }
            }
            var beside = new List<int>();
            for (var pass = 0; pass < 2; pass++)
            {
                var next = new Vector3[points.Length];
                for (var i = 0; i < points.Length; i++)
                {
                    var sum = 2f * sums[i];
                    around.Beside(i, beside);
                    foreach (var other in beside)
                        sum += sums[other];
                    next[i] = sum;
                }
                sums = next;
            }
            for (var i = 0; i < sums.Length; i++)
                sums[i] = Unit(sums[i]);
            return (sums, areas);
        }

        // Grows flat places from the flattest points on. on: which of them each point is on, or -1.
        static List<Flat> FindFlats(Vector3[] points, Vector3[] ways, float[] areas, Around around, int[] on, bool join = true)
        {
            Array.Fill(on, -1);
            var beside = new List<int>();
            var seeds = new List<(float bumpy, int point)>();
            for (var i = 0; i < points.Length; i++)
            {
                around.Beside(i, beside);
                var least = 1f;
                foreach (var other in beside)
                    least = Mathf.Min(least, Vector3.Dot(ways[i], ways[other]));
                if (beside.Count > 0 && least > k_SeedFacing)
                    seeds.Add((1f - least, i));
            }
            seeds.Sort();
            var flats = new List<Flat>();
            var tried = new bool[points.Length];
            var members = new List<int>();
            foreach (var (_, seed) in seeds)
            {
                if (on[seed] >= 0 || tried[seed])
                    continue;
                var flat = Grow(points, ways, areas, around, on, flats.Count, seed, members, beside);
                if (flat.Area >= k_LeastFlat && flat.UsuallyOff(flat.Way, flat.Middle) <= k_UsuallyOff)
                {
                    flats.Add(Straight(flat));
                    continue;
                }
                foreach (var member in members)
                {
                    on[member] = -1;
                    tried[member] = true;
                }
            }
            if (join)
                Join(flats, on);
            return flats;
        }

        static Flat Grow(Vector3[] points, Vector3[] ways, float[] areas, Around around, int[] on, int name, int seed, List<int> members, List<int> beside)
        {
            members.Clear();
            members.Add(seed);
            on[seed] = name;
            var flat = new Flat { Middle = points[seed], Way = ways[seed] };
            var fitAt = 24;
            for (var next = 0; next < members.Count; next++)
            {
                around.Beside(members[next], beside);
                foreach (var other in beside)
                {
                    if (on[other] >= 0 || Vector3.Dot(ways[other], flat.Way) < k_Facing || Mathf.Abs(flat.Off(points[other])) > k_Off)
                        continue;
                    on[other] = name;
                    members.Add(other);
                }
                if (members.Count < fitAt)
                    continue;
                flat = Fit(points, areas, members, flat.Way);
                fitAt = members.Count * 3 / 2;
            }
            flat = Fit(points, areas, members, flat.Way);
            // Those it took in before it knew better.
            for (var i = members.Count - 1; i >= 0; i--)
            {
                if (Mathf.Abs(flat.Off(points[members[i]])) <= k_Off)
                    continue;
                on[members[i]] = -1;
                members[i] = members[^1];
                members.RemoveAt(members.Count - 1);
            }
            return members.Count > 0 ? Fit(points, areas, members, flat.Way) : default;
        }

        // The plane nearest to all of them, that faces about this way.
        static Flat Fit(Vector3[] points, float[] areas, List<int> members, Vector3 way)
        {
            var from = points[members[0]];
            double all = 0, x = 0, y = 0, z = 0, xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0;
            foreach (var member in members)
            {
                var p = points[member] - from;
                double w = areas[member] + 1e-9f;
                all += w;
                x += w * p.x; y += w * p.y; z += w * p.z;
                xx += w * p.x * p.x; yy += w * p.y * p.y; zz += w * p.z * p.z;
                xy += w * p.x * p.y; xz += w * p.x * p.z; yz += w * p.y * p.z;
            }
            x /= all; y /= all; z /= all;
            var flat = new Flat
            {
                Middle = from + new Vector3((float)x, (float)y, (float)z),
                Way = way,
                Area = (float)all,
                XX = (float)(xx / all - x * x), YY = (float)(yy / all - y * y), ZZ = (float)(zz / all - z * z),
                XY = (float)(xy / all - x * y), XZ = (float)(xz / all - x * z), YZ = (float)(yz / all - y * z),
            };
            // How it tips along each of two ways across it, twice, as the first is from where it was thought to face.
            for (var turn = 0; turn < 2; turn++)
            {
                var a = Unit(Vector3.Cross(flat.Way, Mathf.Abs(flat.Way.y) < 0.8f ? Vector3.up : Vector3.right));
                var b = Vector3.Cross(flat.Way, a);
                float aa = Spread(flat, a, a), bb = Spread(flat, b, b), ab = Spread(flat, a, b), aw = Spread(flat, a, flat.Way), bw = Spread(flat, b, flat.Way);
                var size = aa * bb - ab * ab;
                if (size < 1e-10f)
                    break;
                flat.Way = Unit(flat.Way - a * ((aw * bb - bw * ab) / size) - b * ((bw * aa - aw * ab) / size));
            }
            return flat;
        }

        static float Spread(in Flat flat, Vector3 a, Vector3 b) => a.x * (flat.XX * b.x + flat.XY * b.y + flat.XZ * b.z) + a.y * (flat.XY * b.x + flat.YY * b.y + flat.YZ * b.z) +
                                                                   a.z * (flat.XZ * b.x + flat.YZ * b.y + flat.ZZ * b.z);

        // Level or upright, if it nearly is.
        static Flat Straight(Flat flat)
        {
            var way = Mathf.Abs(flat.Way.y) > k_Straight ? new Vector3(0f, Mathf.Sign(flat.Way.y), 0f) : Unit(new Vector3(flat.Way.x, 0f, flat.Way.z));
            if (Vector3.Dot(way, flat.Way) > k_Straight && flat.UsuallyOff(way, flat.Middle) < flat.UsuallyOff(flat.Way, flat.Middle) + k_Straightened)
                flat.Way = way;
            return flat;
        }

        // Gives pieces of one plane the largest one's.
        static void Join(List<Flat> flats, int[] on)
        {
            var order = new int[flats.Count];
            var to = new int[flats.Count];
            for (var i = 0; i < order.Length; i++)
                order[i] = to[i] = i;
            Array.Sort(order, (a, b) => flats[b].Area.CompareTo(flats[a].Area));
            for (var i = 1; i < order.Length; i++)
            {
                var small = flats[order[i]];
                for (var j = 0; j < i; j++)
                {
                    var large = flats[order[j]];
                    if (to[order[j]] != order[j] || Vector3.Dot(small.Way, large.Way) < k_Same || small.UsuallyOff(large.Way, large.Middle) > k_SameOff)
                        continue;
                    to[order[i]] = order[j];
                    break;
                }
            }
            for (var i = 0; i < on.Length; i++)
                if (on[i] >= 0)
                    on[i] = to[on[i]];
        }

        // Puts points on their planes, and those where two or three meet on the edge or the corner.
        static void Flatten(Vector3[] points, int[] on, List<Flat> flats, Around around)
        {
            var beside = new List<int>();
            var near = new List<int>();
            // Twice: the round of a worn edge is a few points wide.
            for (var pass = 0; pass < 2; pass++)
            {
                var from = (Vector3[])points.Clone();
                var was = (int[])on.Clone();
                for (var i = 0; i < points.Length; i++)
                {
                    around.Beside(i, beside);
                    if (beside.Count == 0)
                        continue;
                    near.Clear();
                    if (was[i] >= 0)
                        near.Add(was[i]);
                    foreach (var other in beside)
                    {
                        var flat = was[other];
                        if (flat >= 0 && !near.Contains(flat) && Mathf.Abs(flats[flat].Off(from[i])) < k_ToEdge && FacesAnotherWay(flats, near, flats[flat].Way))
                            near.Add(flat);
                    }
                    if (near.Count == 0)
                        continue;
                    var p = from[i];
                    var place = p;
                    var meets = near.Count >= 3 && TryCorner(flats[near[0]], flats[near[1]], flats[near[2]], out place) && (place - p).magnitude < k_ToEdge;
                    if (!meets && near.Count >= 2)
                    {
                        place = OnEdge(flats[near[0]], flats[near[1]], p);
                        meets = (place - p).magnitude < k_ToEdge;
                    }
                    if (meets)
                    {
                        points[i] = place;
                        on[i] = near[0];
                        continue;
                    }
                    var off = flats[near[0]].Off(p);
                    if (was[i] < 0 && Mathf.Abs(off) > k_Off)
                        continue;
                    points[i] = p - off * flats[near[0]].Way;
                    on[i] = near[0];
                }
            }
        }

        // Written out, as what's left of a lambda for each point is garbage by the megabyte, and clearing that up stops the main thread too.
        static bool FacesAnotherWay(List<Flat> flats, List<int> than, Vector3 way)
        {
            foreach (var one in than)
                if (Mathf.Abs(Vector3.Dot(flats[one].Way, way)) >= k_EdgeFacing)
                    return false;
            return true;
        }

        static Vector3 OnEdge(in Flat a, in Flat b, Vector3 p)
        {
            var c = Vector3.Dot(a.Way, b.Way);
            float x = a.Off(p), y = b.Off(p), size = 1f - c * c;
            return p - a.Way * ((x - c * y) / size) - b.Way * ((y - c * x) / size);
        }

        static bool TryCorner(in Flat a, in Flat b, in Flat c, out Vector3 place)
        {
            var bc = Vector3.Cross(b.Way, c.Way);
            var size = Vector3.Dot(a.Way, bc);
            place = default;
            if (Mathf.Abs(size) < 0.2f)
                return false;
            place = (Vector3.Dot(a.Middle, a.Way) * bc + Vector3.Dot(b.Middle, b.Way) * Vector3.Cross(c.Way, a.Way) + Vector3.Dot(c.Middle, c.Way) * Vector3.Cross(a.Way, b.Way)) / size;
            return true;
        }

        // What isn't flat, a little: in and out again, which keeps its size.
        static void Smooth(Vector3[] points, int[] on, Around around)
        {
            var start = (Vector3[])points.Clone();
            var beside = new List<int>();
            foreach (var share in new[] { 0.5f, -0.53f })
            {
                var from = (Vector3[])points.Clone();
                for (var i = 0; i < points.Length; i++)
                {
                    if (on[i] >= 0)
                        continue;
                    around.Beside(i, beside);
                    if (beside.Count < 6)
                        continue;
                    var sum = Vector3.zero;
                    foreach (var other in beside)
                        sum += from[other];
                    points[i] = start[i] + Vector3.ClampMagnitude(from[i] + share * (sum / beside.Count - from[i]) - start[i], k_Smoothed);
                }
            }
        }

        // Takes points out of the middle of flat places, which changes no shape, by drawing each onto one beside it, as long as every triangle there still faces the same way.
        static RoomMesh Fewer(Vector3[] points, int[] triangles, int[] on, List<Flat> flats)
        {
            triangles = (int[])triangles.Clone();
            var gone = new bool[triangles.Length / 3];
            var at = new List<int>[points.Length];
            for (var i = 0; i < triangles.Length; i++)
                (at[triangles[i]] ??= new List<int>(6)).Add(i / 3);
            // Two that were drawn onto one edge have nothing between them any more.
            for (var i = 0; i < gone.Length; i++)
                if (Face(points, triangles, 3 * i).magnitude < 1e-7f)
                    Drop(i);
            var ring = new List<(int point, int times)>();
            for (var pass = 0; pass < k_Passes; pass++)
            {
                var taken = 0;
                for (var i = 0; i < points.Length; i++)
                {
                    if (on[i] < 0 || at[i] == null || at[i].Count < 3 || !IsInside(i, flats[on[i]]))
                        continue;
                    var (best, bestThin) = (-1, k_Thinnest);
                    foreach (var (to, _) in ring)
                    {
                        var thin = Thinnest(i, to, flats[on[i]].Way);
                        if (thin > bestThin)
                            (best, bestThin) = (to, thin);
                    }
                    if (best < 0)
                        continue;
                    MoveOnto(i, best);
                    taken++;
                }
                if (taken * 50 < points.Length)
                    break;
            }
            return Packed(points, triangles, gone);

            void Drop(int triangle)
            {
                gone[triangle] = true;
                for (var corner = 0; corner < 3; corner++)
                    at[triangles[3 * triangle + corner]].Remove(triangle);
            }

            // Whether all around it is on its plane, without a border. Fills ring.
            bool IsInside(int point, in Flat flat)
            {
                ring.Clear();
                foreach (var triangle in at[point])
                {
                    for (var corner = 0; corner < 3; corner++)
                    {
                        var other = triangles[3 * triangle + corner];
                        if (other == point)
                            continue;
                        var known = ring.Count - 1;
                        while (known >= 0 && ring[known].point != other)
                            known--;
                        if (known >= 0)
                            ring[known] = (other, ring[known].times + 1);
                        else if (Mathf.Abs(flat.Off(points[other])) > k_On)
                            return false;
                        else
                            ring.Add((other, 1));
                    }
                }
                foreach (var (_, times) in ring)
                    if (times != 2)
                        return false;
                return true;
            }

            // How thin the thinnest triangle is if a point is drawn onto another, or 0 if that can't be.
            float Thinnest(int point, int to, Vector3 way)
            {
                if (at[to].Count + at[point].Count - 4 > k_MostAround)
                    return 0f;
                // Beside both there may only be the two they share, or the surface would fold together.
                var shared = 0;
                foreach (var (other, _) in ring)
                {
                    if (other == to)
                        continue;
                    foreach (var triangle in at[other])
                    {
                        if (triangles[3 * triangle] != to && triangles[3 * triangle + 1] != to && triangles[3 * triangle + 2] != to)
                            continue;
                        shared++;
                        break;
                    }
                }
                if (shared != 2)
                    return 0f;
                var thinnest = 1f;
                foreach (var triangle in at[point])
                {
                    int a = triangles[3 * triangle], b = triangles[3 * triangle + 1], c = triangles[3 * triangle + 2];
                    if (a == to || b == to || c == to)
                        continue;
                    Vector3 pa = points[a == point ? to : a], pb = points[b == point ? to : b], pc = points[c == point ? to : c];
                    var longest = Mathf.Max((pb - pa).sqrMagnitude, Mathf.Max((pc - pb).sqrMagnitude, (pa - pc).sqrMagnitude));
                    if (longest > k_Longest * k_Longest)
                        return 0f;
                    thinnest = Mathf.Min(thinnest, Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), way) / longest);
                }
                return thinnest;
            }

            void MoveOnto(int point, int to)
            {
                // From the end, as Drop takes them out.
                for (var i = at[point].Count - 1; i >= 0; i--)
                {
                    var triangle = at[point][i];
                    if (triangles[3 * triangle] == to || triangles[3 * triangle + 1] == to || triangles[3 * triangle + 2] == to)
                    {
                        Drop(triangle);
                        continue;
                    }
                    for (var corner = 0; corner < 3; corner++)
                        if (triangles[3 * triangle + corner] == point)
                            triangles[3 * triangle + corner] = to;
                    at[to].Add(triangle);
                }
                at[point] = null;
            }
        }

        static RoomMesh Packed(Vector3[] points, int[] triangles, bool[] gone)
        {
            var name = new int[points.Length];
            Array.Fill(name, -1);
            var keptPoints = new List<Vector3>();
            var kept = new List<int>();
            for (var i = 0; i < triangles.Length; i++)
            {
                if (gone[i / 3])
                    continue;
                var point = triangles[i];
                if (name[point] < 0)
                {
                    name[point] = keptPoints.Count;
                    keptPoints.Add(points[point]);
                }
                kept.Add(name[point]);
            }
            return new RoomMesh(keptPoints.ToArray(), kept.ToArray());
        }
    }
}
