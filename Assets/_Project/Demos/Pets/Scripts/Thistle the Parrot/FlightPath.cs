using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // A way through the air: a smooth line through a few places, and how fast a bird goes along it. It leaps off, is soon at its speed, and brakes in time to land. Pure, for testing.
    public sealed class FlightPath
    {
        // In meters a second, and how quickly it gets there and comes down from it again.
        public const float k_Cruise = 2.1f;
        const float k_Leap = 0.9f;
        const float k_Touch = 0.35f;
        const float k_Gains = 5.5f;
        const float k_Brakes = 2.3f;
        const int k_Parts = 12;

        readonly Vector3[] m_Line;
        readonly float[] m_Far;

        public float Length => m_Far[^1];

        public FlightPath(IReadOnlyList<Vector3> through)
        {
            var line = new List<Vector3> { through[0] };
            for (var i = 0; i + 1 < through.Count; i++)
            {
                Vector3 b = through[i], c = through[i + 1], a = i > 0 ? through[i - 1] : 2f * b - c, d = i + 2 < through.Count ? through[i + 2] : 2f * c - b;
                // Through each of them as fast as the next is far, or it would loop where two are close together.
                float ab = Mathf.Sqrt(Mathf.Max(1e-4f, (b - a).magnitude)), bc = Mathf.Sqrt(Mathf.Max(1e-4f, (c - b).magnitude)), cd = Mathf.Sqrt(Mathf.Max(1e-4f, (d - c).magnitude));
                var out_ = bc * ((b - a) / ab - (c - a) / (ab + bc) + (c - b) / bc);
                var into = bc * ((c - b) / bc - (d - b) / (bc + cd) + (d - c) / cd);
                for (var j = 1; j <= k_Parts; j++)
                {
                    float t = (float)j / k_Parts, t2 = t * t, t3 = t2 * t;
                    line.Add((2f * t3 - 3f * t2 + 1f) * b + (t3 - 2f * t2 + t) * out_ + (-2f * t3 + 3f * t2) * c + (t3 - t2) * into);
                }
            }
            m_Line = line.ToArray();
            m_Far = new float[m_Line.Length];
            for (var i = 1; i < m_Line.Length; i++)
                m_Far[i] = m_Far[i - 1] + (m_Line[i] - m_Line[i - 1]).magnitude;
        }

        // From one surface to another: up off the first, over whatever is between, and down onto the second.
        public static FlightPath Over(Vector3 from, Vector3 to, float higher = 0f)
        {
            var way = PetParts.Flat(to - from);
            var far = way.magnitude;
            way = far > 0.01f ? way / far : Vector3.forward;
            var top = Mathf.Max(from.y, to.y) + Mathf.Clamp(0.1f + 0.11f * far, 0.14f, 0.42f) + higher;
            var middle = Vector3.Lerp(from, to, 0.55f);
            middle.y = top;
            var near = Mathf.Min(0.16f, 0.25f * far);
            return new FlightPath(new[] { from, from + near * way + Mathf.Min(0.16f, 0.6f * (top - from.y)) * Vector3.up, middle, to - 1.1f * near * way + Mathf.Min(0.13f, 0.6f * (top - to.y)) * Vector3.up, to });
        }

        // Where it is this far along, in meters.
        public Vector3 At(float far)
        {
            far = Mathf.Clamp(far, 0f, Length);
            int low = 0, high = m_Far.Length - 1;
            while (high - low > 1)
            {
                var middle = (low + high) / 2;
                if (m_Far[middle] <= far)
                    low = middle;
                else
                    high = middle;
            }
            return Vector3.Lerp(m_Line[low], m_Line[high], (far - m_Far[low]) / Mathf.Max(1e-6f, m_Far[high] - m_Far[low]));
        }

        public Vector3 WayAt(float far) => (At(far + 0.04f) - At(far - 0.04f)).normalized;

        // In meters a second.
        public float SpeedAt(float far) =>
            Mathf.Min(k_Cruise, Mathf.Min(Mathf.Sqrt(k_Leap * k_Leap + 2f * k_Gains * Mathf.Max(0f, far)), Mathf.Sqrt(k_Touch * k_Touch + 2f * k_Brakes * Mathf.Max(0f, Length - far))));

        // How hard it brakes to land, from 0 to 1.
        public float BrakeAt(float far) => Mathf.SmoothStep(0f, 1f, 1f - (Length - far) / 0.5f);
    }
}
