using System;
using System.Collections.Generic;
using CardboardXR.Stereo;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CardboardXR.Demos.Pets
{
    // What a pet's shadow falls on. AR's own surfaces show shadows, but a sofa is hardly ever one of them: this is a patch of the surface under the animal, as physics
    // knows it, which draws nothing but the shadow (CardboardXR/ShadowCatcher). It follows along in steps of a cell, and only looks at a few cells in a frame.
    public sealed class PetShadow : IDisposable
    {
        const float k_Cell = 0.1f;
        const int k_Across = 15;
        // A larger step between two corners is an edge: nothing is drawn across it.
        const float k_Step = 0.07f;
        const int k_Looks = 14;
        // AR keeps finding more, and corrects itself.
        const float k_AgainSeconds = 5f;
        const float k_Above = 0.003f;

        struct Height
        {
            public float At;
            public float Known;
            public bool Any;
        }

        readonly Dictionary<Vector2Int, Height> m_Heights = new();
        readonly List<Vector3> m_Points = new();
        readonly List<Vector2> m_Fades = new();
        readonly List<int> m_Triangles = new();
        readonly GameObject m_Object;
        readonly MeshRenderer m_Renderer;
        readonly Mesh m_Mesh;
        readonly Material m_Material;
        Vector2Int m_Corner;
        float m_Level = float.NaN;

        public Mesh Mesh => m_Mesh;

        public PetShadow(Transform parent, Shader catcher)
        {
            m_Object = new GameObject("Shadow Patch", typeof(MeshFilter)) { layer = RoomSurfaces.k_RoomLayer };
            m_Object.transform.SetParent(parent, false);
            m_Mesh = new Mesh { name = "Shadow Patch" };
            m_Mesh.MarkDynamic();
            m_Object.GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = m_Object.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = m_Material = new Material(catcher) { name = "Pet Shadow" };
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // at: where the animal is. ground: how high the surface under it is. light: the way the light goes.
        public void Update(Vector3 at, float ground, Vector3 light, float time, Transform own)
        {
            m_Renderer.enabled = VisionSettings.ThingShadows.On;
            if (!m_Renderer.enabled)
                return;
            // Up on something, or down again.
            if (!(Mathf.Abs(ground - m_Level) < 0.12f))
            {
                m_Heights.Clear();
                m_Level = ground;
            }
            // A shadow falls away from the light, farther the higher what casts it is.
            if (light.y < -0.2f)
                at += (at.y - ground + 0.12f) / -light.y * new Vector3(light.x, 0f, light.z);
            var corner = new Vector2Int(Mathf.RoundToInt(at.x / k_Cell) - k_Across / 2, Mathf.RoundToInt(at.z / k_Cell) - k_Across / 2);
            var changed = corner != m_Corner;
            m_Corner = corner;
            // What isn't known yet first, from the middle out.
            var looks = k_Looks;
            for (var old = 0; old < 2 && looks > 0; old++)
                for (var ring = 0; ring <= k_Across / 2 && looks > 0; ring++)
                    for (var x = -ring; x <= ring && looks > 0; x++)
                        for (var z = -ring; z <= ring && looks > 0; z += Mathf.Abs(x) == ring ? 1 : 2 * ring)
                        {
                            var cell = corner + new Vector2Int(k_Across / 2 + x, k_Across / 2 + z);
                            var known = m_Heights.TryGetValue(cell, out var height);
                            if (old == 0 ? known : time - height.Known < k_AgainSeconds)
                                continue;
                            looks--;
                            var any = RoomSurfaces.TryHit(new Vector3(cell.x * k_Cell, ground + 0.22f, cell.y * k_Cell), Vector3.down, 1.6f, out var hit, own) && hit.normal.y > 0.5f;
                            changed |= !known || any != height.Any || Mathf.Abs(hit.point.y - height.At) > 0.004f;
                            m_Heights[cell] = new Height { Any = any, At = any ? hit.point.y : 0f, Known = time };
                        }
            if (changed)
                Draw(corner);
            // Right before AR's own surface at this height, so that no shadow is drawn twice.
            m_Renderer.sortingOrder = SurfaceMesh.SortingOrder(ground + 0.03f);
            if (m_Heights.Count > 2000)
                m_Heights.Clear();
        }

        void Draw(Vector2Int corner)
        {
            m_Points.Clear();
            m_Fades.Clear();
            m_Triangles.Clear();
            for (var x = 0; x < k_Across; x++)
                for (var z = 0; z < k_Across; z++)
                {
                    var cell = corner + new Vector2Int(x, z);
                    m_Heights.TryGetValue(cell, out var height);
                    m_Points.Add(new Vector3(cell.x * k_Cell, height.At + k_Above, cell.y * k_Cell));
                    var isEdge = x == 0 || z == 0 || x == k_Across - 1 || z == k_Across - 1;
                    m_Fades.Add(new Vector2(isEdge ? 0f : 1f, 0f));
                    if (x == 0 || z == 0 || !height.Any)
                        continue;
                    int d = m_Points.Count - 1, c = d - 1, b = d - k_Across, a = b - 1;
                    if (Fits(corner + new Vector2Int(x - 1, z - 1), height.At) && Fits(corner + new Vector2Int(x - 1, z), height.At) && Fits(corner + new Vector2Int(x, z - 1), height.At))
                        Square(a, b, c, d);
                }
            m_Mesh.Clear();
            m_Mesh.SetVertices(m_Points);
            m_Mesh.SetUVs(1, m_Fades);
            m_Mesh.SetTriangles(m_Triangles, 0);
            m_Mesh.RecalculateBounds();

            void Square(int a, int b, int c, int d)
            {
                m_Triangles.Add(a);
                m_Triangles.Add(b);
                m_Triangles.Add(c);
                m_Triangles.Add(b);
                m_Triangles.Add(d);
                m_Triangles.Add(c);
            }

            bool Fits(Vector2Int cell, float at) => m_Heights.TryGetValue(cell, out var other) && other.Any && Mathf.Abs(other.At - at) < k_Step;
        }

        public void Show(bool on)
        {
            if (m_Object != null)
                m_Object.SetActive(on);
        }

        public void Dispose()
        {
            foreach (var made in new Object[] { m_Mesh, m_Material, m_Object })
                PetParts.Free(made);
        }
    }
}
