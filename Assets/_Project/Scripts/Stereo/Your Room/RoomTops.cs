using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // The level tops in a scanned room: tables, desks, counters, seats of chairs. The scanner sees them from above only, as a sheet with holes where they shine, are dark or have something
    // standing on them, and a sheet with nothing behind it is easily lost. So each is found by its height, its outline is made out from what was seen of it (a rectangle, an
    // oval, or else what was seen without its holes), and RoomModel makes it solid. Plain arithmetic, for a background thread.
    public static class RoomTops
    {
        // Over the floor, in meters.
        const float k_Lowest = 0.25f;
        const float k_Highest = 1.3f;
        const float k_Level = 0.01f;
        // What's this near a top's height is on it, in meters.
        const float k_On = 0.025f;
        // So much of it has to be seen, in square meters, and so much of what was seen there has to be at its height: a cushion isn't.
        const float k_Least = 0.1f;
        const float k_LeastLevel = 0.6f;
        const float k_Around = 0.1f;
        // Of no plain shape it may be a worn cushion all the same: then more of both.
        const float k_LeastOdd = 0.2f;
        const float k_LeastLevelOdd = 0.85f;
        // Pieces with so many empty squares between them are one top, and holes up to twice as wide are closed even at its rim.
        const int k_Apart = 3;
        // The share of an outline that has to be seen or under something, and how much of it may be floor that was seen there.
        const float k_Full = 0.68f;
        const float k_Floor = 0.12f;
        // A sink is this much lower at most; what's lower still is seen under the top.
        const float k_Basin = 0.22f;
        const int k_Most = 24;

        public struct Seen
        {
            public Vector3 At;
            public Vector3 Way;
            public float Area;
        }

        public sealed class Top
        {
            public float Height;
            // For every square: how far outside the outline it is, in meters (less than 0 within), and whether something stands on it.
            public float[] Out;
            public bool[] Holds;
            public float Area;
            // Of that, what was scanned.
            public float SeenArea;
        }

        // samples: the scan's small pieces that are in the room. The squares are in rows of deep along z, from a corner.
        public static List<Top> Find(List<Seen> samples, float floor, Vector2 from, float square, int wide, int deep)
        {
            var tops = new List<Top>();
            var levels = new float[Mathf.CeilToInt((k_Highest - k_Lowest) / k_Level) + 1];
            var columns = new int[samples.Count];
            var used = new bool[samples.Count];
            for (var i = 0; i < samples.Count; i++)
            {
                int x = Mathf.FloorToInt((samples[i].At.x - from.x) / square), z = Mathf.FloorToInt((samples[i].At.z - from.y) / square);
                columns[i] = x >= 0 && z >= 0 && x < wide && z < deep ? x * deep + z : -1;
                used[i] = columns[i] < 0 || !IsUp(samples[i]) || LevelOf(samples[i]) < 0 || LevelOf(samples[i]) >= levels.Length;
                if (!used[i])
                    levels[LevelOf(samples[i])] += samples[i].Area;
            }
            for (var turn = 0; turn < 3 * k_Most && tops.Count < k_Most; turn++)
            {
                // The height most of what's left is at.
                var (best, most) = (-1, 0f);
                for (var i = 0; i < levels.Length; i++)
                {
                    var sum = 0f;
                    for (var j = Mathf.Max(0, i - 2); j <= Mathf.Min(levels.Length - 1, i + 2); j++)
                        sum += levels[j];
                    if (sum > most)
                        (best, most) = (i, sum);
                }
                if (most < k_Least)
                    break;
                var height = floor + k_Lowest + (best + 0.5f) * k_Level;
                var area = new float[wide * deep];
                for (var i = 0; i < samples.Count; i++)
                {
                    if (used[i] || Mathf.Abs(samples[i].At.y - height) > k_On)
                        continue;
                    used[i] = true;
                    levels[LevelOf(samples[i])] -= samples[i].Area;
                    area[columns[i]] += samples[i].Area;
                }
                foreach (var piece in Pieces(area, square, wide, deep))
                    if (TryComplete(piece, samples, columns, height, from, square, wide, deep, out var top))
                        tops.Add(top);
            }
            return tops;

            int LevelOf(in Seen sample) => Mathf.FloorToInt((sample.At.y - floor - k_Lowest) / k_Level);
        }

        static bool IsUp(in Seen sample) => sample.Way.y > 0.8f;

        // Squares where enough was seen, those near each other together.
        static List<List<int>> Pieces(float[] area, float square, int wide, int deep)
        {
            var enough = 0.2f * square * square;
            var pieces = new List<List<int>>();
            var taken = new bool[area.Length];
            for (var start = 0; start < area.Length; start++)
            {
                if (taken[start] || area[start] < enough)
                    continue;
                var piece = new List<int> { start };
                taken[start] = true;
                for (var i = 0; i < piece.Count; i++)
                    foreach (var other in Near(piece[i], k_Apart, wide, deep))
                    {
                        if (taken[other] || area[other] < enough)
                            continue;
                        taken[other] = true;
                        piece.Add(other);
                    }
                if (piece.Count * square * square >= k_Least)
                    pieces.Add(piece);
            }
            return pieces;
        }

        static IEnumerable<int> Near(int at, int far, int wide, int deep)
        {
            int x = at / deep, z = at % deep;
            for (var i = Mathf.Max(0, x - far); i <= Mathf.Min(wide - 1, x + far); i++)
                for (var j = Mathf.Max(0, z - far); j <= Mathf.Min(deep - 1, z + far); j++)
                    if ((i - x) * (i - x) + (j - z) * (j - z) <= far * far)
                        yield return i * deep + j;
        }

        static bool TryComplete(List<int> piece, List<Seen> samples, int[] columns, float height, Vector2 from, float square, int wide, int deep, out Top top)
        {
            top = null;
            var count = wide * deep;
            var isOn = new bool[count];
            foreach (var at in piece)
                isOn[at] = true;
            // Its own height, and what else there is over, on and under it.
            float sum = 0f, weight = 0f, near = 0f;
            for (var i = 0; i < samples.Count; i++)
            {
                if (columns[i] < 0 || !isOn[columns[i]] || !IsUp(samples[i]))
                    continue;
                var off = Mathf.Abs(samples[i].At.y - height);
                near += off < k_Around ? samples[i].Area : 0f;
                if (off > k_On)
                    continue;
                sum += samples[i].Area * samples[i].At.y;
                weight += samples[i].Area;
            }
            if (weight < k_LeastLevel * near || weight <= 0f)
                return false;
            height = sum / weight;
            var holds = new bool[count];
            var isLower = new bool[count];
            var isFloor = new bool[count];
            for (var i = 0; i < samples.Count; i++)
            {
                if (columns[i] < 0)
                    continue;
                var off = samples[i].At.y - height;
                if (off is > 0.035f and < 0.5f)
                    holds[columns[i]] = true;
                else if (off is < -0.045f and > -k_Basin && IsUp(samples[i]))
                    isLower[columns[i]] = true;
                else if (off < -k_Basin && IsUp(samples[i]))
                    isFloor[columns[i]] = true;
            }
            var mask = Whole(isOn, piece, isLower, wide, deep);

            // Turned so that it lies along the axes, as small as it gets.
            var middles = new List<Vector2>(piece.Count);
            foreach (var at in piece)
                middles.Add(MiddleOf(at));
            float turn = 0f, least = float.MaxValue;
            Vector2 low = default, high = default;
            var along = new float[middles.Count];
            var across = new float[middles.Count];
            for (var degrees = 0f; degrees < 90f; degrees += 2f)
            {
                var (u, v) = Axes(degrees);
                for (var i = 0; i < along.Length; i++)
                    (along[i], across[i]) = (Vector2.Dot(middles[i], u), Vector2.Dot(middles[i], v));
                Array.Sort(along);
                Array.Sort(across);
                // But for a few stray ones.
                int first = along.Length / 100, last = along.Length - 1 - first;
                var a = new Vector2(along[first] - square / 2f, across[first] - square / 2f);
                var b = new Vector2(along[last] + square / 2f, across[last] + square / 2f);
                var size = (b.x - a.x) * (b.y - a.y);
                // Straight with the room's walls if that's as good.
                if (size >= least * (degrees > 0f ? 0.985f : 1f))
                    continue;
                (turn, least, low, high) = (degrees, size, a, b);
            }
            var (right, ahead) = Axes(turn);
            Vector2 middle = (low + high) / 2f, half = (high - low) / 2f;
            var isOval = Fits(true);
            var isShape = isOval || Fits(false);
            if (!isShape && (weight < k_LeastLevelOdd * near || weight < k_LeastOdd))
                return false;

            top = new Top { Height = height, Out = new float[count], Holds = holds, SeenArea = piece.Count * square * square };
            for (var at = 0; at < count; at++)
            {
                var off = isShape ? OffShape(MiddleOf(at), isOval) : OffMask(at);
                if (isShape && isLower[at] && !isOn[at])
                    off = Mathf.Max(off, square / 2f);
                top.Out[at] = off;
                top.Area += off < 0f ? square * square : 0f;
            }
            return true;

            Vector2 MiddleOf(int at) => from + square * new Vector2(at / deep + 0.5f, at % deep + 0.5f);

            static (Vector2, Vector2) Axes(float degrees)
            {
                var (sin, cos) = (Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));
                return (new Vector2(cos, sin), new Vector2(-sin, cos));
            }

            float OffShape(Vector2 p, bool oval)
            {
                var x = Mathf.Abs(Vector2.Dot(p, right) - middle.x);
                var z = Mathf.Abs(Vector2.Dot(p, ahead) - middle.y);
                if (oval)
                {
                    var far = new Vector2(x / half.x, z / half.y).magnitude;
                    return far < 1e-3f ? -Mathf.Min(half.x, half.y) : new Vector2(x, z).magnitude * (1f - 1f / far);
                }
                float offX = x - half.x, offZ = z - half.y;
                return offX > 0f && offZ > 0f ? new Vector2(offX, offZ).magnitude : Mathf.Max(offX, offZ);
            }

            // Whether what was seen fills the outline, and what wasn't may well be it.
            bool Fits(bool oval)
            {
                if (Mathf.Min(half.x, half.y) < 2.5f * square)
                    return false;
                int inIt = 0, full = 0, bare = 0, corners = 0, fullCorners = 0, beside = 0, all = 0;
                for (var at = 0; at < count; at++)
                {
                    var off = OffShape(MiddleOf(at), oval);
                    all += isOn[at] ? 1 : 0;
                    beside += isOn[at] && off > 1.5f * square ? 1 : 0;
                    if (off > 0f)
                    {
                        if (oval && off > square && OffShape(MiddleOf(at), false) < 0f)
                        {
                            corners++;
                            fullCorners += mask[at] ? 1 : 0;
                        }
                        continue;
                    }
                    inIt++;
                    if (mask[at] || holds[at])
                        full++;
                    else if (isFloor[at])
                        bare++;
                }
                return full >= k_Full * inIt && bare <= k_Floor * inIt && beside < 0.06f * all && (!oval || fullCorners < 0.3f * corners);
            }

            // By the squares themselves, as far as it matters.
            float OffMask(int at)
            {
                const int far = 3;
                var nearest = (far + 1f) * (far + 1f);
                foreach (var other in Near(at, far, wide, deep))
                    if (mask[other] != mask[at])
                    {
                        int x = other / deep - at / deep, z = other % deep - at % deep;
                        nearest = Mathf.Min(nearest, x * x + z * z);
                    }
                return (mask[at] ? -1f : 1f) * (Mathf.Sqrt(nearest) - 0.5f) * square;
            }
        }

        // Without its holes: grown until they close and shrunk again, and what it goes all around is filled, but for a sink.
        static bool[] Whole(bool[] isOn, List<int> piece, bool[] isLower, int wide, int deep)
        {
            var count = isOn.Length;
            var grown = new bool[count];
            foreach (var at in piece)
                foreach (var other in Near(at, k_Apart, wide, deep))
                    grown[other] = true;
            var outside = new bool[count];
            var line = new List<int>();
            for (var at = 0; at < count; at++)
            {
                int x = at / deep, z = at % deep;
                if (grown[at] || x != 0 && z != 0 && x != wide - 1 && z != deep - 1)
                    continue;
                outside[at] = true;
                line.Add(at);
            }
            for (var i = 0; i < line.Count; i++)
                foreach (var other in Near(line[i], 1, wide, deep))
                {
                    if (grown[other] || outside[other])
                        continue;
                    outside[other] = true;
                    line.Add(other);
                }
            // Shrunk from the outside only.
            var whole = new bool[count];
            for (var at = 0; at < count; at++)
                whole[at] = !outside[at] && (grown[at] || !isLower[at]);
            foreach (var at in line)
                foreach (var other in Near(at, k_Apart, wide, deep))
                    whole[other] = false;
            for (var at = 0; at < count; at++)
                whole[at] = isOn[at] || whole[at] && !isLower[at];
            return whole;
        }
    }
}
