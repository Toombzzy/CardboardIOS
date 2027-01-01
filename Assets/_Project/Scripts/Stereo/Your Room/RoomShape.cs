using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // A scanned room's shape made quick to compare with what the depth sensor sees (RoomMatch): for any place in it, the
    // nearest point of its surfaces and which way they face there. In the room's own axes. Making one takes a while, so do it off the main
    // thread; reading it is safe from any.
    public sealed class RoomShape
    {
        const float k_Cell = 0.1f;
        // How far from a surface it's still known, in cells.
        const int k_Reach = 3;
        const float k_Unknown = k_Cell * (k_Reach + 0.5f);
        // A scan through a window or a door can have stray points far off, which would only make this big.
        const float k_MostAcross = 14f;

        readonly Vector3[] m_Points;
        readonly Vector3[] m_Normals;
        readonly Vector3 m_Corner;
        readonly int m_X, m_Y, m_Z;
        // The nearest point to each cell, or -1, and how near it is: 1 on it, and 0 from k_Cell * (k_Reach + 0.5) away.
        readonly int[] m_Nearest;
        readonly float[] m_Near;

        public string Id { get; }
        public float Floor { get; }
        public Vector3 Min { get; }
        public Vector3 Max { get; }

        public RoomShape(string id, RoomMesh mesh)
        {
            Id = id;
            m_Points = mesh.Points;
            m_Normals = NormalsOf(mesh);
            Floor = mesh.FloorHeight();
            Min = Vector3.positiveInfinity;
            Max = Vector3.negativeInfinity;
            var middle = Median(m_Points);
            var half = Vector3.one * (k_MostAcross / 2f);
            foreach (var p in m_Points)
            {
                var inside = Vector3.Max(middle - half, Vector3.Min(middle + half, p));
                Min = Vector3.Min(Min, inside);
                Max = Vector3.Max(Max, inside);
            }
            if (m_Points.Length == 0)
                Min = Max = Vector3.zero;
            m_Corner = Min - Vector3.one * (k_Cell * k_Reach);
            var size = Max - Min;
            m_X = Mathf.CeilToInt(size.x / k_Cell) + 2 * k_Reach + 1;
            m_Y = Mathf.CeilToInt(size.y / k_Cell) + 2 * k_Reach + 1;
            m_Z = Mathf.CeilToInt(size.z / k_Cell) + 2 * k_Reach + 1;
            m_Nearest = new int[m_X * m_Y * m_Z];
            var far = new float[m_Nearest.Length];
            Array.Fill(m_Nearest, -1);
            Array.Fill(far, k_Unknown);
            for (var i = 0; i < m_Points.Length; i++)
                Spread(i, far);
            for (var i = 0; i < far.Length; i++)
                far[i] = Mathf.Max(0f, 1f - far[i] / k_Unknown);
            m_Near = far;
        }

        void Spread(int point, float[] fars)
        {
            var at = (m_Points[point] - m_Corner) / k_Cell;
            int cx = Mathf.FloorToInt(at.x), cy = Mathf.FloorToInt(at.y), cz = Mathf.FloorToInt(at.z);
            for (var z = Math.Max(0, cz - k_Reach); z <= Math.Min(m_Z - 1, cz + k_Reach); z++)
            {
                for (var y = Math.Max(0, cy - k_Reach); y <= Math.Min(m_Y - 1, cy + k_Reach); y++)
                {
                    for (var x = Math.Max(0, cx - k_Reach); x <= Math.Min(m_X - 1, cx + k_Reach); x++)
                    {
                        float dx = x + 0.5f - at.x, dy = y + 0.5f - at.y, dz = z + 0.5f - at.z;
                        var far = k_Cell * Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                        var cell = (z * m_Y + y) * m_X + x;
                        if (far >= fars[cell])
                            continue;
                        fars[cell] = far;
                        m_Nearest[cell] = point;
                    }
                }
            }
        }

        int CellAt(Vector3 p)
        {
            int x = (int)((p.x - m_Corner.x) / k_Cell), y = (int)((p.y - m_Corner.y) / k_Cell), z = (int)((p.z - m_Corner.z) / k_Cell);
            return p.x < m_Corner.x || p.y < m_Corner.y || p.z < m_Corner.z || x >= m_X || y >= m_Y || z >= m_Z ? -1 : (z * m_Y + y) * m_X + x;
        }

        // A way in the room, in cells.
        public Vector3 ToCells(Vector3 way) => way / k_Cell;

        // How near all of these are to the surfaces, to within a cell, with their middle at a place in the room: 1 for each that's on one. They're in cells
        // (ToCells). 0 once it can't be more than toBeat.
        public float Score(Vector3[] points, Vector3 at, float toBeat)
        {
            var score = 0f;
            var most = (float)points.Length;
            var middle = (at - m_Corner) / k_Cell;
            foreach (var p in points)
            {
                float x = p.x + middle.x, y = p.y + middle.y, z = p.z + middle.z;
                var near = 0f;
                if (x >= 0f && y >= 0f && z >= 0f && x < m_X && y < m_Y && z < m_Z)
                    near = m_Near[((int)z * m_Y + (int)y) * m_X + (int)x];
                score += near;
                most -= 1f - near;
                if (most <= toBeat)
                    return 0f;
            }
            return score;
        }

        public bool TryNearest(Vector3 p, out Vector3 point, out Vector3 normal)
        {
            var cell = CellAt(p);
            var i = cell < 0 ? -1 : m_Nearest[cell];
            point = i < 0 ? default : m_Points[i];
            normal = i < 0 ? default : m_Normals[i];
            return i >= 0 && normal != Vector3.zero;
        }

        static Vector3[] NormalsOf(RoomMesh mesh)
        {
            var normals = new Vector3[mesh.Points.Length];
            for (var i = 0; i + 2 < mesh.Triangles.Length; i += 3)
            {
                int a = mesh.Triangles[i], b = mesh.Triangles[i + 1], c = mesh.Triangles[i + 2];
                var face = Vector3.Cross(mesh.Points[b] - mesh.Points[a], mesh.Points[c] - mesh.Points[a]);
                normals[a] += face;
                normals[b] += face;
                normals[c] += face;
            }
            for (var i = 0; i < normals.Length; i++)
            {
                // Vector3.normalized takes a small triangle's for nothing.
                var length = normals[i].magnitude;
                normals[i] = length > 1e-12f ? normals[i] / length : Vector3.zero;
            }
            return normals;
        }

        static Vector3 Median(IReadOnlyList<Vector3> points)
        {
            if (points.Count == 0)
                return Vector3.zero;
            var median = Vector3.zero;
            var values = new float[points.Count];
            for (var axis = 0; axis < 3; axis++)
            {
                for (var i = 0; i < values.Length; i++)
                    values[i] = points[i][axis];
                Array.Sort(values);
                median[axis] = values[values.Length / 2];
            }
            return median;
        }
    }
}
