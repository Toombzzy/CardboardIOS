using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // Where a scanned room is, from points the depth sensor measured in it. Both AR and the scan know which way is down, so
    // what's sought is a turn around the vertical and a way. Poses are the room's own axes in AR's session space. Plain
    // arithmetic, for a background thread.
    public static class RoomMatch
    {
        public struct Result
        {
            public string Id;
            public Pose Room;
            // The share of the points that lie on the room's surfaces, from 0 to 1.
            public float Share;
        }

        // On a surface: this near to it, in meters.
        const float k_On = 0.05f;
        // Points further than this from what's nearest aren't from the scan: people, moved things, the user's own arms.
        const float k_Farthest = 0.3f;
        const float k_FirstReach = 0.25f;
        const float k_LastReach = 0.08f;
        const int k_Steps = 14;
        // How strongly it stays where it was in directions the points say nothing of, as along a bare wall: this
        // share of what a surface facing that way with every point on it would pull.
        const float k_Stay = 0.005f;
        // What a turn moves at this distance, in meters, weighs as much as a move.
        const float k_Lever = 1.5f;

        // The search: turns in degrees, and places in meters.
        const int k_TurnStep = 5;
        const float k_PlaceStep = 0.25f;
        // The lowest thing seen may be a table, not the floor.
        static readonly float[] k_Lifts = { 0f, 0.25f, 0.5f, 0.75f };
        const int k_SearchPoints = 110;
        const int k_Candidates = 28;
        const int k_RefinePoints = 500;
        // Points this near the floor fit anywhere on it.
        const float k_FloorBand = 0.15f;
        // Enough on it to be the room, and by how much better than any other place or room.
        public const float k_Enough = 0.7f;
        public const float k_Margin = 0.08f;

        // Moves a room that's nearly right onto the points.
        public static Result Refine(RoomShape shape, IReadOnlyList<Vector3> points, Pose guess) => Refine(shape, ToArray(points), guess);

        static Result Refine(RoomShape shape, Vector3[] points, Pose guess)
        {
            var turn = 0f;
            var way = Vector3.zero;
            var center = Vector3.zero;
            foreach (var p in points)
                center += p;
            center /= Mathf.Max(1, points.Length);
            // From the session to the room, and what's been added: a turn about the points' middle, and a way.
            var back = Inverse(guess);
            var middle = back.position + back.rotation * center;
            // The points from their middle, as the room has them: only the turn and the way change from step to step.
            var arms = new Vector3[points.Length];
            for (var i = 0; i < arms.Length; i++)
                arms[i] = back.position + back.rotation * points[i] - middle;
            var a = new double[4, 5];
            for (var step = 0; step < k_Steps; step++)
            {
                var reach = Mathf.Lerp(k_FirstReach, k_LastReach, step / (k_Steps - 4f));
                var used = 0;
                float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                // What's pulled along each axis and by the turn, and to where. It's the same either side of its diagonal.
                double xx = 0, xy = 0, xz = 0, xt = 0, yy = 0, yz = 0, yt = 0, zz = 0, zt = 0, tt = 0, toX = 0, toY = 0, toZ = 0, toT = 0;
                foreach (var p in arms)
                {
                    var arm = new Vector3(cos * p.x + sin * p.z, p.y, cos * p.z - sin * p.x);
                    var at = middle + arm + way;
                    if (!shape.TryNearest(at, out var on, out var normal) || (at - on).sqrMagnitude > k_Farthest * k_Farthest)
                        continue;
                    var off = Vector3.Dot(normal, at - on);
                    if (Mathf.Abs(off) >= reach)
                        continue;
                    used++;
                    var trust = 1f - off * off / (reach * reach);
                    trust *= trust;
                    double x = normal.x, y = normal.y, z = normal.z, t = (normal.x * arm.z - normal.z * arm.x) / k_Lever;
                    double wx = trust * x, wy = trust * y, wz = trust * z, wt = trust * t;
                    xx += wx * x; xy += wx * y; xz += wx * z; xt += wx * t;
                    yy += wy * y; yz += wy * z; yt += wy * t;
                    zz += wz * z; zt += wz * t;
                    tt += wt * t;
                    toX -= wx * off; toY -= wy * off; toZ -= wz * off; toT -= wt * off;
                }
                if (used < 20)
                    break;
                (a[0, 0], a[0, 1], a[0, 2], a[0, 3], a[0, 4]) = (xx, xy, xz, xt, toX);
                (a[1, 0], a[1, 1], a[1, 2], a[1, 3], a[1, 4]) = (xy, yy, yz, yt, toY);
                (a[2, 0], a[2, 1], a[2, 2], a[2, 3], a[2, 4]) = (xz, yz, zz, zt, toZ);
                (a[3, 0], a[3, 1], a[3, 2], a[3, 3], a[3, 4]) = (xt, yt, zt, tt, toT);
                var stay = k_Stay * used;
                for (var i = 0; i < 4; i++)
                {
                    a[i, i] += stay;
                    a[i, 4] -= stay * (i < 3 ? way[i] : turn * k_Lever);
                }
                if (!Solve(a, out var move))
                    break;
                way += new Vector3(move.x, move.y, move.z);
                turn += move.w / k_Lever;
            }
            var rotation = Quaternion.Euler(0f, turn * Mathf.Rad2Deg, 0f);
            var toRoom = new Pose(middle + way + rotation * (back.position - middle), rotation * back.rotation);
            return new Result { Id = shape.Id, Room = Inverse(toRoom), Share = ShareOn(shape, points, toRoom) };
        }

        static Vector3[] ToArray(IReadOnlyList<Vector3> points)
        {
            if (points is List<Vector3> list)
                return list.ToArray();
            var all = new Vector3[points.Count];
            for (var i = 0; i < all.Length; i++)
                all[i] = points[i];
            return all;
        }

        // The best places for a room anywhere around the points, best first, no two of them nearly the same.
        public static List<Result> Search(RoomShape shape, IReadOnlyList<Vector3> points)
        {
            var results = new List<Result>();
            if (points.Count < 50)
                return results;
            var lowest = Lowest(points);
            var tall = new List<Vector3>();
            foreach (var p in points)
            {
                if (p.y > lowest + k_FloorBand)
                    tall.Add(p);
            }
            if (tall.Count < 50)
                return results;
            var tallest = tall.ToArray();
            var few = Thin(tall, k_SearchPoints);
            var center = Vector3.zero;
            foreach (var p in few)
                center += p;
            center /= few.Count;

            var candidates = new List<(float score, float turn, Vector3 at)>();
            var turned = new Vector3[few.Count];
            for (var turn = 0; turn < 360; turn += k_TurnStep)
            {
                var spin = Quaternion.Euler(0f, turn, 0f);
                for (var i = 0; i < turned.Length; i++)
                    turned[i] = shape.ToCells(spin * (few[i] - center));
                foreach (var lift in k_Lifts)
                {
                    var y = shape.Floor + lift + center.y - lowest;
                    for (var x = shape.Min.x; x <= shape.Max.x; x += k_PlaceStep)
                    {
                        for (var z = shape.Min.z; z <= shape.Max.z; z += k_PlaceStep)
                        {
                            var at = new Vector3(x, y, z);
                            var score = shape.Score(turned, at, candidates.Count < k_Candidates ? 0f : candidates[^1].score);
                            if (score > 0f)
                                Keep(candidates, (score, turn, at));
                        }
                    }
                }
            }

            var some = Thin(points, k_RefinePoints).ToArray();
            foreach (var (_, turn, at) in candidates)
            {
                var spin = Quaternion.Euler(0f, turn, 0f);
                var rough = Refine(shape, some, Inverse(new Pose(at - spin * center, spin)));
                rough.Share = ShareOn(shape, tallest, Inverse(rough.Room));
                var same = results.FindIndex(r => IsSame(r.Room, rough.Room, center));
                if (same < 0)
                    results.Add(rough);
                else if (results[same].Share < rough.Share)
                    results[same] = rough;
            }
            results.Sort((p, q) => q.Share.CompareTo(p.Share));
            return results;
        }

        // Which room it is and where, if one place in one of them is clearly the best.
        public static bool TryChoose(IReadOnlyList<Result> results, out Result best, out string why)
        {
            best = default;
            var next = 0f;
            foreach (var result in results)
            {
                if (result.Share > best.Share)
                {
                    next = best.Share;
                    best = result;
                }
                else
                {
                    next = Mathf.Max(next, result.Share);
                }
            }
            why = $"best {best.Share:P0}, next {next:P0}";
            return best.Share >= k_Enough && best.Share - next >= k_Margin;
        }

        static float ShareOn(RoomShape shape, Vector3[] points, Pose toRoom)
        {
            var on = 0;
            foreach (var p in points)
            {
                var at = toRoom.position + toRoom.rotation * p;
                if (shape.TryNearest(at, out var point, out var normal) && (at - point).sqrMagnitude < k_Farthest * k_Farthest &&
                    Mathf.Abs(Vector3.Dot(normal, at - point)) < k_On)
                    on++;
            }
            return points.Length == 0 ? 0f : on / (float)points.Length;
        }

        public static Pose Inverse(Pose pose)
        {
            var back = Quaternion.Inverse(pose.rotation);
            return new Pose(back * -pose.position, back);
        }

        // The turn around the vertical, in degrees.
        public static float Heading(Quaternion q) => Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.y, q.w) * Mathf.Rad2Deg);

        // Whether two places for the room put what's at a spot in the session in about the same place in it.
        static bool IsSame(Pose a, Pose b, Vector3 spot)
        {
            Pose toA = Inverse(a), toB = Inverse(b);
            return Vector3.Distance(toA.position + toA.rotation * spot, toB.position + toB.rotation * spot) < 0.35f &&
                   Quaternion.Angle(toA.rotation, toB.rotation) < 10f;
        }

        // The best few, each better than any beside it.
        static void Keep(List<(float score, float turn, Vector3 at)> kept, (float score, float turn, Vector3 at) one)
        {
            for (var i = kept.Count - 1; i >= 0; i--)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(kept[i].turn, one.turn)) > 10f || (kept[i].at - one.at).sqrMagnitude > 0.45f * 0.45f)
                    continue;
                if (kept[i].score >= one.score)
                    return;
                kept.RemoveAt(i);
            }
            var place = kept.FindIndex(k => k.score < one.score);
            kept.Insert(place < 0 ? kept.Count : place, one);
            if (kept.Count > k_Candidates)
                kept.RemoveAt(kept.Count - 1);
        }

        static float Lowest(IReadOnlyList<Vector3> points)
        {
            var heights = new float[points.Count];
            for (var i = 0; i < heights.Length; i++)
                heights[i] = points[i].y;
            Array.Sort(heights);
            return heights[heights.Length / 50];
        }

        static List<Vector3> Thin(IReadOnlyList<Vector3> points, int most)
        {
            var thin = new List<Vector3>(most);
            var step = Math.Max(1.0, points.Count / (double)most);
            for (var i = 0.0; i < points.Count; i += step)
                thin.Add(points[(int)i]);
            return thin;
        }

        // Gauss-Jordan on four rows; what's there is positive definite, so it needs no pivoting.
        static bool Solve(double[,] a, out Vector4 x)
        {
            x = default;
            for (var i = 0; i < 4; i++)
            {
                if (a[i, i] < 1e-9)
                    return false;
                for (var row = 0; row < 4; row++)
                {
                    if (row == i)
                        continue;
                    var share = a[row, i] / a[i, i];
                    for (var col = i; col < 5; col++)
                        a[row, col] -= share * a[i, col];
                }
            }
            for (var i = 0; i < 4; i++)
                x[i] = (float)(a[i, 4] / a[i, i]);
            return true;
        }
    }
}
