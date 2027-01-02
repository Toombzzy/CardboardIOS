using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // What both animals are put together with.
    public static class PetParts
    {
        // A part of a ball around z, this many degrees from there to its edge, its texture seen from the front.
        public static Mesh Ball(float reach)
        {
            const int around = 32, rings = 12;
            var points = new Vector3[around * rings + 1];
            var uvs = new Vector2[points.Length];
            var triangles = new List<int>();
            points[0] = Vector3.forward;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (var r = 0; r < rings; r++)
                for (var i = 0; i < around; i++)
                {
                    float far = (r + 1f) / rings * reach * Mathf.Deg2Rad, turn = 2f * Mathf.PI * i / around;
                    var p = new Vector3(Mathf.Sin(far) * Mathf.Cos(turn), Mathf.Sin(far) * Mathf.Sin(turn), Mathf.Cos(far));
                    var at = 1 + r * around + i;
                    points[at] = p;
                    uvs[at] = new Vector2(0.5f + 0.5f * p.x, 0.5f + 0.5f * p.y);
                    int next = 1 + r * around + (i + 1) % around;
                    if (r == 0)
                        triangles.AddRange(new[] { 0, next, at });
                    else
                        triangles.AddRange(new[] { at - around, next, at, at - around, next - around, next });
                }
            // Seen from outside.
            for (var i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
            var mesh = new Mesh { name = "Eye" };
            mesh.SetVertices(points);
            mesh.SetNormals(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A small solid part that hangs on a bone and casts no shadow of its own.
        public static Transform Hang(string name, Transform on, Mesh mesh, Material material, float size)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            part.SetParent(on, false);
            part.localScale = size * Vector3.one;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part;
        }

        // Where the joint between two bones of these lengths is, from a to c, bent this way. c comes nearer if it's out of reach.
        public static Vector3 Reach(Vector3 a, ref Vector3 c, float one, float two, Vector3 bend)
        {
            var way = c - a;
            var far = Mathf.Clamp(way.magnitude, Mathf.Abs(one - two) + 1e-4f, one + two - 1e-4f);
            way = way.sqrMagnitude > 1e-10f ? way.normalized : Vector3.down;
            c = a + far * way;
            var along = (one * one - two * two + far * far) / (2f * far);
            bend -= Vector3.Dot(bend, way) * way;
            return a + along * way + Mathf.Sqrt(Mathf.Max(0f, one * one - along * along)) * bend.normalized;
        }

        // A square picture of these points.
        public static Texture2D Picture(string name, Color32[] points)
        {
            var size = Mathf.RoundToInt(Mathf.Sqrt(points.Length));
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            picture.SetPixels32(points);
            picture.Apply(true, true);
            return picture;
        }

        // How much of the way something that eases goes in this time.
        public static float Share(float quick, float deltaTime) => 1f - Mathf.Exp(-quick * deltaTime);

        public static Vector3 Flat(Vector3 way) => new(way.x, 0f, way.z);

        public static void Free(Object made)
        {
            if (made == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(made);
            else
                Object.DestroyImmediate(made);
        }
    }
}
