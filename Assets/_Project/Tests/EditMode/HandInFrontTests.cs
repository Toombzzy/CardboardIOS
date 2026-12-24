using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo.Tests
{
    public class HandInFrontTests
    {
        // A flat open hand facing the eyes, its middle knuckle at a point.
        static Vector3[] Hand(Vector3 at)
        {
            var joints = new Vector3[21];
            joints[0] = at + new Vector3(0f, -0.09f, 0f);
            for (var finger = 0; finger < 5; finger++)
                for (var i = 0; i < 4; i++)
                    joints[1 + finger * 4 + i] = at + new Vector3(0.022f * (finger - 2), 0.03f * i - (finger == 0 ? 0.05f : 0f), 0f);
            return joints;
        }

        [Test]
        public void TheShapeGoesAroundEveryJoint()
        {
            var joints = Hand(new Vector3(0.1f, 1.5f, 0.4f));
            var points = new Vector3[HandShape.k_Points];
            HandShape.Build(joints, points);
            var mesh = HandShape.CreateMesh();
            mesh.vertices = points;
            mesh.RecalculateBounds();
            foreach (var joint in joints)
                Assert.IsTrue(mesh.bounds.Contains(joint));
            Assert.Less(mesh.bounds.size.x, 0.16f);
            Assert.Less(mesh.triangles.Length / 3, 700, "cheap");
            Object.DestroyImmediate(mesh);
        }

        // What's seen at the hand, with a red screen a meter away and green behind it, as the camera's picture is.
        static Color SeenAtTheHand(float handDistance, float imageDistance)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Needs a graphics device");
            var cameraObject = new GameObject("Camera");
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var hand = new GameObject("Hand", typeof(MeshFilter), typeof(MeshRenderer));
            var texture = new RenderTexture(64, 64, 24);
            var red = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.red };
            var mask = new Material(Shader.Find("CardboardXR/HandMask"));
            var mesh = HandShape.CreateMesh();
            var image = new Texture2D(64, 64, TextureFormat.RGB24, false);
            var before = RenderTexture.active;
            try
            {
                // Far from anything in the open scene.
                var origin = new Vector3(500f, 500f, 500f);
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.transform.position = origin;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.green;
                camera.nearClipPlane = 0.05f;
                camera.targetTexture = texture;
                screen.transform.position = origin + Vector3.forward;
                screen.transform.localScale = Vector3.one * 4f;
                screen.GetComponent<MeshRenderer>().sharedMaterial = red;
                var points = new Vector3[HandShape.k_Points];
                HandShape.Build(Hand(origin + Vector3.forward * handDistance), points);
                mesh.vertices = points;
                mesh.RecalculateBounds();
                hand.GetComponent<MeshFilter>().sharedMesh = mesh;
                hand.GetComponent<MeshRenderer>().sharedMaterial = mask;
                var toWorld = Matrix4x4.Translate(origin);
                mask.SetMatrix("_ImageToWorld", toWorld);
                mask.SetMatrix("_WorldToImage", toWorld.inverse);
                mask.SetVector("_ImageFrustum", new Vector4(0f, 0f, 1.4f, 1f));
                mask.SetFloat("_ImageDistance", imageDistance);
                camera.Render();
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                Assert.Greater(image.GetPixel(2, 2).r, 0.5f, "the screen shows beside the hand");
                return image.GetPixel(32, 32);
            }
            finally
            {
                RenderTexture.active = before;
                foreach (var made in new Object[] { cameraObject, screen, hand, red, mask, mesh, image, texture })
                    Object.DestroyImmediate(made);
            }
        }

        [TestCase(0f)]
        [TestCase(2f)]
        public void ANearerHandIsCutOutOfTheScreenAndAFartherOneIsNot(float imageDistance)
        {
            var near = SeenAtTheHand(0.4f, imageDistance);
            Assert.Greater(near.g, near.r, "the real hand shows");
            var far = SeenAtTheHand(1.5f, imageDistance);
            Assert.Greater(far.r, far.g, "the screen hides it");
        }
    }
}
