using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // Thistle's body, an African grey made from nothing but numbers: a smooth skin around round pieces (Flesh), over a thousand small feathers laid over it like roof tiles, two wings (Wing) and
    // a tail of long ones, and a beak and feet of their own. Plain arithmetic, for a background thread. In meters, perched, its beak along z and its feet at 0.
    public sealed class ThistleShape
    {
        public enum Bone
        {
            Body, Neck0, Neck1, Neck2, Head, Jaw, Tail, TailLeft, TailRight,
            LeftThigh, LeftShin, LeftFoot, LeftToes, LeftBackToes, RightThigh, RightShin, RightFoot, RightToes, RightBackToes,
            // Then the feathers of the left wing, and those of the right.
            Quills,
        }

        public const int k_Bones = (int)Bone.Quills + 2 * Wing.k_Quills;
        public static int QuillBone(int side, int quill) => (int)Bone.Quills + side * Wing.k_Quills + quill;

        // How far its back leans up as it's made, in degrees, and the way from tail to chest, and out of its back.
        public const float k_Lean = 40f;
        public static readonly Vector3 Along = Quaternion.Euler(-k_Lean, 0f, 0f) * Vector3.forward;
        public static readonly Vector3 Back = Quaternion.Euler(-k_Lean, 0f, 0f) * Vector3.up;
        // Where each bone turns. The wings' feathers are made apart from the rest, each where it is on an open wing.
        public static readonly Vector3[] Rest = MakeRest();
        // Of its right foot: the middle of its toes.
        public static readonly Vector3 Foot = new(0.021f, 0.0042f, 0.002f);
        public const float k_EyeRadius = 0.0062f;
        // The way it looks out of the head, in degrees from straight ahead.
        public const float k_EyesOut = 70f;
        // How much of the eyeball the lids leave open, as an angle from its middle, in degrees.
        public const float k_EyeOpen = 44f;
        // The right eye's middle: as deep in the head as its ring lies on the skin.
        public static readonly Vector3 Eye = FindEye();

        static readonly Color k_Gray = new(0.49f, 0.505f, 0.53f);
        static readonly Color k_HeadGray = new(0.55f, 0.56f, 0.58f);
        static readonly Color k_Breast = new(0.59f, 0.605f, 0.63f);
        static readonly Color k_Belly = new(0.70f, 0.71f, 0.725f);
        static readonly Color k_BackGray = new(0.40f, 0.415f, 0.445f);
        static readonly Color k_Rump = new(0.76f, 0.77f, 0.78f);
        static readonly Color k_Slate = new(0.335f, 0.35f, 0.38f);
        static readonly Color k_Dark = new(0.20f, 0.21f, 0.235f);
        static readonly Color k_Red = new(0.73f, 0.085f, 0.09f);
        static readonly Color k_Face = new(0.87f, 0.86f, 0.84f);
        static readonly Color k_Cere = new(0.66f, 0.65f, 0.64f);
        static readonly Color k_Beak = new(0.085f, 0.085f, 0.095f);
        static readonly Color k_FootGray = new(0.36f, 0.36f, 0.37f);
        public static readonly Color Lid = new(0.74f, 0.73f, 0.72f);

        const float k_Cell = 0.003f;

        readonly List<Vector3> m_Points = new();
        readonly List<Vector3> m_Normals = new();
        readonly List<Color> m_Colors = new();
        readonly List<Vector4> m_Places = new();
        readonly List<Vector4> m_Kinds = new();
        readonly List<BoneWeight> m_Weights = new();
        readonly List<int> m_Triangles = new();
        readonly System.Random m_Random = new(7);

        public IReadOnlyList<Vector3> Points => m_Points;
        public IReadOnlyList<Vector3> Normals => m_Normals;
        public IReadOnlyList<Color> Colors => m_Colors;
        public IReadOnlyList<BoneWeight> Weights => m_Weights;
        public IReadOnlyList<int> Triangles => m_Triangles;
        // The picture of its eyes, once for each size of its pupil, the smallest first.
        public const int k_Pupils = 6;
        public Color32[][] Irises { get; } = new Color32[k_Pupils][];
        // How many small feathers lie on its skin.
        public int Feathers { get; private set; }

        static Vector3[] MakeRest()
        {
            var rest = new Vector3[k_Bones];
            void Set(Bone bone, float x, float y, float z) => rest[(int)bone] = new Vector3(x, y, z);
            Set(Bone.Body, 0f, 0.098f, -0.004f);
            Set(Bone.Neck0, 0f, 0.142f, 0.017f);
            Set(Bone.Neck1, 0f, 0.162f, 0.0205f);
            Set(Bone.Neck2, 0f, 0.181f, 0.022f);
            Set(Bone.Head, 0f, 0.2f, 0.0235f);
            Set(Bone.Jaw, 0f, 0.1955f, 0.044f);
            for (var bone = Bone.Tail; bone <= Bone.TailRight; bone++)
                rest[(int)bone] = rest[(int)Bone.Body] - 0.058f * Along;
            for (var side = -1; side <= 1; side += 2)
            {
                var thigh = side < 0 ? Bone.LeftThigh : Bone.RightThigh;
                Set(thigh, side * 0.021f, 0.079f, -0.003f);
                Set(thigh + 1, side * 0.0245f, 0.058f, 0.0135f);
                Set(thigh + 2, side * 0.0215f, 0.0325f, -0.0105f);
                Set(thigh + 3, side * 0.021f, 0.0042f, 0.002f);
                Set(thigh + 4, side * 0.021f, 0.0042f, 0.002f);
            }
            for (var quill = 0; quill < Wing.k_Quills; quill++)
            {
                var at = Wing.Quill(Wing.Made, quill);
                rest[QuillBone(0, quill)] = Wing.Mirrored(at).at;
                rest[QuillBone(1, quill)] = at.at;
            }
            return rest;
        }

        static Vector3 FindEye()
        {
            var flesh = Pieces();
            var from = new Vector3(0f, 0.2102f, 0.0285f);
            var way = EyeTurn(1) * Vector3.forward;
            var far = 0.008f;
            while (far < 0.04f && flesh.Off(from + far * way) < 0f)
                far += 0.0001f;
            return from + (far + 0.0005f - k_EyeRadius * Mathf.Cos(k_EyeOpen * Mathf.Deg2Rad)) * way;
        }

        static Flesh Pieces()
        {
            var flesh = new Flesh();
            var body = Rest[(int)Bone.Body];
            void Add(Bone a, Bone b, Vector3 from, Vector3 to, float ra, float rb, Color color, float soft = 0.022f) => flesh.Add((int)a, (int)b, from, to, ra, rb, color, 0f, soft);

            Add(Bone.Body, Bone.Body, body - 0.045f * Along - 0.002f * Back, body - 0.016f * Along, 0.021f, 0.0315f, k_Gray, 0.024f);
            Add(Bone.Body, Bone.Body, body - 0.016f * Along, body + 0.02f * Along, 0.0315f, 0.033f, k_Gray, 0.024f);
            // Where the tail comes out.
            Add(Bone.Body, Bone.Tail, body - 0.045f * Along, body - 0.07f * Along + 0.001f * Back, 0.0165f, 0.0085f, k_Rump);
            Add(Bone.Body, Bone.Neck0, body + 0.02f * Along, new Vector3(0f, 0.142f, 0.0185f), 0.031f, 0.033f, k_Gray, 0.024f);
            Add(Bone.Neck0, Bone.Neck1, new Vector3(0f, 0.142f, 0.0185f), new Vector3(0f, 0.162f, 0.0215f), 0.032f, 0.0245f, k_Gray);
            Add(Bone.Neck1, Bone.Neck2, new Vector3(0f, 0.162f, 0.0215f), new Vector3(0f, 0.181f, 0.022f), 0.0245f, 0.0185f, k_Gray);
            Add(Bone.Neck2, Bone.Head, new Vector3(0f, 0.181f, 0.022f), new Vector3(0f, 0.2f, 0.0225f), 0.0185f, 0.0152f, k_HeadGray);
            // The head: a skull that's flat on top, its forehead, its cheeks and the root of the beak.
            Add(Bone.Head, Bone.Head, new Vector3(0f, 0.2085f, 0.0165f), new Vector3(0f, 0.2095f, 0.0285f), 0.016f, 0.014f, k_HeadGray);
            Add(Bone.Head, Bone.Head, new Vector3(0f, 0.2075f, 0.03f), new Vector3(0f, 0.2075f, 0.0425f), 0.0122f, 0.0085f, k_HeadGray, 0.012f);
            for (var side = -1; side <= 1; side += 2)
            {
                Add(Bone.Head, Bone.Head, new Vector3(side * 0.0056f, 0.1975f, 0.026f), new Vector3(side * 0.005f, 0.1945f, 0.039f), 0.01f, 0.0084f, k_HeadGray, 0.014f);
                // Over its eyes, so that they look sideways and not up.
                Add(Bone.Head, Bone.Head, new Vector3(side * 0.0072f, 0.2155f, 0.024f), new Vector3(side * 0.0058f, 0.215f, 0.0365f), 0.0092f, 0.0068f, k_HeadGray, 0.01f);
                var thigh = side < 0 ? Bone.LeftThigh : Bone.RightThigh;
                Vector3 hip = Rest[(int)thigh], knee = Rest[(int)thigh + 1], ankle = Rest[(int)thigh + 2];
                Add(thigh, thigh, hip, knee, 0.0185f, 0.0135f, k_Belly, 0.018f);
                Add(thigh + 1, thigh + 1, knee, Vector3.Lerp(knee, ankle, 0.85f), 0.0128f, 0.0062f, k_Belly, 0.012f);
            }
            return flesh;
        }

        static float Step(float from, float to, float at) => Mathf.SmoothStep(0f, 1f, (at - from) / (to - from));

        // How far a place is from the middle of the bare white face, which reaches from around the eye to the beak: 1 is its edge.
        static float FromFace(Vector3 p)
        {
            if (Mathf.Abs(p.x) < 0.0045f || p.z < 0.016f)
                return 9f;
            float y = p.y - 0.2095f, z = p.z - 0.0345f;
            var around = new Vector2(z / 0.0112f, y / 0.0088f).magnitude;
            var toBeak = z > 0f ? Mathf.Abs(y + 0.0006f) / 0.0084f : 9f;
            // The two run into each other.
            return Mathf.Pow(Mathf.Pow(around + 0.01f, -5f) + Mathf.Pow(toBeak + 0.01f, -5f), -0.2f);
        }

        static float Face(Vector3 p) => 1f - Step(0.86f, 1.12f, FromFace(p));

        // How much a place belongs to a leg.
        static float OnLeg(Vector3 p) => Mathf.Abs(p.x) > 0.006f ? Step(0.07f, 0.058f, p.y) * Step(-0.03f, -0.022f, p.z) : 0f;

        public static ThistleShape Make()
        {
            var shape = new ThistleShape();
            var flesh = Pieces();
            shape.Skin(flesh);
            shape.Cover(flesh);
            for (var side = 0; side < 2; side++)
                shape.MakeWing(side);
            shape.MakeTail();
            shape.MakeBeak();
            shape.MakeEyeRings();
            for (var side = -1; side <= 1; side += 2)
                shape.MakeFoot(side);
            for (var i = 0; i < k_Pupils; i++)
                shape.Irises[i] = MakeIris(Mathf.Lerp(0.16f, 0.41f, i / (k_Pupils - 1f)));
            return shape;
        }

        // ---- The pieces it's put together from

        int Point(Vector3 at, Vector3 normal, Color color, Vector4 place, Vector4 kind, in BoneWeight weight)
        {
            m_Points.Add(at);
            m_Normals.Add(normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.up);
            // Linear, as the shader takes it.
            m_Colors.Add(new Color(Mathf.GammaToLinearSpace(color.r), Mathf.GammaToLinearSpace(color.g), Mathf.GammaToLinearSpace(color.b), color.a));
            m_Places.Add(place);
            m_Kinds.Add(kind);
            m_Weights.Add(weight);
            return m_Points.Count - 1;
        }

        // Its front is the side its normals are on.
        void Triangle(int a, int b, int c)
        {
            var out_ = Vector3.Cross(m_Points[b] - m_Points[a], m_Points[c] - m_Points[a]);
            if (out_.sqrMagnitude < 1e-20f)
                return;
            if (Vector3.Dot(out_, m_Normals[a] + m_Normals[b] + m_Normals[c]) < 0f)
                (b, c) = (c, b);
            m_Triangles.Add(a);
            m_Triangles.Add(b);
            m_Triangles.Add(c);
        }

        void Square(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        static BoneWeight All(int bone) => new() { boneIndex0 = bone, weight0 = 1f };
        static BoneWeight Two(int one, int other, float share) => new() { boneIndex0 = one, weight0 = 1f - share, boneIndex1 = other, weight1 = share };

        float Any(float least, float most) => Mathf.Lerp(least, most, (float)m_Random.NextDouble());

        // What's under the feathers, and shows on its face.
        void Skin(Flesh flesh)
        {
            var (points, triangles) = flesh.Skin(new Vector3(-0.07f, -0.005f, -0.1f), new Vector3(0.14f, 0.26f, 0.19f), k_Cell);
            var offs = new float[flesh.Count];
            var bones = new float[k_Bones];
            var first = m_Points.Count;
            foreach (var point in points)
            {
                var normal = flesh.Way(point);
                var p = point - Mathf.Clamp(flesh.Off(point), -0.5f * k_Cell, 0.5f * k_Cell) * normal;
                flesh.At(p, offs, bones);
                var (color, _) = Plumage(p, normal);
                Point(p, normal, Color.Lerp(0.72f * color, k_Face, Face(p)), Vector4.zero, Vector4.zero, Flesh.Largest(bones));
            }
            foreach (var i in triangles)
                m_Triangles.Add(first + i);
        }

        // The color of the feathers at a place, and how pale their edges are.
        static (Color color, float edge) Plumage(Vector3 p, Vector3 normal)
        {
            var from = p - Rest[(int)Bone.Body];
            float along = Vector3.Dot(from, Along), back = Vector3.Dot(normal, Back);
            float head = Step(0.168f, 0.196f, p.y), neck = Step(0.136f, 0.16f, p.y);
            var front = Step(-0.15f, -0.75f, back);
            var body = Color.Lerp(k_BackGray, Color.Lerp(k_Breast, k_Belly, Step(0.015f, -0.03f, along)), front);
            // The rump is nearly white, and what's around the tail is red.
            body = Color.Lerp(body, k_Rump, Step(-0.03f, -0.045f, along) * Step(-0.2f, 0.3f, back));
            body = Color.Lerp(body, k_Red, Step(-0.05f, -0.06f, along + 0.012f * front));
            var color = Color.Lerp(Color.Lerp(body, Color.Lerp(k_Gray, k_Breast, 0.5f * Step(0.1f, 0.8f, normal.z)), neck), k_HeadGray, head);
            color = Color.Lerp(color, Color.Lerp(k_Breast, k_Belly, 0.25f), OnLeg(p));
            // Toward the face they're nearly white.
            color = Color.Lerp(k_Face, color, Mathf.Lerp(0.35f, 1f, Step(0.95f, 1.75f, FromFace(p))));
            return (color, Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0.2f, 0.5f, front), 0.72f, neck), 0.9f, head));
        }

        // The way feathers lie: from the beak back over the head, down the neck, and along the body to the tail.
        static Vector3 Comb(Vector3 p, Vector3 normal)
        {
            var away = (p - new Vector3(0f, 0.206f, 0.058f)).normalized;
            var way = Vector3.Slerp(-Along, Vector3.Slerp(new Vector3(0f, -1f, -0.12f).normalized, away, Step(0.176f, 0.2f, p.y)), Step(0.118f, 0.15f, p.y));
            way = Vector3.Slerp(way, Vector3.down, OnLeg(p));
            way -= Vector3.Dot(way, normal) * normal;
            return way.sqrMagnitude > 1e-8f ? way.normalized : Vector3.Cross(normal, Vector3.right).normalized;
        }

        // How far apart they are, in meters.
        static float Apart(Vector3 p, Vector3 normal)
        {
            float head = Step(0.166f, 0.19f, p.y), neck = Step(0.13f, 0.16f, p.y);
            var apart = Mathf.Lerp(Mathf.Lerp(0.0089f, 0.0058f, neck), 0.0037f, head);
            apart = Mathf.Lerp(Mathf.Lerp(apart, 0.0058f, Mathf.Abs(p.x) > 0.004f ? Step(0.092f, 0.074f, p.y) * Step(-0.03f, -0.02f, p.z) : 0f), 0.0046f, OnLeg(p));
            // Smaller and smaller toward the face.
            if (head > 0.5f && Mathf.Abs(normal.y) < 0.95f)
                apart = Mathf.Lerp(0.0026f, apart, Step(1f, 2.4f, FromFace(p)));
            return apart;
        }

        // Feathers all over the skin: first spread at random, none too near another, and then pushed apart until they lie evenly, as they grow.
        void Cover(Flesh flesh)
        {
            int count = m_Triangles.Count / 3;
            var sums = new float[count];
            var sum = 0f;
            for (var i = 0; i < count; i++)
                sums[i] = sum += Vector3.Cross(m_Points[m_Triangles[3 * i + 1]] - m_Points[m_Triangles[3 * i]], m_Points[m_Triangles[3 * i + 2]] - m_Points[m_Triangles[3 * i]]).magnitude;
            var at = new List<Vector3>();
            var ways = new List<Vector3>();
            var apart = new List<float>();
            for (var i = 0; i < 26000; i++)
            {
                var which = Array.BinarySearch(sums, Any(0f, sum));
                which = Mathf.Min(count - 1, which < 0 ? ~which : which);
                float u = Any(0f, 1f), v = Any(0f, 1f);
                if (u + v > 1f)
                    (u, v) = (1f - u, 1f - v);
                Vector3 a = m_Points[m_Triangles[3 * which]], b = m_Points[m_Triangles[3 * which + 1]], c = m_Points[m_Triangles[3 * which + 2]];
                var p = a + u * (b - a) + v * (c - a);
                var normal = m_Normals[m_Triangles[3 * which]];
                var own = Apart(p, normal);
                if (!Grows(p) || !IsFree(p, own))
                    continue;
                at.Add(p);
                ways.Add(normal);
                apart.Add(own);
            }
            var moves = new Vector3[at.Count];
            for (var round = 0; round < 5; round++)
            {
                for (var i = 0; i < moves.Length; i++)
                {
                    var move = Vector3.zero;
                    for (var j = 0; j < moves.Length; j++)
                    {
                        var far = at[i] - at[j];
                        var wants = 1.18f * apart[i];
                        if (Mathf.Abs(far.x) > wants || Mathf.Abs(far.y) > wants || i == j || far.sqrMagnitude > wants * wants || far.sqrMagnitude < 1e-12f)
                            continue;
                        move += (wants / far.magnitude - 1f) * far;
                    }
                    moves[i] = Vector3.ClampMagnitude(0.28f * move, 0.35f * apart[i]);
                }
                for (var i = 0; i < moves.Length; i++)
                {
                    var p = at[i] + moves[i];
                    p -= flesh.Off(p) * ways[i];
                    if (!Grows(p))
                        continue;
                    at[i] = p;
                    ways[i] = flesh.Way(p);
                }
            }
            var offs = new float[flesh.Count];
            var bones = new float[k_Bones];
            for (var i = 0; i < moves.Length; i++)
                Small(flesh, at[i], ways[i], apart[i], offs, bones);
            Feathers = moves.Length;

            bool IsFree(Vector3 p, float own)
            {
                for (var j = 0; j < at.Count; j++)
                {
                    var far = p - at[j];
                    if (Mathf.Abs(far.x) < own && Mathf.Abs(far.y) < own && far.sqrMagnitude < own * own)
                        return false;
                }
                return true;
            }

            // Not on the face, nor under the beak, nor inside the tail.
            static bool Grows(Vector3 p) => Face(p) < 0.35f && !(p.z > 0.049f && p.y is > 0.186f and < 0.2185f) && Vector3.Dot(p - Rest[(int)Bone.Body], Along) > -0.074f;
        }

        static readonly float[] k_SmallAlong = { 0f, 0.3f, 0.6f, 0.82f, 0.94f, 1f };
        static readonly float[] k_SmallWide = { 0.5f, 0.92f, 1f, 0.84f, 0.52f, 0.14f };
        static readonly float[] k_TinyAlong = { 0f, 0.45f, 0.82f, 1f };
        static readonly float[] k_TinyWide = { 0.55f, 1f, 0.82f, 0.18f };

        // One of them: it follows the skin, its root just under it and its tip a little over it, so the next one's root is under this one's tip.
        void Small(Flesh flesh, Vector3 root, Vector3 normal, float apart, float[] offs, float[] bones)
        {
            var (color, edge) = Plumage(root, normal);
            var isTiny = apart < 0.0045f;
            var along = isTiny ? k_TinyAlong : k_SmallAlong;
            var wide = isTiny ? k_TinyWide : k_SmallWide;
            var comb = Comb(root, normal);
            var from = root - Rest[(int)Bone.Body];
            float back = Vector3.Dot(normal, Back), where = Vector3.Dot(from, Along);
            var leg = OnLeg(root);
            var behind = Step(-0.045f, -0.02f, where) * Step(0.036f, 0.02f, where) * (1f - leg);
            // Those over the shoulders are long: they cover where the wing begins.
            var shoulder = Step(0.7f, 0.84f, back) * behind;
            // Where a folded wing lies they're flat.
            var under = Step(-0.3f, -0.1f, back) * Step(0.84f, 0.7f, back) * behind;
            // And right before it they stand out a little, over its front edge.
            var flank = Step(0.029f, 0.037f, where) * Step(0.06f, 0.05f, where) * Step(-0.4f, -0.1f, back) * Step(0.95f, 0.8f, back);
            // Around the tail they're long too.
            var atTail = Step(-0.036f, -0.055f, where) * (1f - leg);
            float length = apart * (2.75f + 1.1f * shoulder + 1.0f * atTail + 0.9f * flank - 0.7f * leg) * Any(0.93f, 1.07f), half = apart * (0.8f + 0.1f * shoulder);
            comb = Quaternion.AngleAxis(Any(-6f, 6f), normal) * comb;
            var own = Any(0f, 1f);
            var lift = isTiny ? 0.0013f : Mathf.Lerp(Mathf.Lerp(0.0019f, 0.0008f, under), 0.0062f, Mathf.Max(shoulder, flank));
            var first = m_Points.Count;
            var around = Vector3.Cross(normal, comb);
            for (var row = 0; row < along.Length; row++)
                for (var column = -1; column <= 1; column++)
                {
                    float far = along[row], side = column * wide[row] * half;
                    var p = root + far * length * comb + side * around;
                    // Back onto the skin under it, but never down into a fold: a feather is stiff.
                    var way = normal;
                    for (var i = 0; i < 2; i++)
                    {
                        way = flesh.Way(p);
                        p -= Mathf.Clamp(flesh.Off(p), -0.006f, 0.0022f) * way;
                    }
                    flesh.At(p, offs, bones);
                    var weight = Flesh.Largest(bones);
                    p += (Mathf.Lerp(-0.0003f, lift, Mathf.Sqrt(far)) - (isTiny ? 0.0002f : 0.0004f) * Mathf.Abs(column) * (0.2f + far)) * way;
                    // Each is a little round, and its tip turns down.
                    var out_ = way + 0.34f * column * around + 0.22f * (far - 0.45f) * comb;
                    var near = Mathf.Max(Mathf.Abs(column), Step(0.55f, 1f, far));
                    Point(p, out_, new Color(color.r, color.g, color.b, edge), new Vector4(side, far * length, near, far), new Vector4(1f, 0f, own, far * length * 0.42f), weight);
                }
            Rows(first, along.Length);
        }

        // Rows of three points into a sheet.
        void Rows(int first, int rows)
        {
            for (var row = 1; row < rows; row++)
                for (var column = 0; column < 2; column++)
                {
                    int a = first + 3 * (row - 1) + column, b = a + 1, d = a + 3, c = d + 1;
                    Square(a, b, c, d);
                }
        }

        static readonly float[] k_LongAlong = { 0f, 0.14f, 0.35f, 0.6f, 0.8f, 0.91f, 0.97f, 1f };
        static readonly float[] k_LongWide = { 0.3f, 0.72f, 0.97f, 1f, 0.93f, 0.72f, 0.42f, 0.1f };

        // A flat feather of a wing or the tail. lean: how much wider the vane on its right is than the other. curve: how far its tip bends down, as a share of its length.
        void Flat(Vector3 root, Quaternion turn, float length, float half, float lean, float curve, Color color, float edge, in BoneWeight weight, bool isLong, bool isUnder = false)
        {
            var along = isLong ? k_LongAlong : k_TinyAlong;
            var wide = isLong ? k_LongWide : k_TinyWide;
            Vector3 way = turn * Vector3.forward, up = turn * Vector3.up, right = turn * Vector3.right;
            var first = m_Points.Count;
            var own = Any(0f, 1f);
            var out_ = isUnder ? -1f : 1f;
            for (var row = 0; row < along.Length; row++)
                for (var column = -1; column <= 1; column++)
                {
                    float far = along[row], side = column * wide[row] * half * (1f + column * lean);
                    var p = root + far * length * way + side * right - (curve * length * far * far + (isLong ? 0.0009f : 0.0005f) * Mathf.Abs(column)) * out_ * up;
                    var normal = out_ * up + 0.22f * column * right + 2f * curve * far * way;
                    var near = Mathf.Max(Mathf.Abs(column), Step(0.55f, 1f, far));
                    Point(p, normal, new Color(color.r, color.g, color.b, edge), new Vector4(side, far * length, near, far), new Vector4(1f, 0f, own, isLong ? 0f : 0.0022f * far), weight);
                }
            Rows(first, along.Length);
        }

        // ---- Its wings

        void MakeWing(int side)
        {
            var out_ = side == 0 ? -1f : 1f;
            (Vector3 at, Quaternion turn) Quill(int quill)
            {
                var made = Wing.Quill(Wing.Made, quill);
                return side == 0 ? Wing.Mirrored(made) : made;
            }

            for (var quill = 0; quill < Wing.k_Quills; quill++)
            {
                var (at, turn) = Quill(quill);
                var isHand = quill >= Wing.k_Arm + Wing.k_Forearm;
                var share = (quill - Wing.k_Arm - Wing.k_Forearm) / (Wing.k_Hand - 1f);
                var color = isHand ? Color.Lerp(k_Slate, k_Dark, Step(-0.1f, 0.35f, share)) : quill < Wing.k_Arm ? Color.Lerp(k_BackGray, k_Slate, 0.5f) : k_Slate;
                // The vane toward the wing's front edge is the narrow one.
                Flat(at, turn, Wing.Length(quill), isHand ? Mathf.Lerp(0.0098f, 0.0082f, share) : 0.0112f, out_ * (isHand ? 0.34f : 0.16f), isHand ? 0.045f : 0.07f, color, isHand ? 0.03f : 0.1f,
                    All(QuillBone(side, quill)), true);
            }
            // The rows that cover their roots, from the longest to those on the front edge: how far before the roots, how long, how wide, how high over them, and how many to each long feather.
            var rows = new (float ahead, float length, float half, float high, float each)[]
            {
                (0.002f, 0.036f, 0.0072f, 0.0016f, 1f), (0.0068f, 0.0235f, 0.0063f, 0.0025f, 0.86f), (0.0107f, 0.0175f, 0.0054f, 0.0031f, 0.74f), (0.0138f, 0.0135f, 0.0048f, 0.0034f, 0.66f),
                (0.0164f, 0.0112f, 0.0043f, 0.0032f, 0.6f), (0.0186f, 0.0095f, 0.0039f, 0.0023f, 0.54f),
            };
            for (var row = 0; row < rows.Length; row++)
                for (var at = -0.35f + 0.25f * (row % 2); at <= Wing.k_Quills - 0.8f; at += rows[row].each)
                    Covert(rows[row].ahead, rows[row].length, rows[row].half, rows[row].high, at, row / (rows.Length - 1f), false);
            // And two rows under it.
            for (var at = 0f; at <= Wing.k_Quills - 1f; at += 0.9f)
                Covert(0.004f, 0.034f, 0.0074f, -0.0024f, at, 0f, true);
            for (var at = 0.4f; at <= Wing.k_Quills - 1f; at += 0.72f)
                Covert(0.012f, 0.0205f, 0.0062f, -0.0032f, at, 0.6f, true);

            void Covert(float ahead, float length, float half, float high, float at, float forward, bool isUnder)
            {
                at = Mathf.Clamp(at + Any(-0.1f, 0.1f), 0f, Wing.k_Quills - 1.001f);
                var one = (int)at;
                var (oneAt, oneTurn) = Quill(one);
                var (otherAt, otherTurn) = Quill(one + 1);
                var root = Vector3.Lerp(oneAt, otherAt, at - one);
                var turn = Quaternion.Slerp(oneTurn, otherTurn, at - one);
                var (_, bone) = Wing.Root(one, 1f);
                // Before the bone the long ones come out of, which is not the way they point on the hand.
                var front = Quaternion.Euler(0f, -out_ * (bone + 90f), 0f) * (out_ * Vector3.right);
                var onHand = Step(Wing.k_Arm + Wing.k_Forearm - 1.5f, Wing.k_Quills - 1f, at);
                var onArm = Step(3.5f, 0f, at);
                root += ahead * Mathf.Lerp(Mathf.Lerp(1f, 0.42f, onHand), 0.8f, onArm) * front + high * Vector3.up;
                // On the hand the small ones point back more than the long ones do.
                turn = Quaternion.AngleAxis(out_ * 34f * onHand * (0.35f + 0.65f * forward), Vector3.up) * turn;
                turn = Quaternion.AngleAxis(Any(-4f, 4f), Vector3.up) * turn;
                length *= Mathf.Lerp(Mathf.Lerp(1f, 0.8f, onHand), 0.85f, onArm) * Any(0.95f, 1.05f);
                // Lying down over the next row.
                turn *= Quaternion.Euler(isUnder ? 0.8f : 1.5f, 0f, 0f);
                var color = isUnder ? Color.Lerp(k_Gray, k_Breast, 0.5f) : Color.Lerp(Color.Lerp(k_Slate, k_BackGray, 0.7f + 0.45f * forward), k_Slate, 0.5f * onHand);
                Flat(root, turn, length, half * Mathf.Lerp(1f, 0.85f, onHand), 0f, isUnder ? 0.01f : 0.03f, color, isUnder ? 0.15f : 0.26f + 0.14f * forward,
                    Two(QuillBone(side, one), QuillBone(side, one + 1), at - one), false, isUnder);
            }
        }

        // ---- Its tail

        void MakeTail()
        {
            var root = Rest[(int)Bone.Tail];
            var back = Quaternion.LookRotation(-Along, Back);
            for (var i = 0; i < 12; i++)
            {
                var at = (i - 5.5f) / 5.5f;
                var turn = back * Quaternion.Euler(0f, 8f * at, 0f) * Quaternion.Euler(0f, 0f, -24f * at);
                // The middle ones lie on top.
                var from = root + back * new Vector3(0.0062f * at, 0.0012f - 0.0032f * Mathf.Abs(at), 0f);
                Flat(from, turn, Mathf.Lerp(0.086f, 0.079f, at * at), 0.0094f, 0.2f * at, 0.05f, k_Red, 0.05f, Two((int)Bone.Tail, (int)(at < 0f ? Bone.TailLeft : Bone.TailRight), Mathf.Abs(at)), true);
            }
            // Short red ones over and under their roots.
            for (var row = 0; row < 2; row++)
                for (var i = 0; i < 7; i++)
                {
                    var at = (i - 3f + 0.5f * row) / 3.5f;
                    foreach (var isUnder in new[] { false, true })
                    {
                        var turn = back * Quaternion.Euler(0f, 9f * at, 0f) * Quaternion.Euler(0f, 0f, -24f * at) * Quaternion.Euler(isUnder ? -2f : 2f, 0f, 0f);
                        var from = root + back * new Vector3(0.0075f * at, isUnder ? -0.0055f - 0.001f * row : 0.0036f + 0.001f * row - 0.003f * Mathf.Abs(at), 0.006f - 0.009f * row);
                        Flat(from, turn, isUnder ? 0.036f : 0.03f, 0.0062f, 0f, 0.05f, isUnder ? k_Red : Color.Lerp(k_Red, k_Rump, 0.16f + 0.3f * row), 0.12f, Two((int)Bone.Body, (int)Bone.Tail, 0.7f), false, isUnder);
                    }
                }
        }

        // ---- Its beak

        // A smooth line through these, from 0 to 1.
        public static float Curve(float[] through, float at)
        {
            at = Mathf.Clamp01(at) * (through.Length - 1);
            var i = Mathf.Min((int)at, through.Length - 2);
            var t = at - i;
            float b = through[i], c = through[i + 1], a = i > 0 ? through[i - 1] : 2f * b - c, d = i + 2 < through.Length ? through[i + 2] : 2f * c - b;
            return b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a)));
        }

        static readonly float[] k_RidgeZ = { 0.0462f, 0.0562f, 0.0648f, 0.0716f, 0.0750f, 0.0746f, 0.0716f };
        static readonly float[] k_RidgeY = { 0.2172f, 0.2168f, 0.2140f, 0.2084f, 0.2006f, 0.1926f, 0.1856f };
        static readonly float[] k_EdgeZ = { 0.0462f, 0.0530f, 0.0596f, 0.0640f, 0.0682f, 0.0706f, 0.0713f };
        static readonly float[] k_EdgeY = { 0.1966f, 0.1962f, 0.1962f, 0.1958f, 0.1934f, 0.1898f, 0.1854f };
        static readonly float[] k_BeakWide = { 0.0102f, 0.0098f, 0.0086f, 0.0069f, 0.0048f, 0.0027f, 0.0003f };
        static readonly float[] k_JawLowZ = { 0.0462f, 0.0540f, 0.0602f, 0.0642f };
        static readonly float[] k_JawLowY = { 0.1832f, 0.1814f, 0.1838f, 0.1908f };
        static readonly float[] k_JawTopZ = { 0.0462f, 0.0540f, 0.0600f, 0.0644f };
        static readonly float[] k_JawTopY = { 0.1958f, 0.1956f, 0.1950f, 0.1932f };
        static readonly float[] k_JawWide = { 0.0090f, 0.0082f, 0.0064f, 0.0030f };

        void MakeBeak()
        {
            const int rows = 24, columns = 15;
            // The upper half: an arch from one edge over the ridge to the other, along a line that hooks down. Its root is bare pale skin with the nostrils in it.
            Half(t => new Vector3(0f, Curve(k_RidgeY, t), Curve(k_RidgeZ, t)), t => new Vector3(0f, Curve(k_EdgeY, t), Curve(k_EdgeZ, t)), t => Curve(k_BeakWide, t), All((int)Bone.Head), 1.35f,
                (t, a) => Color.Lerp(k_Cere, k_Beak, Step(0.19f, 0.25f, t + 0.05f * (1f - Mathf.Abs(Mathf.Sin(a))))), t => 0.0007f * (1f - Step(0.17f, 0.24f, t)));
            // The lower half is a scoop.
            Half(t => new Vector3(0f, Curve(k_JawLowY, t), Curve(k_JawLowZ, t)), t => new Vector3(0f, Curve(k_JawTopY, t), Curve(k_JawTopZ, t)), t => Curve(k_JawWide, t), All((int)Bone.Jaw), 1.2f,
                (_, _) => k_Beak, _ => 0f);
            for (var side = -1; side <= 1; side += 2)
                Spot(new Vector3(side * 0.0046f, 0.2153f, 0.0546f), new Vector3(side * 0.5f, 0.72f, 0.46f).normalized, 0.00125f);

            void Half(Func<float, Vector3> ridge, Func<float, Vector3> edge, Func<float, float> wide, BoneWeight weight, float round, Func<float, float, Color> color, Func<float, float> swell)
            {
                Vector3 On(float t, float a)
                {
                    var up = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 1f / round);
                    Vector3 top = ridge(t), low = edge(t);
                    var at = Vector3.LerpUnclamped(low, top, up);
                    at.x = wide(t) * Mathf.Sign(a) * Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 0.86f);
                    return at;
                }

                // The upper half's ridge is over its edge, the lower one's under it.
                var out_ = ridge(0.2f).y > edge(0.2f).y ? 1f : -1f;
                var first = m_Points.Count;
                for (var row = 0; row <= rows; row++)
                    for (var column = 0; column < columns; column++)
                    {
                        float t = (float)row / rows, a = (column / (columns - 1f) - 0.5f) * Mathf.PI * 0.996f;
                        var at = On(t, a);
                        // Across two short steps on it, made larger: what's as small as these two across each other counts as nothing.
                        var normal = (1e6f * out_ * Vector3.Cross(On(Mathf.Min(1f, t + 0.01f), a) - On(Mathf.Max(0f, t - 0.01f), a), On(t, Mathf.Min(1.56f, a + 0.03f)) - On(t, Mathf.Max(-1.56f, a - 0.03f)))).normalized;
                        var shade = color(t, a);
                        Point(at + swell(t) * normal, normal, shade, Vector4.zero, new Vector4(0f, Mathf.Lerp(0.95f, 0.12f, Step(0.2f, 0.5f, shade.g)), 0f, 0f), weight);
                    }
                for (var row = 0; row < rows; row++)
                    for (var column = 0; column + 1 < columns; column++)
                    {
                        var a = first + row * columns + column;
                        Square(a, a + 1, a + 1 + columns, a + columns);
                    }
                // What's seen when it opens: a dark inside.
                var inside = m_Points.Count;
                for (var row = 0; row <= rows; row++)
                    for (var column = -1; column <= 1; column++)
                    {
                        var t = (float)row / rows;
                        var low = edge(t);
                        var into = (ridge(t) - low).normalized;
                        Point(new Vector3(column * 0.96f * wide(t), low.y, low.z) + (column == 0 ? 0.002f : 0.0002f) * (1f - t) * into, -into, new Color(0.16f, 0.1f, 0.1f), Vector4.zero, Vector4.zero, weight);
                    }
                Rows(inside, rows + 1);
            }
        }

        // A round dark mark, lying on what's under it.
        void Spot(Vector3 at, Vector3 normal, float radius)
        {
            var turn = Quaternion.LookRotation(normal);
            var middle = Point(at + 0.0003f * normal, normal, new Color(0.13f, 0.12f, 0.12f), Vector4.zero, Vector4.zero, All((int)Bone.Head));
            for (var i = 0; i < 10; i++)
            {
                var around = 2f * Mathf.PI * i / 10f;
                Point(at + turn * new Vector3(radius * Mathf.Cos(around), 0.8f * radius * Mathf.Sin(around), 0.0001f), normal, new Color(0.3f, 0.29f, 0.29f), Vector4.zero, Vector4.zero, All((int)Bone.Head));
            }
            for (var i = 0; i < 10; i++)
                Triangle(middle, middle + 1 + i, middle + 1 + (i + 1) % 10);
        }

        // ---- Around its eyes

        public static Quaternion EyeTurn(int side) => Quaternion.Euler(-8f, side * k_EyesOut, 0f);

        // A ring of bare skin that the eyeball looks out of.
        void MakeEyeRings()
        {
            const int around = 28, across = 8;
            for (var side = -1; side <= 1; side += 2)
            {
                var middle = new Vector3(side * Eye.x, Eye.y, Eye.z);
                var turn = EyeTurn(side);
                var open = k_EyeOpen * Mathf.Deg2Rad;
                float ring = (k_EyeRadius + 0.0001f) * Mathf.Sin(open), ahead = (k_EyeRadius + 0.0001f) * Mathf.Cos(open);
                var first = m_Points.Count;
                for (var i = 0; i < around; i++)
                    for (var j = 0; j < across; j++)
                    {
                        float a = 2f * Mathf.PI * i / around, b = 2f * Mathf.PI * j / across;
                        var out_ = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        var normal = Mathf.Cos(b) * out_ + Mathf.Sin(b) * Vector3.forward;
                        // Dark along its inner edge.
                        var inner = Step(-0.35f, -0.85f, Mathf.Cos(b));
                        Point(middle + turn * ((ring + 0.0003f) * out_ + ahead * Vector3.forward + 0.00082f * normal), turn * normal, Color.Lerp(k_Face * 0.93f, new Color(0.2f, 0.19f, 0.19f), inner), Vector4.zero,
                            new Vector4(0f, 0.1f, 0f, 0f), All((int)Bone.Head));
                    }
                for (var i = 0; i < around; i++)
                    for (var j = 0; j < across; j++)
                        Square(first + i * across + j, first + (i + 1) % around * across + j, first + (i + 1) % around * across + (j + 1) % across, first + i * across + (j + 1) % across);
            }
        }

        // ---- Its feet

        // Two toes ahead and two back, as parrots have them.
        void MakeFoot(int side)
        {
            var bone = side < 0 ? Bone.LeftFoot : Bone.RightFoot;
            var foot = new Vector3(side * Foot.x, Foot.y, Foot.z);
            var ankle = Rest[(int)bone];
            // The leg, as thick at its joints as between them.
            var leg = new List<(Vector3, float)>();
            // Its heel is round, as it shows while it walks.
            for (var i = 6; i >= 1; i--)
                leg.Add((ankle + (0.003f + 0.0037f * Mathf.Sin(i * 15f * Mathf.Deg2Rad)) * Vector3.up, 0.0037f * Mathf.Max(0.02f, Mathf.Cos(i * 15f * Mathf.Deg2Rad))));
            for (var i = 0; i <= 8; i++)
            {
                var t = i / 8f;
                leg.Add((Vector3.Lerp(ankle + 0.003f * Vector3.up, foot + 0.0006f * Vector3.up, t), Mathf.Lerp(0.0036f, 0.0031f, t) + 0.0012f * Mathf.Pow(t, 5f)));
            }
            Tube(leg, k_FootGray, 2f, All((int)bone), false);
            Toe(14f, 0.0195f, 3, bone + 1, -1f);
            Toe(15f, 0.026f, 4, bone + 1, 1f);
            Toe(154f, 0.0135f, 2, bone + 2, -1f);
            Toe(157f, 0.0225f, 4, bone + 2, 1f);

            // turn: from straight ahead, in degrees. toward: 1 outward, -1 inward.
            void Toe(float turn, float length, int pads, Bone of, float toward)
            {
                var way = Quaternion.Euler(0f, side * toward * turn, 0f) * Vector3.forward;
                var line = new List<(Vector3, float)>();
                const int parts = 14;
                for (var i = 0; i <= parts; i++)
                {
                    var t = (float)i / parts;
                    // A pad under each joint.
                    var radius = Mathf.Lerp(0.0033f, 0.0023f, t) * (1f + 0.13f * Mathf.Cos(2f * Mathf.PI * (t * pads + 0.5f)));
                    var at = new Vector3(foot.x, 0f, foot.z) + (0.001f + length * t) * way;
                    at.y = radius + 0.0002f + 0.0016f * Mathf.Exp(-9f * t);
                    line.Add((at, radius));
                }
                Tube(line, k_FootGray, 2f, All((int)of), true);
                var claw = new List<(Vector3, float)>();
                var tip = line[^1].Item1;
                for (var i = 0; i <= 8; i++)
                {
                    var t = i / 8f;
                    claw.Add((tip + 0.0078f * t * way + (0.0021f * Mathf.Sin(t * 2.5f) - 0.0031f * t * t) * Vector3.up, Mathf.Lerp(0.0016f, 0.00012f, t)));
                }
                Tube(claw, k_Beak, 0f, All((int)of), true);
            }
        }

        // A round bar along a line of middles with a radius each.
        void Tube(List<(Vector3 at, float radius)> line, Color color, float kind, in BoneWeight weight, bool isClosed)
        {
            const int around = 9;
            var first = m_Points.Count;
            var far = 0f;
            for (var i = 0; i < line.Count; i++)
            {
                var way = (line[Mathf.Min(i + 1, line.Count - 1)].at - line[Mathf.Max(i - 1, 0)].at).normalized;
                var turn = Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.8f ? Vector3.forward : Vector3.up);
                if (i > 0)
                    far += (line[i].at - line[i - 1].at).magnitude;
                for (var j = 0; j < around; j++)
                {
                    var a = 2f * Mathf.PI * j / around;
                    var normal = turn * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    Point(line[i].at + line[i].radius * normal, normal, color, new Vector4(0f, far, 0f, 0f), new Vector4(kind, kind > 0f ? 0.18f : 0.8f, 0f, 0f), weight);
                }
            }
            for (var i = 1; i < line.Count; i++)
                for (var j = 0; j < around; j++)
                {
                    int a = first + (i - 1) * around, b = first + i * around;
                    Square(a + j, a + (j + 1) % around, b + (j + 1) % around, b + j);
                }
            if (!isClosed)
                return;
            var end = (line[^1].at - line[^2].at).normalized;
            var tip = Point(line[^1].at + 0.8f * line[^1].radius * end, end, color, new Vector4(0f, far, 0f, 0f), new Vector4(kind, kind > 0f ? 0.18f : 0.8f, 0f, 0f), weight);
            for (var j = 0; j < around; j++)
                Triangle(tip, first + (line.Count - 1) * around + j, first + (line.Count - 1) * around + (j + 1) % around);
        }

        // ---- Its eyes

        // Pale straw yellow with a gray ring around a round pupil, which reaches this far.
        static Color32[] MakeIris(float pupil)
        {
            const int size = 128;
            // What the lids leave open of it, in the picture.
            var open = Mathf.Sin(k_EyeOpen * Mathf.Deg2Rad);
            var pixels = new Color32[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                float x = (i % size + 0.5f) / size * 2f - 1f, y = (i / size + 0.5f) / size * 2f - 1f;
                var far = Mathf.Sqrt(x * x + y * y);
                var fibre = 0.5f + 0.5f * Mathf.Sin(Mathf.Atan2(y, x) * 52f + 3f * Mathf.Sin(far * 23f));
                var color = Color.Lerp(new Color(0.72f, 0.69f, 0.55f), new Color(0.91f, 0.86f, 0.60f), Mathf.SmoothStep(0f, 1f, (far - pupil - 0.02f) / 0.14f)) * (0.92f + 0.08f * fibre);
                // In the shade of the brow above, and a dark line around it.
                color *= Mathf.Lerp(1f, 0.66f, Mathf.SmoothStep(0f, 1f, (y - 0.12f) / 0.45f));
                color = Color.Lerp(color, new Color(0.16f, 0.15f, 0.14f), Mathf.SmoothStep(0f, 1f, (far - open + 0.05f) / 0.06f));
                color = Color.Lerp(new Color(0.012f, 0.012f, 0.016f), color, Mathf.SmoothStep(0f, 1f, (far - pupil + 0.012f) / 0.024f));
                // The light of a window in it, which makes it look alive.
                color = Color.Lerp(color, Color.white, Mathf.SmoothStep(0f, 1f, (0.07f - new Vector2(x + 0.13f, y - 0.19f).magnitude) / 0.03f));
                color.a = 1f;
                pixels[i] = color;
            }
            return pixels;
        }

        // ---- For the main thread

        public Mesh ToMesh()
        {
            var mesh = new Mesh { name = "Thistle", indexFormat = m_Points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(m_Points);
            mesh.SetNormals(m_Normals);
            mesh.SetColors(m_Colors);
            mesh.SetUVs(0, m_Places);
            mesh.SetUVs(1, m_Kinds);
            mesh.boneWeights = m_Weights.ToArray();
            var poses = new Matrix4x4[k_Bones];
            for (var i = 0; i < poses.Length; i++)
                poses[i] = Matrix4x4.TRS(Rest[i], MadeTurn(i), Vector3.one).inverse;
            mesh.bindposes = poses;
            mesh.SetTriangles(m_Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // How a bone is turned as it's made: only the wings' feathers have a way of their own.
        public static Quaternion MadeTurn(int bone)
        {
            if (bone < (int)Bone.Quills)
                return Quaternion.identity;
            var which = bone - (int)Bone.Quills;
            var quill = Wing.Quill(Wing.Made, which % Wing.k_Quills);
            return which < Wing.k_Quills ? Wing.Mirrored(quill).turn : quill.turn;
        }
    }
}
