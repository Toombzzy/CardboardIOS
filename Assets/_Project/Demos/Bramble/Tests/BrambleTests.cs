using System.Collections.Generic;
using CardboardXR.Stereo;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Bramble.Tests
{
    public class BrambleTests
    {
        static BrambleShape s_Shape;
        static BrambleShape Shape => s_Shape ??= BrambleShape.Make();
        readonly List<Object> m_Made = new();

        [TearDown]
        public void CleanUp()
        {
            foreach (var made in m_Made)
                Object.DestroyImmediate(made);
            m_Made.Clear();
        }

        [Test]
        public void ItsSkinIsWholeAndAllOnePiece()
        {
            var edges = new Dictionary<(int, int), int>();
            var joined = new int[Shape.Points.Length];
            for (var i = 0; i < joined.Length; i++)
                joined[i] = i;
            int Find(int i)
            {
                while (joined[i] != i)
                    i = joined[i] = joined[joined[i]];
                return i;
            }
            for (var i = 0; i < Shape.Triangles.Length; i++)
            {
                int a = Shape.Triangles[i], b = Shape.Triangles[i % 3 == 2 ? i - 2 : i + 1];
                var edge = (Mathf.Min(a, b), Mathf.Max(a, b));
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
                joined[Find(a)] = Find(b);
            }
            foreach (var count in edges.Values)
                Assert.AreEqual(0, count % 2, "a hole");
            for (var i = 0; i < joined.Length; i++)
                Assert.AreEqual(Find(0), Find(i), $"a loose piece at {Shape.Points[i]}");
            Assert.Less(Shape.Points.Length, 20000);
            var bounds = new Bounds(Shape.Points[0], Vector3.zero);
            foreach (var point in Shape.Points)
                bounds.Encapsulate(point);
            Assert.AreEqual(0f, bounds.min.y, 0.004f, "its feet are on the ground");
            Assert.AreEqual(0.4f, bounds.max.y, 0.04f);
        }

        [Test]
        public void EveryPointIsMovedByBonesNearIt()
        {
            for (var i = 0; i < Shape.Points.Length; i++)
            {
                var weight = Shape.Weights[i];
                Assert.AreEqual(1f, weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3, 1e-3f);
                Assert.Less(Vector3.Distance(Shape.Points[i], BrambleShape.Rest[weight.boneIndex0]), 0.17f);
                Assert.AreEqual(1f, Shape.Normals[i].magnitude, 1e-3f);
                Assert.That(Shape.Colors[i].a, Is.InRange(0f, 1f));
            }
        }

        BrambleBody Body(out Transform root)
        {
            root = new GameObject("Bramble").transform;
            m_Made.Add(root.gameObject);
            return new BrambleBody(root, Shape, Shader.Find("CardboardXR/Fur"), Shader.Find("CardboardXR/RoomObject"));
        }

        // What makes walking look real: a paw on the ground stays where it is while the animal goes on over it.
        [TestCase(0.2f)]
        [TestCase(0.34f)]
        [TestCase(0.95f)]
        public void NoPawSlidesWhileItWalks(float speed)
        {
            using var body = Body(out var root);
            const float step = 1f / 60f;
            for (var i = 0; i < 60; i++)
                Walk();
            var before = new Vector3[4];
            float slid = 0f, lifted = 0f;
            var standing = 0;
            for (var i = 0; i < 240; i++)
            {
                for (var paw = 0; paw < 4; paw++)
                    before[paw] = root.TransformPoint(body.PawAt(paw));
                Walk();
                for (var paw = 0; paw < 4; paw++)
                {
                    var now = root.TransformPoint(body.PawAt(paw));
                    lifted = Mathf.Max(lifted, now.y);
                    if (now.y > 0.018f || before[paw].y > 0.018f)
                        continue;
                    standing++;
                    slid += new Vector2(now.x - before[paw].x, now.z - before[paw].z).magnitude;
                }
            }
            Assert.Greater(standing, 400);
            Assert.Less(slid / standing / step, 0.12f * speed, "meters a second, of a paw that stands");
            Assert.Greater(lifted, 0.03f);

            void Walk()
            {
                root.position += speed * step * Vector3.forward;
                body.Update(step, speed, null);
            }
        }

        [Test]
        public void WhateverItDoesItsPawsReachTheGroundAndNothingTears()
        {
            using var body = Body(out var root);
            foreach (Act act in System.Enum.GetValues(typeof(Act)))
            {
                body.Act = act;
                for (var i = 0; i < 180; i++)
                    body.Update(1f / 60f, 0f, new Vector3(1f, 1f, 1f));
                for (var paw = 0; paw < 4; paw++)
                {
                    var at = body.PawAt(paw);
                    Assert.IsFalse(float.IsNaN(at.x + at.y + at.z), $"{act}");
                    if (act is Act.Leap || act == Act.Groom && paw == 1)
                        continue;
                    Assert.AreEqual(0.0155f, at.y, 0.012f, $"{act}, paw {paw}");
                }
                foreach (BrambleShape.Bone bone in new[] { BrambleShape.Bone.Hips, BrambleShape.Bone.Chest, BrambleShape.Bone.Head, BrambleShape.Bone.Tail5 })
                    Assert.Greater(root.InverseTransformPoint(body.BoneOf(bone).position).y, 0.015f, $"{act}, {bone}");
            }
        }

        [Test]
        public void ItLivesAsACatDoes()
        {
            var mind = new BrambleMind(5);
            var did = new Dictionary<Goal, int>();
            var high = false;
            float time = 0f, lastVisit = 0f, longest = 0f;
            var last = Goal.Sit;
            while (time < 7200f)
            {
                var goal = mind.Next(high);
                did[goal] = did.GetValueOrDefault(goal) + 1;
                if (last is Goal.Lie or Goal.Sleep)
                    Assert.AreEqual(Goal.Stretch, goal, "after lying down");
                if (goal == Goal.Visit)
                {
                    Assert.IsFalse(high, "it comes down first");
                    longest = Mathf.Max(longest, time - lastVisit);
                    lastVisit = time;
                }
                high = goal == Goal.JumpUp || high && goal != Goal.JumpDown;
                var seconds = goal is Goal.Wander or Goal.JumpUp or Goal.JumpDown ? 5f : mind.Seconds;
                mind.Pass(seconds);
                time += seconds;
                last = goal;
            }
            foreach (Goal goal in System.Enum.GetValues(typeof(Goal)))
                Assert.Greater(did.GetValueOrDefault(goal), 10, $"{goal} in two hours");
            Assert.That(did[Goal.Visit], Is.InRange(50, 130), "a visit every minute or two");
            Assert.Less(longest, 200f);
            mind.Call();
            mind.Next(false);
            if (mind.Goal == Goal.Stretch)
                mind.Next(false);
            Assert.AreEqual(Goal.Visit, mind.Goal);
            Assert.IsTrue(mind.Runs);
        }

        GameObject Box(Vector3 middle, Vector3 size)
        {
            var box = new GameObject("Box", typeof(BoxCollider)) { layer = RoomSurfaces.k_RoomLayer };
            box.transform.position = middle;
            box.GetComponent<BoxCollider>().size = size;
            m_Made.Add(box);
            return box;
        }

        // Ten minutes in a room with a sofa and a table, as fast as the computer goes.
        [Test]
        public void ItGetsAroundARoomAndOntoTheFurniture()
        {
            var away = new Vector3(300f, 0f, 300f);
            Box(away + new Vector3(0f, -0.05f, 0f), new Vector3(5f, 0.1f, 5f));
            foreach (var (x, z) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                Box(away + new Vector3(2.5f * x, 1.25f, 2.5f * z), new Vector3(x != 0 ? 0.1f : 5f, 2.5f, z != 0 ? 0.1f : 5f));
            Box(away + new Vector3(-1.4f, 0.21f, 0.6f), new Vector3(0.9f, 0.42f, 1.8f));
            Box(away + new Vector3(1.3f, 0.72f, 1.2f), new Vector3(1.2f, 0.04f, 0.8f));
            var eyes = new GameObject("Eyes").transform;
            m_Made.Add(eyes.gameObject);
            eyes.SetPositionAndRotation(away + new Vector3(0f, 1.6f, -1.6f), Quaternion.Euler(20f, 0f, 0f));
            Physics.SyncTransforms();
            var life = new GameObject("Bramble").AddComponent<BrambleLife>();
            m_Made.Add(life.gameObject);
            life.Initialize(Shape, Shader.Find("CardboardXR/Fur"), Shader.Find("CardboardXR/RoomObject"), Shader.Find("CardboardXR/ShadowCatcher"), eyes, null, () => null, 3);
            try
            {
                var walker = life.GetComponent<RoomWalker>();
                const float step = 1f / 30f;
                float time = 0f, walked = 0f, up = 0f, fastest = 0f;
                int visits = 0, leaps = 0;
                bool wasWith = false, wasUp = false;
                var last = life.transform.position;
                for (var i = 0; i < 600 * 30; i++)
                {
                    time += step;
                    life.Live(step, time);
                    if (walker.enabled)
                        walker.Step(step);
                    if (i % 15 == 0)
                        life.Move(15f * step, time);
                    if (!life.IsHere)
                        continue;
                    var at = life.transform.position - away;
                    Assert.Less(Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)), 2.45f, $"through a wall at {time:0} s");
                    Assert.That(at.y, Is.InRange(-0.02f, 1.1f), $"at {time:0} s, {life.Goal}");
                    var moved = (life.transform.position - last).magnitude;
                    last = life.transform.position;
                    if (i > 60)
                        fastest = Mathf.Max(fastest, moved / step);
                    if (!life.IsInTheAir)
                    {
                        // Its first step is from nowhere to here.
                        walked += i > 60 ? moved : 0f;
                        Assert.Less(Mathf.Min(Mathf.Abs(at.y), Mathf.Min(Mathf.Abs(at.y - 0.42f), Mathf.Abs(at.y - 0.74f))), 0.05f, $"on something at {time:0} s, {life.Goal}");
                    }
                    if (life.IsHigh)
                        up += step;
                    leaps += life.IsInTheAir && !wasUp ? 1 : 0;
                    wasUp = life.IsInTheAir;
                    if (life.IsWithUser && !wasWith)
                    {
                        visits++;
                        Assert.Less(new Vector2(at.x, at.z + 1.6f).magnitude, 1.7f, "in front of the user");
                    }
                    wasWith = life.IsWithUser;
                }
                TestContext.WriteLine($"walked {walked:0} m, {leaps} leaps, {up:0} s up high, {visits} visits, {fastest:0.0} m/s at most");
                Assert.Greater(walked, 15f);
                Assert.Greater(leaps, 6);
                Assert.Greater(up, 20f);
                Assert.Greater(visits, 2);
                Assert.Less(fastest, 7f, "no sudden jumps from place to place");
            }
            finally
            {
                Object.DestroyImmediate(life.gameObject);
            }
        }

        [Test]
        public void ItsShadowFallsOnWhatsUnderItAndStopsAtAnEdge()
        {
            var away = new Vector3(300f, 0f, -300f);
            Box(away + new Vector3(0f, -0.05f, 0f), new Vector3(4f, 0.1f, 4f));
            Box(away + new Vector3(0f, 0.2f, 0f), new Vector3(0.6f, 0.4f, 4f));
            Physics.SyncTransforms();
            using var shadow = new BrambleShadow(null, Shader.Find("CardboardXR/ShadowCatcher"));
            for (var i = 0; i < 30; i++)
                shadow.Update(away + 0.4f * Vector3.up, 0.4f, Vector3.down, i / 60f, null);
            var points = shadow.Mesh.vertices;
            var triangles = shadow.Mesh.triangles;
            Assert.Greater(triangles.Length, 300);
            for (var i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                Assert.Less(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - Mathf.Min(a.y, Mathf.Min(b.y, c.y)), 0.01f, "nothing across the edge");
                Assert.Greater(Vector3.Cross(b - a, c - a).y, 0f, "faces up");
            }
        }

        [Test]
        public void AJointBendsToWhereThePawIs()
        {
            var to = new Vector3(0.05f, -0.1f, 0.02f);
            var joint = BrambleBody.Reach(Vector3.zero, ref to, 0.08f, 0.07f, Vector3.back);
            Assert.AreEqual(0.08f, joint.magnitude, 1e-4f);
            Assert.AreEqual(0.07f, (to - joint).magnitude, 1e-4f);
            var far = new Vector3(0f, -1f, 0f);
            BrambleBody.Reach(Vector3.zero, ref far, 0.08f, 0.07f, Vector3.back);
            Assert.AreEqual(0.15f, far.magnitude, 1e-3f, "as far as it can");
        }
    }
}
