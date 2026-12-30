using System.IO;
using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo.Tests
{
    // The last step to the screen, as the graphics chip draws it (Distortion.shader), and the black and the face as the app starts (StartCover.shader).
    public class CrispnessTests
    {
        const int k_Size = 64;

        static Color[] Draw(Material material, Mesh mesh, Matrix4x4 view, Matrix4x4 projection, int width, int height, string name = null)
        {
            var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            using var commands = new CommandBuffer();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.gray);
            commands.SetGlobalVector("_ProjectionParams", new Vector4(1f, 0.05f, 100f, 0.01f));
            commands.SetViewProjectionMatrices(view, projection);
            commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);
            Graphics.ExecuteCommandBuffer(commands);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var read = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
            read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = before;
            var pixels = read.GetPixels();
            if (name != null && System.Environment.GetEnvironmentVariable("CARDBOARD_SHOTS") is { Length: > 0 } folder)
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), read.EncodeToPNG());
            Object.DestroyImmediate(read);
            target.Release();
            Object.DestroyImmediate(target);
            return pixels;
        }

        // A soft edge from dark to light across the middle, and what's drawn of it.
        static float[] Edge(float crisp, float dark, float light)
        {
            var texture = new Texture2D(k_Size, k_Size, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < k_Size; y++)
                for (var x = 0; x < k_Size; x++)
                    texture.SetPixel(x, y, Color.white * Mathf.Lerp(dark, light, Mathf.SmoothStep(0f, 1f, (x - 30f) / 2.5f)));
            texture.Apply(false);
            var material = new Material(Shader.Find("CardboardXR/Distortion"));
            material.SetTexture("_MainTex", texture);
            material.SetFloat("_Crisp", crisp);
            var mesh = new Mesh();
            mesh.SetVertices(new[] { new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, 1f), new Vector3(1f, -1f) });
            mesh.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            var pixels = Draw(material, mesh, Matrix4x4.identity, Matrix4x4.identity, k_Size, k_Size);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(texture);
            var row = new float[k_Size];
            for (var x = 0; x < k_Size; x++)
                row[x] = pixels[k_Size / 2 * k_Size + x].r;
            return row;
        }

        static float Steepest(float[] row)
        {
            var most = 0f;
            for (var x = 1; x < row.Length; x++)
                most = Mathf.Max(most, Mathf.Abs(row[x] - row[x - 1]));
            return most;
        }

        [Test]
        public void EdgesGetSharperAndEvenPartsStayAsTheyAre()
        {
            float[] soft = Edge(0f, 0.25f, 0.5f), crisp = Edge(0.5f, 0.25f, 0.5f), most = Edge(1f, 0.25f, 0.5f);
            TestContext.WriteLine($"Steepest {Steepest(soft):F3}, crisp {Steepest(crisp):F3}, at most {Steepest(most):F3}");
            Assert.Greater(Steepest(crisp), 1.05f * Steepest(soft));
            Assert.Greater(Steepest(most), Steepest(crisp));
            Assert.AreEqual(0.25f, crisp[5], 0.002f);
            Assert.AreEqual(0.5f, crisp[58], 0.002f);
            // No lines beside the edge worth seeing.
            Assert.Greater(Mathf.Min(crisp), 0.2f);
            Assert.Less(Mathf.Max(crisp), 0.56f);
        }

        [Test]
        public void WhiteOnBlackKeepsCleanEdges()
        {
            var crisp = Edge(0.5f, 0f, 1f);
            Assert.AreEqual(0f, crisp[5], 1e-3f);
            Assert.AreEqual(1f, crisp[58], 1e-3f);
            Assert.That(crisp, Is.All.InRange(0f, 1f));
        }

        [Test]
        public void TheStartIsBlackWithAWhiteFaceInTheMiddle()
        {
            var shader = Resources.Load<Shader>("StartCover");
            Assert.IsNotNull(shader);
            var (quad, material, mesh) = StartCover.Make(shader, null);
            const int size = 512;
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(new Vector3(0f, 0f, 2f));
            // 30 degrees to each side, and the widest an eye can see.
            Color[] Look(float half, string name) => Draw(material, mesh, view, Matrix4x4.Frustum(-half * 0.05f, half * 0.05f, -half * 0.05f, half * 0.05f, 0.05f, 100f), size, size, name);
            var black = Look(3f, null);
            Assert.That(black, Is.All.Matches<Color>(c => c.r == 0f && c.g == 0f && c.b == 0f));
            material.SetFloat("_Face", 1f);
            var face = Look(0.2f, "start-face");
            var lit = 0;
            foreach (var pixel in face)
                lit += pixel.r > 0.5f ? 1 : 0;
            Assert.That(lit / (float)face.Length, Is.InRange(0.03f, 0.25f));
            Assert.AreEqual(0f, face[0].r);
            Object.DestroyImmediate(quad);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(mesh);
        }
    }
}
