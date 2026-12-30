using CardboardXR.Stereo;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Crunchyroll.Tests
{
    public class SheetMeshTests
    {
        static readonly Vector2 k_Screen = new(0.1475f, 0.068f);
        static readonly Vector2 k_Pixels = new(2556f, 1179f);

        // A window 1.6 m away, as the head sees it when it's turned: what each eye sees of it on the screen, through its lens.
        sealed class Window
        {
            readonly LensDistortion m_Lens;
            readonly Quaternion m_Head;

            public Window(float yaw, float pitch)
            {
                var viewer = ViewerParams.CardboardV1;
                m_Lens = new LensDistortion(VisionSettings.Adjust(viewer, k_Screen.y, viewer.screenToLensDistance, viewer.interLensDistance, 0f, 1f,
                    new[] { 60f, 60f, 60f, 60f }), k_Screen.x, k_Screen.y);
                m_Head = Quaternion.Euler(pitch, yaw, 0f);
            }

            public bool See(int eye, Vector2 page, out Vector2 at)
            {
                at = default;
                var seen = Quaternion.Inverse(m_Head) * new Vector3((page.x - 0.5f) * 1.5f, (0.5f - page.y) * 0.8f, 1.6f) - m_Lens.GetEyeOffset((Eye)eye);
                if (seen.z < 0.05f)
                    return false;
                var clip = m_Lens.GetProjectionMatrix((Eye)eye, 0.05f, 100f) * new Vector4(seen.x, seen.y, -seen.z, 1f);
                var view = new Vector2(clip.x, clip.y) / clip.w * 0.5f + Vector2.one * 0.5f;
                if (Mathf.Abs(view.x - 0.5f) > 2f || Mathf.Abs(view.y - 0.5f) > 2f)
                    return false;
                var up = m_Lens.TextureUvToScreenUv(view, (Eye)eye);
                at = new Vector2(up.x, 1f - up.y);
                return true;
            }
        }

        static Vector4 At(SheetMesh mesh, int eye, int row, int column)
        {
            var i = ((eye * SheetMesh.k_Down + row) * SheetMesh.k_Across + column) * SheetMesh.k_Numbers;
            return new Vector4(mesh.Points[i], mesh.Points[i + 1], mesh.Points[i + 2], mesh.Points[i + 3]);
        }

        [TestCase(0f, 0f)]
        [TestCase(12f, 0f)]
        [TestCase(-18f, 10f)]
        public void ThePageIsFlatOnItsWindowWhereCornersAloneBowIt(float yaw, float pitch)
        {
            var window = new Window(yaw, pitch);
            var mesh = new SheetMesh();
            Assert.IsTrue(mesh.Fill(window.See, 2));
            float bent = 0f, pinned = 0f;
            for (var eye = 0; eye < 2; eye++)
            {
                for (var row = 0; row < SheetMesh.k_Down - 1; row++)
                {
                    Assert.AreEqual(1, mesh.Rows[eye * SheetMesh.k_Down + row]);
                    for (var column = 0; column < SheetMesh.k_Across - 1; column++)
                    {
                        // The middle of a piece is on the line across it.
                        var middle = (At(mesh, eye, row, column) + At(mesh, eye, row + 1, column + 1)) / 2f;
                        Assert.IsTrue(window.See(eye, new Vector2(middle.x, middle.y), out var real));
                        bent = Mathf.Max(bent, Vector2.Scale(real - new Vector2(middle.z, middle.w), k_Pixels).magnitude);
                    }
                }
                if (yaw != 0f)
                    continue;
                var corners = new Vector2[4];
                var pages = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
                for (var i = 0; i < 4; i++)
                    window.See(eye, pages[i], out corners[i]);
                var map = new float[9];
                Assert.IsTrue(SheetPlace.TryMap(corners, map));
                for (var x = 0f; x <= 1f; x += 0.1f)
                {
                    for (var y = 0f; y <= 1f; y += 0.1f)
                    {
                        window.See(eye, new Vector2(x, y), out var real);
                        pinned = Mathf.Max(pinned, Vector2.Scale(real - SheetPlace.At(map, new Vector2(x, y)), k_Pixels).magnitude);
                    }
                }
            }
            TestContext.WriteLine($"Off by at most {bent:F2} pixels; pinned by its corners {pinned:F1}");
            Assert.Less(bent, 1.5f);
            if (yaw == 0f)
                Assert.Greater(pinned, 10f * bent);
        }

        [Test]
        public void NoEyesPictureLeavesItsHalfAndEveryPieceHasASize()
        {
            var mesh = new SheetMesh();
            for (var yaw = -80f; yaw <= 80f; yaw += 5f)
            {
                for (var pitch = -40f; pitch <= 40f; pitch += 20f)
                {
                    mesh.Fill(new Window(yaw, pitch).See, 2);
                    for (var eye = 0; eye < 2; eye++)
                    {
                        for (var row = 0; row < SheetMesh.k_Down; row++)
                        {
                            if (mesh.Rows[eye * SheetMesh.k_Down + row] == 0)
                                continue;
                            for (var column = 0; column < SheetMesh.k_Across; column++)
                            {
                                var at = At(mesh, eye, row, column);
                                Assert.That(at.z, Is.InRange(eye * 0.5f, 0.5f + eye * 0.5f), $"{yaw}, {pitch}");
                                if (column > 0)
                                    Assert.Greater(at.z, At(mesh, eye, row, column - 1).z, $"{yaw}, {pitch}");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void APageOutOfSightDoesntShow() => Assert.IsFalse(new SheetMesh().Fill(new Window(180f, 0f).See, 2));

        [Test, Retry(3)]
        public void BendingThePageLeavesNoGarbage()
        {
            var mesh = new SheetMesh();
            SheetMesh.Seen seen = new Window(30f, 0f).See;
            mesh.Fill(seen, 2);
            Assert.That(() => { mesh.Fill(seen, 2); }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
        }
    }
}
