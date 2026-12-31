using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Paint
{
    public enum BrushStyle
    {
        // A flat ribbon turned to face where the painter was when it was drawn, like Tilt Brush's ink.
        Ink,
        // A round tube.
        Tube,
        // A tube drawn additively, so it glows against the dark and brightens where strokes cross.
        Glow,
        // A thin round line with a dry grain, like a pencil's.
        Pencil,
        // A round bar of polished metal.
        Metal,
    }

    // Builds a stroke's mesh from the points along it. Both shapes taper over their first and last
    // k_TaperPoints points, so strokes start and end in a point, as a brush's do. Each point may also have its own share of the width, and the mesh has
    // the normals that light needs, and coordinates: meters along the stroke, and from 0 to 1 across or around it.
    public static class StrokeMesh
    {
        public const int TubeSides = 12;
        public const int TaperPoints = 4;
        // The thinnest a tapered end gets, as a share of the full width.
        const float k_TaperMin = 0.25f;

        // points: the stroke's centerline. facing: for Ink, the direction toward the painter at each
        // point (the ribbon's face turns that way); unused for tubes. width: across a ribbon, or a
        // tube's diameter.
        public static void Build(IReadOnlyList<Vector3> points, IReadOnlyList<Vector3> facing, float width, BrushStyle style,
            List<Vector3> vertices, List<int> triangles, List<Vector3> normals = null, List<Vector2> places = null, IReadOnlyList<float> shares = null)
        {
            normals?.Clear();
            places?.Clear();
            vertices.Clear();
            triangles.Clear();
            if (points.Count < 2)
                return;
            if (style == BrushStyle.Ink)
                BuildRibbon(points, facing, width, vertices, triangles, normals, places, shares);
            else
                BuildTube(points, width, vertices, triangles, normals, places, shares);
        }

        public static float Taper(int index, int count)
        {
            var fromEnd = Mathf.Min(index, count - 1 - index);
            return Mathf.Lerp(k_TaperMin, 1f, Mathf.Clamp01(fromEnd / (float)TaperPoints));
        }

        public static Vector3 Tangent(IReadOnlyList<Vector3> points, int i)
        {
            var before = points[Mathf.Max(0, i - 1)];
            var after = points[Mathf.Min(points.Count - 1, i + 1)];
            var tangent = after - before;
            return tangent.sqrMagnitude > 1e-12f ? tangent.normalized : Vector3.forward;
        }

        static void BuildRibbon(IReadOnlyList<Vector3> points, IReadOnlyList<Vector3> facing, float width,
            List<Vector3> vertices, List<int> triangles, List<Vector3> normals, List<Vector2> places, IReadOnlyList<float> shares)
        {
            var lastSide = Vector3.right;
            var along = 0f;
            for (var i = 0; i < points.Count; i++)
            {
                var side = Vector3.Cross(Tangent(points, i), facing[i]);
                // Drawn straight toward or away from the painter, the face has no direction; keep the last.
                side = side.sqrMagnitude > 1e-8f ? side.normalized : lastSide;
                lastSide = side;
                var half = side * (width * Taper(i, points.Count) * (shares != null ? shares[i] : 1f) / 2f);
                vertices.Add(points[i] - half);
                vertices.Add(points[i] + half);
                along += i > 0 ? Vector3.Distance(points[i - 1], points[i]) : 0f;
                normals?.Add(facing[i]);
                normals?.Add(facing[i]);
                places?.Add(new Vector2(along, 0f));
                places?.Add(new Vector2(along, 1f));
                if (i == 0)
                    continue;
                var a = (i - 1) * 2;
                triangles.Add(a);
                triangles.Add(a + 2);
                triangles.Add(a + 1);
                triangles.Add(a + 1);
                triangles.Add(a + 2);
                triangles.Add(a + 3);
            }
        }

        // Rings around the centerline, their orientation carried along from one to the next (parallel
        // transport) so the tube doesn't twist.
        static void BuildTube(IReadOnlyList<Vector3> points, float width, List<Vector3> vertices, List<int> triangles, List<Vector3> normals, List<Vector2> places,
            IReadOnlyList<float> shares)
        {
            var along = 0f;
            var tangent = Tangent(points, 0);
            var normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            for (var i = 0; i < points.Count; i++)
            {
                tangent = Tangent(points, i);
                normal = Vector3.ProjectOnPlane(normal, tangent);
                normal = normal.sqrMagnitude > 1e-8f ? normal.normalized
                    : Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var binormal = Vector3.Cross(tangent, normal);
                var radius = width * Taper(i, points.Count) * (shares != null ? shares[i] : 1f) / 2f;
                along += i > 0 ? Vector3.Distance(points[i - 1], points[i]) : 0f;
                for (var s = 0; s < TubeSides; s++)
                {
                    var way = s_Around[s].x * normal + s_Around[s].y * binormal;
                    vertices.Add(points[i] + way * radius);
                    normals?.Add(way);
                    places?.Add(new Vector2(along, s / (float)TubeSides));
                }
                if (i == 0)
                    continue;
                var ring = i * TubeSides;
                var previous = ring - TubeSides;
                for (var s = 0; s < TubeSides; s++)
                {
                    var next = (s + 1) % TubeSides;
                    triangles.Add(previous + s);
                    triangles.Add(ring + s);
                    triangles.Add(previous + next);
                    triangles.Add(previous + next);
                    triangles.Add(ring + s);
                    triangles.Add(ring + next);
                }
            }
            // Its ends are closed.
            var last = (points.Count - 1) * TubeSides;
            for (var s = 1; s < TubeSides - 1; s++)
            {
                triangles.Add(0);
                triangles.Add(s);
                triangles.Add(s + 1);
                triangles.Add(last);
                triangles.Add(last + s + 1);
                triangles.Add(last + s);
            }
        }

        // Worked out once: a long stroke has thousands.
        static readonly Vector2[] s_Around = Around();

        static Vector2[] Around()
        {
            var around = new Vector2[TubeSides];
            for (var s = 0; s < TubeSides; s++)
                around[s] = new Vector2(Mathf.Cos(s * 2f * Mathf.PI / TubeSides), Mathf.Sin(s * 2f * Mathf.PI / TubeSides));
            return around;
        }

        // How much of its width a stroke has at this speed, in meters a second: thinner where the hand is quick, as with a real pencil or brush.
        public static float ShareAt(float speed, BrushStyle style) => style switch
        {
            BrushStyle.Glow or BrushStyle.Metal => 1f,
            BrushStyle.Pencil => Mathf.Lerp(1.1f, 0.6f, Mathf.InverseLerp(0.05f, 0.9f, speed)),
            _ => Mathf.Lerp(1.15f, 0.75f, Mathf.InverseLerp(0.05f, 1.2f, speed)),
        };
    }
}
