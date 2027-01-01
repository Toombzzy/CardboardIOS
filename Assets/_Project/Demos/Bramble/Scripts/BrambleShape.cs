using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Bramble
{
    // Bramble's body, made from nothing but numbers: round pieces along a skeleton that run into each other, with a smooth skin drawn around them, and for each point of it which
    // bones move it, its color, how long its fur is and which way that lies. Plain arithmetic, for a background thread. In meters, standing, its nose along z and its feet at 0.
    public sealed class BrambleShape
    {
        public enum Bone
        {
            Hips, Belly, Chest, Neck, Head, EarLeft, EarRight,
            Tail0, Tail1, Tail2, Tail3, Tail4, Tail5,
            FrontLeftUpper, FrontLeftLower, FrontLeftPaw, FrontRightUpper, FrontRightLower, FrontRightPaw,
            HindLeftUpper, HindLeftLower, HindLeftPaw, HindRightUpper, HindRightLower, HindRightPaw,
            Count,
        }

        // As in Fur.shader.
        public const float k_LongestFur = 0.03f;
        public const int k_TailBones = 6;
        const float k_Cell = 0.0054f;
        const float k_Blend = 0.011f;

        // Where each bone turns, standing.
        public static readonly Vector3[] Rest = MakeRest();

        // A shorthair, blue-gray and white.
        static readonly Color k_Gray = new(0.45f, 0.475f, 0.515f);
        static readonly Color k_DeepGray = new(0.315f, 0.335f, 0.375f);
        static readonly Color k_White = new(0.95f, 0.94f, 0.925f);
        static readonly Color k_Ear = new(0.74f, 0.57f, 0.54f);
        public static readonly Color Nose = new(0.69f, 0.47f, 0.45f);
        public static readonly Color Line = new(0.13f, 0.12f, 0.125f);
        // The right eye's middle and how large it is; the left one is across from it.
        public static readonly Vector3 Eye = new(0.0198f, 0.3135f, 0.2258f);
        public const float k_EyeRadius = 0.0127f;
        // Of its eyelids, which have no fur.
        public static Color Lid => 0.8f * k_DeepGray;

        struct Piece
        {
            public Vector3 A, B;
            public float RadiusA, RadiusB;
            public Bone BoneA, BoneB;
            public Color Color;
            public float Fur;
            // How softly it runs into the others.
            public float Soft;
            // Thinner front to back, as an ear.
            public float Thin;
        }

        public Vector3[] Points { get; private set; }
        public Vector3[] Normals { get; private set; }
        public Vector4[] Combs { get; private set; }
        public Color[] Colors { get; private set; }
        public BoneWeight[] Weights { get; private set; }
        public int[] Triangles { get; private set; }

        static Vector3[] MakeRest()
        {
            var rest = new Vector3[(int)Bone.Count];
            void Set(Bone bone, float x, float y, float z) => rest[(int)bone] = new Vector3(x, y, z);
            Set(Bone.Hips, 0f, 0.2f, -0.13f);
            Set(Bone.Belly, 0f, 0.2f, -0.01f);
            Set(Bone.Chest, 0f, 0.205f, 0.1f);
            Set(Bone.Neck, 0f, 0.232f, 0.14f);
            Set(Bone.Head, 0f, 0.285f, 0.178f);
            Set(Bone.EarLeft, -0.034f, 0.345f, 0.186f);
            Set(Bone.EarRight, 0.034f, 0.345f, 0.186f);
            for (var i = 0; i < k_TailBones; i++)
                Set(Bone.Tail0 + i, 0f, 0.216f - 0.003f * i, -0.182f - 0.045f * i);
            for (var side = -1; side <= 1; side += 2)
            {
                var front = side < 0 ? Bone.FrontLeftUpper : Bone.FrontRightUpper;
                Set(front, side * 0.042f, 0.185f, 0.108f);
                Set(front + 1, side * 0.046f, 0.108f, 0.092f);
                Set(front + 2, side * 0.044f, 0.03f, 0.112f);
                var hind = side < 0 ? Bone.HindLeftUpper : Bone.HindRightUpper;
                Set(hind, side * 0.044f, 0.185f, -0.125f);
                Set(hind + 1, side * 0.055f, 0.115f, -0.088f);
                Set(hind + 2, side * 0.048f, 0.062f, -0.165f);
            }
            return rest;
        }

        static Vector3 EarFoot(int side) => new(side * 0.0265f, 0.332f, 0.186f);
        static Vector3 EarTip(int side) => new(side * 0.0405f, 0.378f, 0.183f);
        const float k_EarFoot = 0.0245f;
        const float k_EarTip = 0.0055f;

        // How far out its skin is at a place of its face, seen from the front.
        public static Vector3 OnFace(float x, float y)
        {
            s_Face ??= Pieces();
            var z = 0.29f;
            for (var step = 0; step < 60; step++)
            {
                var off = Off(s_Face, new Vector3(x, y, z));
                if (off < 0.0001f)
                    break;
                z -= 0.8f * off;
            }
            return new Vector3(x, y, z);
        }

        static List<Piece> s_Face;

        static List<Piece> Pieces()
        {
            var pieces = new List<Piece>();
            Vector3 At(Bone bone) => Rest[(int)bone];
            void Add(Bone a, Bone b, Vector3 from, Vector3 to, float ra, float rb, Color color, float fur, float soft = 0.02f, float thin = 1f) =>
                pieces.Add(new Piece { A = from, B = to, RadiusA = ra, RadiusB = rb, BoneA = a, BoneB = b, Color = color, Fur = fur, Soft = soft, Thin = thin });

            Add(Bone.Hips, Bone.Belly, new Vector3(0f, 0.19f, -0.135f), new Vector3(0f, 0.19f, -0.03f), 0.059f, 0.06f, k_Gray, 0.24f, 0.03f);
            Add(Bone.Belly, Bone.Chest, new Vector3(0f, 0.188f, -0.01f), new Vector3(0f, 0.192f, 0.1f), 0.06f, 0.061f, k_Gray, 0.24f, 0.03f);
            Add(Bone.Chest, Bone.Neck, new Vector3(0f, 0.198f, 0.118f), new Vector3(0f, 0.24f, 0.148f), 0.052f, 0.043f, k_Gray, 0.26f, 0.03f);
            // The throat.
            Add(Bone.Chest, Bone.Neck, new Vector3(0f, 0.185f, 0.14f), new Vector3(0f, 0.23f, 0.168f), 0.034f, 0.036f, k_White, 0.34f);
            Add(Bone.Neck, Bone.Head, new Vector3(0f, 0.242f, 0.15f), new Vector3(0f, 0.285f, 0.178f), 0.04f, 0.04f, k_Gray, 0.26f);
            // The head: skull, cheeks, brow, muzzle and chin.
            Add(Bone.Head, Bone.Head, new Vector3(0f, 0.311f, 0.178f), new Vector3(0f, 0.306f, 0.199f), 0.0465f, 0.0435f, k_Gray, 0.15f);
            for (var side = -1; side <= 1; side += 2)
            {
                Add(Bone.Head, Bone.Head, new Vector3(side * 0.0275f, 0.295f, 0.19f), new Vector3(side * 0.02f, 0.288f, 0.214f), 0.0255f, 0.0205f, k_Gray, 0.2f);
                Add(Bone.Head, Bone.Head, new Vector3(side * 0.0105f, 0.2885f, 0.23f), new Vector3(side * 0.0088f, 0.2872f, 0.2445f), 0.0135f, 0.0118f, k_White, 0.07f, 0.006f);
            }
            Add(Bone.Head, Bone.Head, new Vector3(0f, 0.319f, 0.212f), new Vector3(0f, 0.3005f, 0.2455f), 0.0175f, 0.0088f, k_Gray, 0.06f, 0.014f);
            Add(Bone.Head, Bone.Head, new Vector3(0f, 0.2765f, 0.215f), new Vector3(0f, 0.2755f, 0.2375f), 0.0125f, 0.0088f, k_White, 0.1f, 0.008f);
            for (var side = -1; side <= 1; side += 2)
            {
                var ear = side < 0 ? Bone.EarLeft : Bone.EarRight;
                // Its brow, out over the eye, and the edge of the cheek under it: the eye lies in between.
                Add(Bone.Head, Bone.Head, new Vector3(side * 0.0105f, 0.3245f, 0.2255f), new Vector3(side * 0.029f, 0.3265f, 0.2125f), 0.0088f, 0.0085f, k_Gray, 0.05f, 0.01f);
                Add(Bone.Head, Bone.Head, new Vector3(side * 0.0125f, 0.3005f, 0.2275f), new Vector3(side * 0.0285f, 0.3025f, 0.2155f), 0.007f, 0.007f, k_Gray, 0.06f, 0.01f);
                // One smooth cone, no thinner at its tip than the squares of its skin.
                Add(ear, ear, EarFoot(side), EarTip(side), k_EarFoot, k_EarTip, k_Gray, 0.06f, 0.008f, 0.52f);
            }
            for (var i = 0; i < k_TailBones; i++)
            {
                var from = At(Bone.Tail0 + i);
                var to = i + 1 < k_TailBones ? At(Bone.Tail0 + i + 1) : from + new Vector3(0f, -0.003f, -0.04f);
                var radii = new[] { 0.015f, 0.0135f, 0.0128f, 0.0124f, 0.0118f, 0.0105f, 0.007f };
                Add(Bone.Tail0 + i, Bone.Tail0 + i, from, to, radii[i], radii[i + 1], i < 3 ? k_Gray : k_DeepGray, 0.27f, 0.0012f);
            }
            for (var side = -1; side <= 1; side += 2)
            {
                var front = side < 0 ? Bone.FrontLeftUpper : Bone.FrontRightUpper;
                Add(front, front, At(front) + new Vector3(-side * 0.006f, 0f, 0f), At(front + 1), 0.032f, 0.0195f, k_Gray, 0.2f, 0.018f);
                Add(front + 1, front + 1, At(front + 1), At(front + 2), 0.0185f, 0.0135f, k_White, 0.13f, 0.01f);
                Add(front + 2, front + 2, At(front + 2), new Vector3(side * 0.044f, 0.0155f, 0.13f), 0.0135f, 0.0155f, k_White, 0.13f, 0.01f);
                for (var toe = -1; toe <= 1; toe++)
                    Add(front + 2, front + 2, new Vector3(side * 0.044f + toe * 0.0095f, 0.011f, 0.136f), new Vector3(side * 0.044f + toe * 0.01f, 0.0092f, 0.1425f), 0.0088f, 0.0078f, k_White, 0.07f, 0.003f);
                var hind = side < 0 ? Bone.HindLeftUpper : Bone.HindRightUpper;
                Add(hind, hind, At(hind) + new Vector3(-side * 0.006f, -0.006f, 0f), At(hind + 1), 0.046f, 0.026f, k_Gray, 0.22f, 0.022f);
                Add(hind + 1, hind + 1, At(hind + 1), At(hind + 2), 0.0245f, 0.0135f, k_Gray, 0.15f, 0.012f);
                Add(hind + 2, hind + 2, At(hind + 2), new Vector3(side * 0.048f, 0.0165f, -0.142f), 0.0125f, 0.0145f, k_White, 0.14f, 0.008f);
                Add(hind + 2, hind + 2, new Vector3(side * 0.048f, 0.0155f, -0.142f), new Vector3(side * 0.048f, 0.0145f, -0.126f), 0.0145f, 0.0145f, k_White, 0.12f, 0.008f);
                for (var toe = -1; toe <= 1; toe++)
                    Add(hind + 2, hind + 2, new Vector3(side * 0.048f + toe * 0.0095f, 0.0108f, -0.118f), new Vector3(side * 0.048f + toe * 0.01f, 0.009f, -0.112f), 0.0087f, 0.0077f, k_White, 0.07f, 0.003f);
            }
            return pieces;
        }

        static float Off(in Piece piece, Vector3 p)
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

        static float Off(List<Piece> pieces, Vector3 p)
        {
            var off = 1f;
            foreach (var piece in pieces)
                off = Join(off, Off(piece, p), piece.Soft);
            return off;
        }

        public static BrambleShape Make()
        {
            var pieces = Pieces();
            var from = new Vector3(-0.13f, -0.012f, -0.47f);
            int nx = Mathf.CeilToInt(0.26f / k_Cell), ny = Mathf.CeilToInt(0.45f / k_Cell), nz = Mathf.CeilToInt(0.75f / k_Cell);
            var field = new float[nx * ny * nz];
            Array.Fill(field, 1f);
            foreach (var piece in pieces)
            {
                // Farther off it changes nothing at the surface.
                var reach = Mathf.Max(piece.RadiusA, piece.RadiusB) + 2f * piece.Soft + 2f * k_Cell;
                var least = (Vector3.Min(piece.A, piece.B) - reach * Vector3.one - from) / k_Cell;
                var most = (Vector3.Max(piece.A, piece.B) + reach * Vector3.one - from) / k_Cell;
                for (var x = Mathf.Max(0, (int)least.x); x < Mathf.Min(nx, (int)most.x + 1); x++)
                    for (var y = Mathf.Max(0, (int)least.y); y < Mathf.Min(ny, (int)most.y + 1); y++)
                        for (var z = Mathf.Max(0, (int)least.z); z < Mathf.Min(nz, (int)most.z + 1); z++)
                        {
                            var at = (x * ny + y) * nz + z;
                            field[at] = Join(field[at], Off(piece, from + k_Cell * new Vector3(x, y, z)), piece.Soft);
                        }
            }
            var shape = new BrambleShape();
            shape.Surround(field, from, nx, ny, nz);
            shape.Smooth(pieces);
            shape.Dress(pieces);
            return shape;
        }

        // Onto the surface itself: in the middle of their cubes the points make steps along the edge of an ear.
        void Smooth(List<Piece> pieces)
        {
            const float little = 0.0005f;
            for (var i = 0; i < Points.Length; i++)
            {
                var p = Points[i];
                var off = Off(pieces, p);
                var way = new Vector3(Off(pieces, p + little * Vector3.right), Off(pieces, p + little * Vector3.up), Off(pieces, p + little * Vector3.forward)) - off * Vector3.one;
                var steep = way.magnitude / little;
                if (steep > 0.2f)
                    Points[i] = p - Mathf.Clamp(off / steep, -0.4f * k_Cell, 0.4f * k_Cell) * way.normalized;
            }
        }

        // One point in every small cube the surface goes through, and a square across every step from inside to outside.
        void Surround(float[] field, Vector3 from, int nx, int ny, int nz)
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
            Points = points.ToArray();
            Triangles = triangles.ToArray();

            void Across(int at, int way, int u, int v)
            {
                var isIn = field[at] < 0f;
                if (field[at + way] < 0f == isIn)
                    return;
                int a = Point(at), b = Point(at - u), c = Point(at - u - v), d = Point(at - v);
                triangles.AddRange(isIn ? new[] { a, b, c, a, c, d } : new[] { a, c, b, a, d, c });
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
                points.Add(from + k_Cell * (new Vector3(at / stepX, at % stepX / stepY, at % stepY) + sum / Mathf.Max(1, count)));
                return points.Count - 1;

                int Corner(int i) => at + (i & 1) * stepX + (i >> 1 & 1) * stepY + (i >> 2 & 1);
            }
        }

        // Puts every point exactly on the surface, and finds what belongs to it.
        void Dress(List<Piece> pieces)
        {
            var count = Points.Length;
            Normals = new Vector3[count];
            Combs = new Vector4[count];
            Colors = new Color[count];
            Weights = new BoneWeight[count];
            var offs = new float[pieces.Count];
            var bones = new float[(int)Bone.Count];
            for (var i = 0; i < count; i++)
            {
                var p = Points[i];
                for (var step = 0; step < 2; step++)
                {
                    Normals[i] = Way(p);
                    p -= Mathf.Clamp(Off(pieces, p), -0.5f * k_Cell, 0.5f * k_Cell) * Normals[i];
                }
                Points[i] = p;
                var nearest = float.MaxValue;
                for (var j = 0; j < offs.Length; j++)
                    nearest = Mathf.Min(nearest, offs[j] = Off(pieces[j], p));
                Array.Clear(bones, 0, bones.Length);
                var color = Color.clear;
                float fur = 0f, all = 0f, colors = 0f;
                for (var j = 0; j < offs.Length; j++)
                {
                    var piece = pieces[j];
                    var weight = Mathf.Exp(-(offs[j] - nearest) / k_Blend);
                    if (weight < 0.02f)
                        continue;
                    var along = piece.B - piece.A;
                    var share = piece.BoneA == piece.BoneB ? 0f : Mathf.SmoothStep(0f, 1f, Vector3.Dot(p - piece.A, along) / along.sqrMagnitude);
                    bones[(int)piece.BoneA] += weight * (1f - share);
                    bones[(int)piece.BoneB] += weight * share;
                    all += weight;
                    // Colors change over less than movement does.
                    var sharp = Mathf.Exp(-(offs[j] - nearest) / 0.003f);
                    color += sharp * piece.Color;
                    fur += sharp * piece.Fur;
                    colors += sharp;
                }
                Weights[i] = Largest(bones);
                color = Marked(color / colors, p, Normals[i]);
                fur /= colors;
                // Short around the eyes, with a dark line along them.
                var toEye = Vector3.Distance(new Vector3(Mathf.Abs(p.x), p.y, p.z), Eye);
                fur *= Mathf.SmoothStep(0.03f, 1f, (toEye - k_EyeRadius - 0.001f) / 0.02f);
                color = Color.Lerp(color, Line, 0.8f * Mathf.SmoothStep(0f, 1f, (k_EyeRadius + 0.0005f - toEye) / 0.002f));
                // And none under its nose.
                fur *= Mathf.SmoothStep(0.1f, 1f, (Vector3.Distance(p, new Vector3(0f, 0.2995f, 0.2545f)) - 0.005f) / 0.006f);
                // Linear, as the shader takes it.
                Colors[i] = new Color(Mathf.GammaToLinearSpace(color.r), Mathf.GammaToLinearSpace(color.g), Mathf.GammaToLinearSpace(color.b), fur);
                // Backwards and a little down; on the legs, down; on the face, away from the nose.
                var lies = p.y < 0.13f && p.z > -0.2f ? Vector3.down : p.z > 0.16f && p.y > 0.26f ? (p - new Vector3(0f, 0.295f, 0.26f)).normalized : new Vector3(0f, -0.35f, -1f);
                lies -= Vector3.Dot(lies, Normals[i]) * Normals[i];
                lies = lies.sqrMagnitude > 1e-6f ? lies.normalized : Vector3.Cross(Normals[i], Vector3.right).normalized;
                Combs[i] = new Vector4(lies.x, lies.y, lies.z, 1f);
            }

            Vector3 Way(Vector3 p)
            {
                const float e = 0.0012f;
                var way = new Vector3(Off(pieces, p + e * Vector3.right) - Off(pieces, p - e * Vector3.right),
                    Off(pieces, p + e * Vector3.up) - Off(pieces, p - e * Vector3.up), Off(pieces, p + e * Vector3.forward) - Off(pieces, p - e * Vector3.forward));
                return way.sqrMagnitude > 1e-14f ? way / way.magnitude : Vector3.up;
            }
        }

        // The white of its belly, chest and the blaze between its eyes, its darker back, and the insides of its ears.
        static Color Marked(Color color, Vector3 p, Vector3 way)
        {
            var isGray = Mathf.Clamp01(1f - 4f * Mathf.Abs(color.g - k_Gray.g));
            // No coat is one even color.
            var uneven = 0.5f * Mathf.Sin(61f * p.z + 23f * p.y + 2f * Mathf.Sin(47f * p.x)) + 0.5f * Mathf.Sin(38f * p.y - 29f * p.z + 71f * p.x);
            color = Color.Lerp(color, k_DeepGray, isGray * Mathf.Clamp01(0.14f + 0.12f * uneven));
            if (p.z > -0.18f && p.z < 0.19f && p.y > 0.1f && p.y < 0.27f)
            {
                // Not on its legs.
                float edge = 0.05f * uneven, middle = Mathf.SmoothStep(0f, 1f, (0.042f - Mathf.Abs(p.x)) / 0.01f);
                color = Color.Lerp(color, k_DeepGray, isGray * 0.4f * Mathf.SmoothStep(0f, 1f, (way.y - 0.45f) / 0.4f));
                color = Color.Lerp(color, k_White, isGray * middle * Mathf.SmoothStep(0f, 1f, (-way.y - 0.42f + edge) / 0.14f));
                if (p.z > 0.09f)
                    color = Color.Lerp(color, k_White, isGray * middle * Mathf.SmoothStep(0f, 1f, (way.z - 0.5f + edge) / 0.14f));
            }
            // Its coat has faint bands, as most gray ones do: around the tail and down its sides, and over the brow.
            var band = p.z < -0.2f ? Mathf.Sin(230f * p.z) : p.y > 0.325f && p.z > 0.16f ? Mathf.Sin(620f * Mathf.Abs(p.x) + 1.2f) : Mathf.Sin(170f * p.z + 26f * p.y + 1.5f * uneven);
            color = Color.Lerp(color, k_DeepGray, isGray * Mathf.Clamp01(1f - 4f * (color.g - k_Gray.g)) * 0.3f * Mathf.SmoothStep(0f, 1f, 0.5f + 0.9f * band));
            // White from its chin up over the cheeks, and up between its eyes to a soft point.
            if (p.z > 0.185f && p.y < 0.345f && p.y > 0.25f)
            {
                var x = Mathf.Abs(p.x) + 0.0012f * uneven;
                var wide = p.y > 0.307f ? Mathf.Lerp(0.0075f, 0.0005f, (p.y - 0.307f) / 0.034f) : Mathf.Lerp(0.0075f, 0.034f, Mathf.Pow((0.307f - p.y) / 0.022f, 1.4f));
                color = Color.Lerp(color, k_White, isGray * Mathf.SmoothStep(0f, 1f, 0.5f + (wide - x) / 0.006f));
            }
            // The insides of its ears, darker deep down, within a rim of fur.
            var side = p.x < 0f ? -1 : 1;
            Vector3 foot = EarFoot(side), up = EarTip(side) - foot;
            var share = Vector3.Dot(p - foot, up) / up.sqrMagnitude;
            if (way.z > 0.2f && share > 0.12f)
            {
                var off = p - foot - share * up;
                var inner = 0.66f * Mathf.Lerp(k_EarFoot, k_EarTip, share) - 0.0008f;
                var inIt = Mathf.Clamp01((way.z - 0.2f) * 3f) * Mathf.SmoothStep(0f, 1f, (inner - Mathf.Abs(off.x)) / 0.005f) * Mathf.SmoothStep(0f, 1f, (share - 0.2f) / 0.2f) * Mathf.SmoothStep(0f, 1f, (0.98f - share) / 0.12f);
                color = Color.Lerp(color, Color.Lerp(0.72f * k_Ear, k_Ear, share), inIt);
            }
            return color;
        }

        static BoneWeight Largest(float[] bones)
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

        // For the main thread.
        public Mesh ToMesh()
        {
            var mesh = new Mesh { name = "Bramble", indexFormat = Points.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetTangents(Combs);
            mesh.SetColors(Colors);
            mesh.SetUVs(0, Points);
            mesh.boneWeights = Weights;
            var poses = new Matrix4x4[(int)Bone.Count];
            for (var i = 0; i < poses.Length; i++)
                poses[i] = Matrix4x4.Translate(-Rest[i]);
            mesh.bindposes = poses;
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
