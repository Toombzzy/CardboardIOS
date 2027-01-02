using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // What a pet's body is made of: round pieces along a skeleton that run into each other, and the smooth skin around them. Plain arithmetic, for a background thread. In meters.
    public sealed class Flesh
    {
        public struct Piece
        {
            public Vector3 A, B;
            public float RadiusA, RadiusB;
            public int BoneA, BoneB;
            public Color Color;
            public float Fur;
            // How softly it runs into the others.
            public float Soft;
            // Thinner front to back, as an ear.
            public float Thin;
        }

        const float k_Blend = 0.011f;
        readonly List<Piece> m_Pieces = new();

        public int Count => m_Pieces.Count;
        public Piece this[int i] => m_Pieces[i];

        public void Add(int boneA, int boneB, Vector3 from, Vector3 to, float radiusA, float radiusB, Color color, float fur, float soft = 0.02f, float thin = 1f) =>
            m_Pieces.Add(new Piece { A = from, B = to, RadiusA = radiusA, RadiusB = radiusB, BoneA = boneA, BoneB = boneB, Color = color, Fur = fur, Soft = soft, Thin = thin });

        // How far a place is outside one piece.
        public static float Off(in Piece piece, Vector3 p)
        {
            var along = piece.B - piece.A;
            var from = p - piece.A;
            var share = Mathf.Clamp01(Vector3.Dot(from, along) / Mathf.Max(along.sqrMagnitude, 1e-9f));
            var off = from - share * along;
            var radius = Mathf.Lerp(piece.RadiusA, piece.RadiusB, share);
            if (piece.Thin >= 1f)
                return off.magnitude - radius;
            off.z /= piece.Thin;
            return (off.magnitude - radius) * Mathf.Lerp(piece.Thin, 1f, 0.3f);
        }

        // The lesser of two, rounded where they cross.
        static float Join(float a, float b, float soft)
        {
            var share = Mathf.Max(soft - Mathf.Abs(a - b), 0f) / soft;
            return Mathf.Min(a, b) - 0.25f * share * share * soft;
        }

        // How far a place is outside its skin, less than 0 inside.
        public float Off(Vector3 p)
        {
            var off = 1f;
            foreach (var piece in m_Pieces)
                off = Join(off, Off(piece, p), piece.Soft);
            return off;
        }

        // The way out of it there.
        public Vector3 Way(Vector3 p)
        {
            const float e = 0.0012f;
            var way = new Vector3(Off(p + e * Vector3.right) - Off(p - e * Vector3.right), Off(p + e * Vector3.up) - Off(p - e * Vector3.up), Off(p + e * Vector3.forward) - Off(p - e * Vector3.forward));
            return way.sqrMagnitude > 1e-14f ? way / way.magnitude : Vector3.up;
        }

        // The skin around it, within a box, with a point in every cell of this size that it goes through.
        public (Vector3[] points, int[] triangles) Skin(Vector3 from, Vector3 size, float cell)
        {
            int nx = Mathf.CeilToInt(size.x / cell), ny = Mathf.CeilToInt(size.y / cell), nz = Mathf.CeilToInt(size.z / cell);
            var field = new float[nx * ny * nz];
            Array.Fill(field, 1f);
            foreach (var piece in m_Pieces)
            {
                // Farther off it changes nothing at the surface.
                var reach = Mathf.Max(piece.RadiusA, piece.RadiusB) + 2f * piece.Soft + 2f * cell;
                var least = (Vector3.Min(piece.A, piece.B) - reach * Vector3.one - from) / cell;
                var most = (Vector3.Max(piece.A, piece.B) + reach * Vector3.one - from) / cell;
                for (var x = Mathf.Max(0, (int)least.x); x < Mathf.Min(nx, (int)most.x + 1); x++)
                    for (var y = Mathf.Max(0, (int)least.y); y < Mathf.Min(ny, (int)most.y + 1); y++)
                        for (var z = Mathf.Max(0, (int)least.z); z < Mathf.Min(nz, (int)most.z + 1); z++)
                        {
                            var at = (x * ny + y) * nz + z;
                            field[at] = Join(field[at], Off(piece, from + cell * new Vector3(x, y, z)), piece.Soft);
                        }
            }
            var (points, triangles) = Surround(field, from, nx, ny, nz, cell);
            Smooth(points, cell);
            return (points, triangles);
        }

        // Onto the surface itself: in the middle of their cubes the points make steps along the edge of an ear.
        void Smooth(Vector3[] points, float cell)
        {
            const float little = 0.0005f;
            for (var i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var off = Off(p);
                var way = new Vector3(Off(p + little * Vector3.right), Off(p + little * Vector3.up), Off(p + little * Vector3.forward)) - off * Vector3.one;
                var steep = way.magnitude / little;
                if (steep > 0.2f)
                    points[i] = p - Mathf.Clamp(off / steep, -0.4f * cell, 0.4f * cell) * way.normalized;
            }
        }

        // One point in every small cube the surface goes through, and a square across every step from inside to outside.
        static (Vector3[] points, int[] triangles) Surround(float[] field, Vector3 from, int nx, int ny, int nz, float cell)
        {
            int stepX = ny * nz, stepY = nz;
            var names = new Dictionary<int, int>();
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (var x = 1; x + 1 < nx; x++)
                for (var y = 1; y + 1 < ny; y++)
                    for (var z = 1; z + 1 < nz; z++)
                    {
                        var at = x * stepX + y * stepY + z;
                        Across(at, stepX, stepY, 1);
                        Across(at, stepY, 1, stepX);
                        Across(at, 1, stepX, stepY);
                    }
            return (points.ToArray(), triangles.ToArray());

            void Across(int at, int way, int u, int v)
            {
                var isIn = field[at] < 0f;
                if (field[at + way] < 0f == isIn)
                    return;
                int a = Point(at), b = Point(at - u), c = Point(at - u - v), d = Point(at - v);
                triangles.Add(a);
                triangles.Add(isIn ? b : c);
                triangles.Add(isIn ? c : b);
                triangles.Add(a);
                triangles.Add(isIn ? c : d);
                triangles.Add(isIn ? d : c);
            }

            int Point(int at)
            {
                if (names.TryGetValue(at, out var name))
                    return name;
                var sum = Vector3.zero;
                var count = 0;
                for (var i = 0; i < 8; i++)
                    for (var axis = 1; axis < 8; axis <<= 1)
                    {
                        if ((i & axis) != 0)
                            continue;
                        float here = field[Corner(i)], there = field[Corner(i | axis)];
                        if (here < 0f == there < 0f)
                            continue;
                        var share = here / (here - there);
                        sum += new Vector3((i & 1) + (axis == 1 ? share : 0f), (i >> 1 & 1) + (axis == 2 ? share : 0f), (i >> 2 & 1) + (axis == 4 ? share : 0f));
                        count++;
                    }
                names[at] = points.Count;
                points.Add(from + cell * (new Vector3(at / stepX, at % stepX / stepY, at % stepY) + sum / Mathf.Max(1, count)));
                return points.Count - 1;

                int Corner(int i) => at + (i & 1) * stepX + (i >> 1 & 1) * stepY + (i >> 2 & 1);
            }
        }

        // What belongs to a place on its skin: how much each bone moves it, its color, and how long its fur is. offs and bones are only room to work in, for every piece and every bone.
        public (Color color, float fur) At(Vector3 p, float[] offs, float[] bones)
        {
            var nearest = float.MaxValue;
            for (var j = 0; j < offs.Length; j++)
                nearest = Mathf.Min(nearest, offs[j] = Off(m_Pieces[j], p));
            Array.Clear(bones, 0, bones.Length);
            var color = Color.clear;
            float fur = 0f, colors = 0f;
            for (var j = 0; j < offs.Length; j++)
            {
                var piece = m_Pieces[j];
                var weight = Mathf.Exp(-(offs[j] - nearest) / k_Blend);
                if (weight < 0.02f)
                    continue;
                var along = piece.B - piece.A;
                var share = piece.BoneA == piece.BoneB ? 0f : Mathf.SmoothStep(0f, 1f, Vector3.Dot(p - piece.A, along) / along.sqrMagnitude);
                bones[piece.BoneA] += weight * (1f - share);
                bones[piece.BoneB] += weight * share;
                // Colors change over less than movement does.
                var sharp = Mathf.Exp(-(offs[j] - nearest) / 0.003f);
                color += sharp * piece.Color;
                fur += sharp * piece.Fur;
                colors += sharp;
            }
            return (color / colors, fur / colors);
        }

        // The four that move a point the most. Empties bones.
        public static BoneWeight Largest(float[] bones)
        {
            var weight = new BoneWeight();
            var sum = 0f;
            for (var place = 0; place < 4; place++)
            {
                var best = 0;
                for (var i = 1; i < bones.Length; i++)
                    if (bones[i] > bones[best])
                        best = i;
                var (bone, share) = (best, bones[best]);
                bones[best] = 0f;
                sum += share;
                switch (place)
                {
                    case 0: (weight.boneIndex0, weight.weight0) = (bone, share); break;
                    case 1: (weight.boneIndex1, weight.weight1) = (bone, share); break;
                    case 2: (weight.boneIndex2, weight.weight2) = (bone, share); break;
                    default: (weight.boneIndex3, weight.weight3) = (bone, share); break;
                }
            }
            weight.weight0 /= sum;
            weight.weight1 /= sum;
            weight.weight2 /= sum;
            weight.weight3 /= sum;
            return weight;
        }
    }
}
