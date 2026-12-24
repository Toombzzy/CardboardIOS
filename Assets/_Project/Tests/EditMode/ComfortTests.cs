using System;
using System.Collections;
using CardboardXR.Demos;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // The view's width and depth, a steady hand, and apps that open whatever goes wrong.
    public class ComfortTests
    {
        [Test]
        public void AFlatViewMeetsWhereItSaysItIs()
        {
            // Each eye should see a point this far ahead where it would from its own place.
            var projection = Matrix4x4.Frustum(-0.04f, 0.05f, -0.04f, 0.04f, 0.05f, 100f);
            foreach (var offset in new[] { -0.03f, 0.03f })
            {
                var together = StereoRig.Converge(projection, offset, 2f).MultiplyPoint(new Vector3(0.1f, 0.2f, -2f));
                var apart = projection.MultiplyPoint(new Vector3(0.1f - offset, 0.2f, -2f));
                Assert.AreEqual(apart.x, together.x, 1e-5f);
                Assert.AreEqual(apart.y, together.y, 1e-5f);
            }
        }

        [Test]
        public void TheLivePictureSpreadsOutwardAroundALifeSizeMiddle()
        {
            var center = new Vector2(0.01f, -0.02f);
            var size = new Vector2(1.3f, 0.98f);
            Vector2 At(float u, float v, float spread) => PassthroughController.Spread(new Vector2(u, v), center, size, spread);
            Assert.AreEqual(center.x + 0.65f, At(1f, 0.5f, 0f).x, 1e-5f, "as the camera saw it");
            Assert.AreEqual(center.x + 0.65f * 1.2f, At(1f, 0.5f, 0.2f).x, 1e-5f);
            Assert.AreEqual(center.y - 0.49f * 1.2f, At(0.5f, 0f, 0.2f).y, 1e-5f);
            Assert.AreEqual(1f, (At(0.55f, 0.5f, 0.2f).x - center.x) / (0.05f * size.x), 0.01f, "the middle");
            // Always outward, so nothing folds over.
            for (var u = 0.02f; u <= 1f; u += 0.02f)
                Assert.Greater(At(u, 0.1f, 0.5f).x, At(u - 0.02f, 0.1f, 0.5f).x);
        }

        [Test]
        public void TheGridCoversTheImage()
        {
            var mesh = PassthroughController.CreateGrid(4, 3);
            Assert.AreEqual(20, mesh.vertexCount);
            Assert.AreEqual(4 * 3 * 6, mesh.triangles.Length);
            Assert.AreEqual(new Vector3(-0.5f, -0.5f, 0f), mesh.vertices[0]);
            Assert.AreEqual(Vector2.one, mesh.uv[19]);
            UnityEngine.Object.DestroyImmediate(mesh);
        }

        [Test]
        public void AnErrorWhileOpeningIsCaughtHoweverDeep()
        {
            Exception caught = null;
            var steps = 0;
            var run = DemoManager.Safely(Outer(), e => caught = e);
            while (run.MoveNext())
                steps++;
            Assert.IsInstanceOf<InvalidOperationException>(caught);
            Assert.AreEqual(2, steps);

            IEnumerator Outer()
            {
                yield return null;
                yield return Inner();
                Assert.Fail("went on after the error");
            }

            IEnumerator Inner()
            {
                yield return null;
                throw new InvalidOperationException("test");
            }
        }

        [Test]
        public void ASceneThatNeverLoadsIsGivenUpOn()
        {
            Exception caught = null;
            var frames = 0;
            var stuck = DemoManager.Safely(DemoManager.Within(2f, () => false, () => 0.1f, "waiting"), e => caught = e);
            while (stuck.MoveNext() && frames < 1000)
                frames++;
            Assert.IsInstanceOf<TimeoutException>(caught);
            Assert.That(frames, Is.InRange(20, 21));
        }

        [Test]
        public void TimeInTheBackgroundDoesntCountAsLoading()
        {
            var frames = 0;
            // One frame of ten minutes, then the scene's there.
            var wait = DemoManager.Within(20f, () => frames >= 2, () => 600f, "waiting");
            while (wait.MoveNext())
                frames++;
            Assert.AreEqual(2, frames);
        }

        // A hand sweeping sideways and stopping, seen with noise at 30 images a second: the palm should
        // trail less than when every joint was smoothed by itself, and the fingers shake no more.
        [Test]
        public void SmoothingThePalmApartTrailsLessAndShakesNoMore()
        {
            var random = new System.Random(7);
            float Noise(float size) => size * (float)(Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble()));
            var palmFilter = HandTracker.CreatePalmFilter();
            var apart = HandTracker.CreateJointFilters();
            var alone = HandTracker.CreateJointFilters();
            var raw = new Vector3[HandGeometry.JointCount];
            var smoothed = new Vector3[HandGeometry.JointCount];
            float newLag = 0f, oldLag = 0f, newShake = 0f, oldShake = 0f;
            Vector3 lastNew = default, lastOld = default;
            for (var step = 0; step < 300; step++)
            {
                var time = step / 30f;
                var x = 0.15f * Mathf.Sin(time * 2.5f);
                // Common to the whole hand, and each joint's own.
                var shared = new Vector3(Noise(0.0015f), Noise(0.0015f), Noise(0.004f));
                for (var i = 0; i < raw.Length; i++)
                    raw[i] = new Vector3(x + i * 0.004f, i * 0.005f, 0.4f) + shared + new Vector3(Noise(0.003f), Noise(0.003f), Noise(0.003f));
                HandTracker.Smooth(raw, palmFilter, apart, time, smoothed);
                var old = new Vector3[raw.Length];
                for (var i = 0; i < raw.Length; i++)
                    old[i] = alone[i].Filter(raw[i], time);
                var newPalm = Palm(smoothed);
                var oldPalm = Palm(old);
                var truePalm = x + 0.004f * PalmId();
                var newTip = smoothed[HandGeometry.IndexTip] - newPalm;
                var oldTip = old[HandGeometry.IndexTip] - oldPalm;
                if (step > 30)
                {
                    newLag += Mathf.Abs(newPalm.x - truePalm);
                    oldLag += Mathf.Abs(oldPalm.x - truePalm);
                    newShake += (newTip - lastNew).magnitude;
                    oldShake += (oldTip - lastOld).magnitude;
                }
                lastNew = newTip;
                lastOld = oldTip;
            }
            TestContext.WriteLine($"palm off by {newLag / 269 * 1000:F1} mm (was {oldLag / 269 * 1000:F1}), finger shake {newShake / 269 * 1000:F1} mm (was {oldShake / 269 * 1000:F1})");
            Assert.Less(newLag, oldLag * 0.85f);
            Assert.LessOrEqual(newShake, oldShake);

            static Vector3 Palm(Vector3[] joints)
            {
                var sum = Vector3.zero;
                foreach (var id in HandGeometry.Palm)
                    sum += joints[id];
                return sum / HandGeometry.Palm.Length;
            }

            static float PalmId()
            {
                var sum = 0f;
                foreach (var id in HandGeometry.Palm)
                    sum += id;
                return sum / HandGeometry.Palm.Length;
            }
        }
    }
}
