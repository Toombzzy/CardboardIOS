using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // What the depth sensor has seen over the last while, as points in AR's session space, thinned to one in each small
    // cube so that staring at one wall doesn't count for more than a look around does.
    public sealed class RoomGlimpses
    {
        const float k_Cell = 0.12f;
        const float k_KeepSeconds = 60f;
        const int k_Sectors = 12;
        // Enough to look for the room by: this many points, seen facing this many twelfths of the way around.
        const int k_EnoughPoints = 500;
        const int k_EnoughSectors = 4;

        readonly Dictionary<(int, int, int), (Vector3 point, float time)> m_Cells = new();
        readonly float[] m_Seen = new float[k_Sectors];

        public RoomGlimpses() => Clear();

        public void Clear()
        {
            m_Cells.Clear();
            Array.Fill(m_Seen, float.NegativeInfinity);
        }

        // facing is the camera's heading, in degrees.
        public void Add(IReadOnlyList<Vector3> points, float facing, float time)
        {
            m_Seen[(int)(Mathf.Repeat(facing, 360f) / 360f * k_Sectors) % k_Sectors] = time;
            foreach (var p in points)
                m_Cells[(Mathf.FloorToInt(p.x / k_Cell), Mathf.FloorToInt(p.y / k_Cell), Mathf.FloorToInt(p.z / k_Cell))] = (p, time);
        }

        // What's recent. AR's space can drift from itself over longer.
        public List<Vector3> Points(float time)
        {
            var old = new List<(int, int, int)>();
            var points = new List<Vector3>(m_Cells.Count);
            foreach (var (cell, seen) in m_Cells)
            {
                if (time - seen.time > k_KeepSeconds)
                    old.Add(cell);
                else
                    points.Add(seen.point);
            }
            foreach (var cell in old)
                m_Cells.Remove(cell);
            return points;
        }

        public bool IsEnough(float time)
        {
            var sectors = 0;
            foreach (var seen in m_Seen)
                sectors += time - seen <= k_KeepSeconds ? 1 : 0;
            return sectors >= k_EnoughSectors && m_Cells.Count >= k_EnoughPoints;
        }
    }
}
