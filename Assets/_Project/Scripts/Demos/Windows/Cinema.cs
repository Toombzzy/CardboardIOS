using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Demos
{
    // A cinema at its real size around a video's window (DemoManager.ShowTheatre), as YouTube's own (eyes.txt): rows of chairs down to the screen and up behind, and the user's
    // sofa in the middle of its row. The window is its screen. It's a closed hall, so it covers the room and the camera's picture without turning either off.
    //   In meters from the eyes as it opens, forward being the way to the screen.
    public class Cinema : MonoBehaviour
    {
        // Half the screen's width, how far it is from the first row, and from row to row.
        public const float k_HalfWidth = 6.9f;
        const float k_Front = 5.2f;
        const float k_Row = 1.15f;
        // Rows in front of the user's.
        public const int k_FewestRows = 2;
        public const int k_MostRows = 10;
        public const int k_Rows = 4;
        const int k_AllRows = 11;
        const float k_First = 2.1f;
        const float k_EyeUp = 1.15f;
        const float k_Chair = 0.6f;
        const float k_Aisle = 4.2f;
        const float k_AisleWide = 1.1f;

        static readonly Color k_Navy = new(0.012f, 0.032f, 0.115f);
        static readonly Color k_Sofa = new(0.016f, 0.045f, 0.15f);
        static readonly Color k_Dark = new(0.006f, 0.009f, 0.02f);
        static readonly Color k_Wall = new(0.010f, 0.020f, 0.062f);
        // The screen's light, as of a picture that's neither bright nor dark, and with it paused, when the house lights would come up.
        static readonly Color k_Playing = new(0.24f, 0.26f, 0.32f);
        static readonly Color k_Paused = new(0.5f, 0.45f, 0.4f);

        static readonly int s_Screen = Shader.PropertyToID("_Screen");
        static readonly int s_Light = Shader.PropertyToID("_Light");
        static readonly int s_Eye = Shader.PropertyToID("_Eye");

        readonly List<Mesh> m_Meshes = new();
        Material m_Material;
        Transform m_Head;
        Color m_Shown = k_Playing;
        float m_Slope;

        public bool IsPlaying { get; set; } = true;

        public static float Far(int rows) => k_Front + k_Row * Mathf.Clamp(rows, k_FewestRows, k_MostRows);

        // screen: from the eyes, its lower edge with the bar under it. Null without its shader.
        public static Cinema Open(Pose eyes, Rect screen, float far, int rows, Transform head)
        {
            var shader = Resources.Load<Shader>("Cinema");
            if (shader == null)
            {
                Debug.LogError("[Demos] The cinema's shader is missing");
                return null;
            }
            var hall = new GameObject("Cinema").AddComponent<Cinema>();
            hall.transform.SetPositionAndRotation(eyes.position, eyes.rotation);
            hall.m_Head = head;
            hall.m_Material = new Material(shader) { name = "Cinema" };
            hall.Build(screen, far, rows);
            hall.m_Material.SetVector(s_Screen, new Vector4(screen.width / 2f, screen.height / 2f, far, screen.center.y));
            hall.LateUpdate();
            return hall;
        }

        void LateUpdate()
        {
            m_Shown = Color.Lerp(m_Shown, IsPlaying ? k_Playing : k_Paused, 1f - Mathf.Exp(-2f * Time.unscaledDeltaTime));
            m_Material.SetVector(s_Light, new Vector4(m_Shown.r, m_Shown.g, m_Shown.b, m_Slope));
            if (m_Head != null)
                m_Material.SetVector(s_Eye, transform.InverseTransformPoint(m_Head.position));
        }

        void OnDestroy()
        {
            foreach (var mesh in m_Meshes)
                Release(mesh);
            Release(m_Material);
        }

        static void Release(UnityEngine.Object made)
        {
            if (Application.isPlaying)
                Destroy(made);
            else
                DestroyImmediate(made);
        }

        void Add(string name, Shape shape)
        {
            var mesh = shape.ToMesh(name);
            m_Meshes.Add(mesh);
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = part.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = m_Material;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.lightProbeUsage = LightProbeUsage.Off;
            drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // A mesh as it's made. Public, for testing.
        public sealed class Shape
        {
            static readonly float[] k_Plain = { 0f, 1f };
            static readonly float[] k_Fine = { 0f, 0.3f, 0.65f, 1f };

            readonly List<Vector3> m_Points = new();
            readonly List<Vector3> m_Normals = new();
            readonly List<Color> m_Tints = new();
            readonly List<Vector2> m_Kinds = new();
            readonly List<int> m_Order = new();

            public int Triangles => m_Order.Count / 3;
            public IReadOnlyList<Vector3> Points => m_Points;

            void Vertex(Vector3 at, Vector3 normal, Color tint, int kind)
            {
                m_Points.Add(at);
                m_Normals.Add(normal);
                m_Tints.Add(tint);
                m_Kinds.Add(new Vector2(kind, 0f));
            }

            void Face(int a, int b, int c, int d)
            {
                m_Order.Add(a); m_Order.Add(b); m_Order.Add(c);
                m_Order.Add(a); m_Order.Add(c); m_Order.Add(d);
            }

            // Its corners clockwise as seen from the side it faces.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, int kind)
            {
                var normal = Vector3.Cross(b - a, d - a).normalized;
                var first = m_Points.Count;
                Vertex(a, normal, tint, kind);
                Vertex(b, normal, tint, kind);
                Vertex(c, normal, tint, kind);
                Vertex(d, normal, tint, kind);
                Face(first, first + 1, first + 2, first + 3);
            }

            // A cushion: a box with round edges, of this radius, darker toward its foot. fine is for those seen from close by.
            public void Pad(Vector3 middle, Vector3 half, float radius, Color tint, bool fine = false, float foot = 1f, int kind = 0)
            {
                var ends = fine ? k_Fine : k_Plain;
                var count = 2 * ends.Length;
                var inside = half - Vector3.one * radius;
                for (var axis = 0; axis < 3; axis++)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    for (var way = -1; way <= 1; way += 2)
                    {
                        var first = m_Points.Count;
                        for (var i = 0; i < count; i++)
                        for (var j = 0; j < count; j++)
                        {
                            var at = Vector3.zero;
                            at[axis] = way * half[axis];
                            at[u] = Step(i, half[u]);
                            at[v] = Step(j, half[v]);
                            var core = Vector3.Max(-inside, Vector3.Min(inside, at));
                            var normal = (at - core).normalized;
                            var shade = Mathf.Lerp(foot, 1f, (at.y / half.y + 1f) / 2f);
                            Vertex(middle + core + normal * radius, normal, tint * shade, kind);
                        }
                        for (var i = 0; i + 1 < count; i++)
                        for (var j = 0; j + 1 < count; j++)
                            Face(first + i * count + j, first + (i + 1) * count + j, first + (i + 1) * count + j + 1, first + i * count + j + 1);
                    }
                }

                float Step(int i, float of) => i < ends.Length ? -of + radius * ends[i] : of - radius + radius * ends[i - ends.Length];
            }

            // Another shape in this one, moved.
            public void Put(Shape other, Vector3 to)
            {
                var first = m_Points.Count;
                foreach (var point in other.m_Points)
                    m_Points.Add(point + to);
                m_Normals.AddRange(other.m_Normals);
                m_Tints.AddRange(other.m_Tints);
                m_Kinds.AddRange(other.m_Kinds);
                foreach (var corner in other.m_Order)
                    m_Order.Add(first + corner);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = m_Points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(m_Points);
                mesh.SetNormals(m_Normals);
                mesh.SetColors(m_Tints);
                mesh.SetUVs(0, m_Kinds);
                mesh.SetTriangles(m_Order, 0);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        // One chair, from the floor in the middle of its place, facing the screen. Public, for testing.
        public static Shape ChairShape()
        {
            var shape = new Shape();
            var arm = k_Dark * 1.6f;
            shape.Pad(new Vector3(0f, 0.72f, -0.21f), new Vector3(0.245f, 0.33f, 0.065f), 0.06f, k_Navy, false, 0.35f);
            shape.Pad(new Vector3(0f, 0.96f, -0.185f), new Vector3(0.20f, 0.085f, 0.05f), 0.045f, k_Navy * 1.35f);
            shape.Pad(new Vector3(0f, 0.42f, 0.04f), new Vector3(0.235f, 0.075f, 0.24f), 0.06f, k_Navy, false, 0.4f);
            shape.Pad(new Vector3(-0.3f, 0.55f, 0.02f), new Vector3(0.035f, 0.04f, 0.24f), 0.03f, arm);
            shape.Pad(new Vector3(-0.3f, 0.27f, -0.02f), new Vector3(0.025f, 0.27f, 0.17f), 0.02f, arm, false, 0.3f);
            return shape;
        }

        // The user's: wide and deep, with a stool for the feet. From the eyes, which are over its seat.
        static Shape SofaShape()
        {
            var shape = new Shape();
            const float floor = -k_EyeUp;
            shape.Pad(new Vector3(0f, floor + 0.20f, 0.14f), new Vector3(0.92f, 0.17f, 0.50f), 0.05f, k_Sofa * 0.6f, true, 0.3f);
            foreach (var x in new[] { -0.455f, 0.455f })
            {
                shape.Pad(new Vector3(x, floor + 0.43f, 0.18f), new Vector3(0.445f, 0.09f, 0.47f), 0.075f, k_Sofa, true, 0.7f);
                shape.Pad(new Vector3(x, floor + 0.80f, -0.33f), new Vector3(0.44f, 0.33f, 0.11f), 0.10f, k_Sofa, true, 0.6f);
            }
            foreach (var x in new[] { -1.05f, 1.05f })
                shape.Pad(new Vector3(x, floor + 0.33f, 0.10f), new Vector3(0.14f, 0.32f, 0.56f), 0.10f, k_Sofa * 0.85f, true, 0.35f);
            shape.Pad(new Vector3(-0.70f, floor + 0.68f, -0.10f), new Vector3(0.20f, 0.17f, 0.07f), 0.065f, new Color(0.05f, 0.10f, 0.24f), true, 0.8f);
            shape.Pad(new Vector3(0f, floor + 0.20f, 1.02f), new Vector3(0.62f, 0.19f, 0.24f), 0.08f, k_Sofa * 0.85f, true, 0.35f);
            return shape;
        }

        // Where the rows are, the first one first. Public, for testing.
        public static List<float> Rows(int rows)
        {
            var places = new List<float>();
            for (var i = rows - 1; i >= 0; i--)
                places.Add(k_First + k_Row * i);
            places.Add(0f);
            for (var i = 0; i < Mathf.Max(3, k_AllRows - rows); i++)
                places.Add(-1.35f - k_Row * i);
            return places;
        }

        // How much lower the floor gets for each meter toward the screen: enough to see all of it over the rows. Public, for testing.
        public static float Slope(Rect screen, float far) => Mathf.Max(0.12f, -screen.yMin / far);
        public static float FloorAt(float z, float slope) => -k_EyeUp - slope * z;

        void Build(Rect screen, float far, int rows)
        {
            var shape = new Shape();
            float w = screen.width / 2f, slope = m_Slope = Slope(screen, far);
            float across = Mathf.Max(8f, w + 2.4f), high = Mathf.Max(screen.yMax + 1.7f, 4.5f), front = far + 0.5f;
            var places = Rows(rows);
            var back = places[^1] - 2.2f;
            // Each row's own step, with its face to the front and small lights where the aisles climb it.
            float from = places[0] + 0.75f, y = FloorAt(places[0], slope);
            var low = Mathf.Min(y - 0.3f, screen.yMin - 0.35f);
            var carpet = new Color(0.010f, 0.015f, 0.038f);
            Quad(-across, low, from, across, low, from, across, low, front, -across, low, front, k_Dark, 6);
            var last = low;
            for (var i = 0; i < places.Count; i++)
            {
                var to = i + 1 < places.Count ? (places[i] + places[i + 1]) / 2f + 0.12f : back;
                y = FloorAt(places[i], slope);
                Quad(-across, last, from, across, last, from, across, y, from, -across, y, from, k_Dark, 0);
                Quad(-across, y, to, across, y, to, across, y, from, -across, y, from, carpet, 6);
                foreach (var x in new[] { -1f, 1f })
                {
                    float a = x * (k_Aisle + k_AisleWide / 2f), t = y - 0.035f, at = from + 0.012f;
                    Quad(a - 0.38f, t - 0.022f, at, a + 0.38f, t - 0.022f, at, a + 0.38f, t, at, a - 0.38f, t, at, new Color(0.30f, 0.19f, 0.08f), 2);
                }
                last = y;
                from = to;
            }
            // Sides, ceiling, front and back, seen from inside.
            Quad(-across, low, back, -across, low, front, -across, high, front, -across, high, back, k_Wall, 1);
            Quad(across, low, front, across, low, back, across, high, back, across, high, front, k_Wall, 1);
            Quad(-across, high, front, across, high, front, across, high, back, -across, high, back, new Color(0.006f, 0.008f, 0.016f), 5);
            Quad(-across, low, front, across, low, front, across, high, front, -across, high, front, k_Dark, 0);
            Quad(across, low, back, -across, low, back, -across, high, back, across, high, back, k_Wall, 0);
            for (var z = back + 1f; z < front - 1f; z += 3.2f)
            {
                // Level with the light the shader has there.
                var lamp = Mathf.Round((z - 0.8f) / 3.2f) * 3.2f + 0.8f;
                foreach (var x in new[] { -1f, 1f })
                    shape.Pad(new Vector3(x * (across - 0.05f), 1.35f - slope * lamp, lamp), new Vector3(0.05f, 0.10f, 0.055f), 0.02f, new Color(0.05f, 0.10f, 0.26f), false, 1f, 2);
            }
            // The screen's black surface behind the window, and its frame.
            Quad(-w - 0.35f, screen.yMin - 0.35f, far + 0.06f, w + 0.35f, screen.yMin - 0.35f, far + 0.06f, w + 0.35f, screen.yMax + 0.35f, far + 0.06f,
                -w - 0.35f, screen.yMax + 0.35f, far + 0.06f, new Color(0.0008f, 0.0008f, 0.001f), 0);
            // Drapes from the screen to the walls.
            const int folds = 72;
            foreach (var side in new[] { -1f, 1f })
            {
                for (var i = 0; i < folds; i++)
                {
                    Vector2 a = Fold(i), b = Fold(i + 1);
                    var tint = new Color(0.012f, 0.036f, 0.15f) * (0.45f + 0.55f * (Mathf.Sin((i + 0.5f) / folds * 58f) + 1f) / 2f);
                    var (l, r) = side > 0f ? (a, b) : (b, a);
                    Quad(l.x, low, l.y, r.x, low, r.y, r.x, high, r.y, l.x, high, l.y, tint, 0);
                }

                Vector2 Fold(int i)
                {
                    var t = i / (float)folds;
                    return new Vector2(side * Mathf.Lerp(w + 0.25f, across, t), far + 0.25f - 0.13f * Mathf.Sin(t * 58f) - 0.05f * Mathf.Sin(t * 23f + 1f));
                }
            }
            // The projector's box, high on the back wall, its window and the lens in it.
            float up = Mathf.Min(high - 0.75f, FloorAt(places[^1], slope) + 2.35f), face = back + 0.9f;
            shape.Pad(new Vector3(0f, up, back + 0.4f), new Vector3(1.7f, 0.62f, 0.5f), 0.05f, new Color(0.016f, 0.024f, 0.055f), false, 0.5f);
            Quad(0.85f, up - 0.27f, face + 0.012f, -0.85f, up - 0.27f, face + 0.012f, -0.85f, up + 0.27f, face + 0.012f, 0.85f, up + 0.27f, face + 0.012f, new Color(0.020f, 0.030f, 0.060f), 2);
            Quad(0.085f, up - 0.085f, face + 0.09f, -0.085f, up - 0.085f, face + 0.09f, -0.085f, up + 0.085f, face + 0.09f, 0.085f, up + 0.085f, face + 0.09f, Color.white, 3);
            Add("Hall", shape);
            Add("Sofa", SofaShape());
            // A mesh for each row, so those behind the user cost nothing: none where the sofa or the aisles are.
            var chair = ChairShape();
            foreach (var z in places)
            {
                var row = new Shape();
                for (var x = k_Chair / 2f; x < across - 0.4f; x += k_Chair)
                {
                    if (z == 0f && x < 1.5f || x > k_Aisle && x < k_Aisle + k_AisleWide)
                        continue;
                    row.Put(chair, new Vector3(x, FloorAt(z, slope), z));
                    row.Put(chair, new Vector3(-x, FloorAt(z, slope), z));
                }
                Add("Row", row);
            }

            void Quad(float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz, float dx, float dy, float dz, Color tint, int kind) =>
                // The other way around, as seen from inside.
                shape.Quad(new Vector3(ax, ay, az), new Vector3(dx, dy, dz), new Vector3(cx, cy, cz), new Vector3(bx, by, bz), tint, kind);
        }
    }
}
