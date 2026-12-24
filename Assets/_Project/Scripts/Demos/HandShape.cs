using System.Collections.Generic;
using CardboardXR.Hands;
using UnityEngine;

namespace CardboardXR.Demos
{
    // A simple solid hand around the 21 tracked joints, for cutting the real one's shape out: a rod with rounded ends along
    // each bone, the palm filled in, and the start of the arm. A little bigger than a hand, against tracking's
    // delay. The triangles never change, only where the points are.
    public static class HandShape
    {
        const int k_Sides = 6;
        const int k_PointsPerRod = 2 * k_Sides + 2;
        const int k_Rods = 22;
        const float k_ArmLength = 0.12f;
        const float k_ArmRadius = 0.03f;

        // From, to, and how thick, in meters.
        static readonly (int from, int to, float radius)[] k_Bones =
        {
            (0, 1, 0.017f), (1, 2, 0.017f), (2, 3, 0.013f), (3, 4, 0.012f),
            (0, 5, 0.014f), (5, 6, 0.012f), (6, 7, 0.011f), (7, 8, 0.010f),
            (9, 10, 0.012f), (10, 11, 0.011f), (11, 12, 0.010f),
            (13, 14, 0.012f), (14, 15, 0.011f), (15, 16, 0.010f),
            (0, 17, 0.015f), (17, 18, 0.011f), (18, 19, 0.010f), (19, 20, 0.009f),
            (5, 9, 0.013f), (9, 13, 0.013f), (13, 17, 0.013f),
        };

        static readonly int[] k_Palm = { 0, 5, 9, 0, 9, 13, 0, 13, 17, 0, 1, 5, 1, 2, 5 };

        public const int k_Points = k_Rods * k_PointsPerRod + HandGeometry.JointCount;

        public static Mesh CreateMesh()
        {
            var triangles = new List<int>();
            for (var rod = 0; rod < k_Rods; rod++)
            {
                var a = rod * k_PointsPerRod;
                var b = a + k_Sides;
                var startCap = a + 2 * k_Sides;
                var endCap = startCap + 1;
                for (var i = 0; i < k_Sides; i++)
                {
                    var next = (i + 1) % k_Sides;
                    triangles.AddRange(new[] { a + i, b + i, a + next, a + next, b + i, b + next });
                    triangles.AddRange(new[] { startCap, a + i, a + next, endCap, b + next, b + i });
                }
            }
            foreach (var joint in k_Palm)
                triangles.Add(k_Rods * k_PointsPerRod + joint);
            var mesh = new Mesh { name = "Hand Shape" };
            mesh.MarkDynamic();
            mesh.vertices = new Vector3[k_Points];
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        // Puts the points around the joints. points holds k_Points.
        public static void Build(IReadOnlyList<Vector3> joints, Vector3[] points)
        {
            for (var i = 0; i < k_Bones.Length; i++)
                Rod(points, i, joints[k_Bones[i].from], joints[k_Bones[i].to], k_Bones[i].radius);
            var alongArm = joints[0] - joints[9];
            Rod(points, k_Bones.Length, joints[0], joints[0] + (alongArm.sqrMagnitude > 1e-8f ? alongArm.normalized : Vector3.down) * k_ArmLength, k_ArmRadius);
            for (var i = 0; i < HandGeometry.JointCount; i++)
                points[k_Rods * k_PointsPerRod + i] = joints[i];
        }

        static void Rod(Vector3[] points, int rod, Vector3 from, Vector3 to, float radius)
        {
            var along = to - from;
            along = along.sqrMagnitude > 1e-10f ? along.normalized : Vector3.up;
            var across = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var other = Vector3.Cross(along, across);
            var first = rod * k_PointsPerRod;
            for (var i = 0; i < k_Sides; i++)
            {
                var angle = 2f * Mathf.PI * i / k_Sides;
                var out_ = (across * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * radius;
                points[first + i] = from + out_;
                points[first + k_Sides + i] = to + out_;
            }
            points[first + 2 * k_Sides] = from - along * radius;
            points[first + 2 * k_Sides + 1] = to + along * radius;
        }
    }
}
