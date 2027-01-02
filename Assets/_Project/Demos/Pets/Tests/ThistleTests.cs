using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CardboardXR.Stereo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Bone = CardboardXR.Demos.Pets.ThistleShape.Bone;
using Object = UnityEngine.Object;

namespace CardboardXR.Demos.Pets.Tests
{
    public class ThistleTests
    {
        static ThistleShape s_Shape;
        static ThistleShape Shape => s_Shape ??= ThistleShape.Make();
        readonly List<Object> m_Made = new();

        [TearDown]
        public void CleanUp()
        {
            foreach (var made in m_Made)
                Object.DestroyImmediate(made);
            m_Made.Clear();
        }

        [Test]
        public void EveryFeatherHangsOnABone()
        {
            Assert.Less(Shape.Points.Count, 40000);
            Assert.Greater(Shape.Feathers, 600);
            var bounds = default(Bounds);
            for (var i = 0; i < Shape.Points.Count; i++)
            {
                var weight = Shape.Weights[i];
                Assert.AreEqual(1f, weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3, 1e-3f);
                Assert.AreEqual(1f, Shape.Normals[i].magnitude, 1e-3f);
                Assert.IsFalse(float.IsNaN(Shape.Points[i].x + Shape.Points[i].y + Shape.Points[i].z));
                // Its feathers are made in another pose than it stands in.
                if ((Bone)weight.boneIndex0 is Bone.LeftToes or Bone.RightToes)
                    bounds = i == 0 || bounds.size == Vector3.zero ? new Bounds(Shape.Points[i], 1e-5f * Vector3.one) : Grown(bounds, Shape.Points[i]);
            }
            Assert.AreEqual(0f, bounds.min.y, 0.003f, "its feet are on the ground");
            foreach (var i in Shape.Triangles)
                Assert.That(i, Is.InRange(0, Shape.Points.Count - 1));
        }

        static Bounds Grown(Bounds bounds, Vector3 by)
        {
            bounds.Encapsulate(by);
            return bounds;
        }

        ThistleBody Body(out Transform root)
        {
            root = new GameObject("Thistle").transform;
            m_Made.Add(root.gameObject);
            return new ThistleBody(root, Shape, Shader.Find("CardboardXR/Feather"), Shader.Find("CardboardXR/RoomObject"));
        }

        // Nothing of it, down to the last feather, goes into what it stands on.
        [Test]
        public void WhateverItDoesItStaysAboveTheGround([Values] BirdAct act)
        {
            if (act == BirdAct.Fly)
                Assert.Ignore("there's no ground then");
            using var body = Body(out _);
            for (var i = 0; i < 60; i++)
                body.Update(1f / 60f, 0f, null);
            body.Act = act;
            var mesh = new Mesh();
            m_Made.Add(mesh);
            var points = new List<Vector3>();
            for (var i = 0; i < 300; i++)
            {
                body.Update(1f / 60f, 0f, new Vector3(1f, 1f, 1f));
                if (i % 15 != 0)
                    continue;
                ((SkinnedMeshRenderer)body.Skin).BakeMesh(mesh, true);
                mesh.GetVertices(points);
                float low = 1f, high = 0f;
                foreach (var point in points)
                {
                    low = Mathf.Min(low, point.y);
                    high = Mathf.Max(high, point.y);
                }
                Assert.Greater(low, -0.0015f, $"{act} at {i / 60f:F2} s");
                // Also if something is no number.
                Assert.That(high, Is.InRange(0.1f, 0.34f), $"{act} at {i / 60f:F2} s");
            }
        }

        // What makes walking look real: a foot on the ground stays where it is while the bird goes on over it.
        [TestCase(0.08f)]
        [TestCase(ThistleLife.k_Walk)]
        public void NoFootSlidesWhileItWalks(float speed)
        {
            using var body = Body(out var root);
            const float step = 1f / 60f;
            for (var i = 0; i < 60; i++)
                Walk();
            var ground = ThistleShape.Foot.y + 0.0015f;
            var before = new Vector3[2];
            float slid = 0f, lifted = 0f;
            int standing = 0, neither = 0;
            for (var i = 0; i < 360; i++)
            {
                for (var foot = 0; foot < 2; foot++)
                    before[foot] = root.TransformPoint(body.FootAt(foot));
                Walk();
                var stands = 0;
                for (var foot = 0; foot < 2; foot++)
                {
                    var now = root.TransformPoint(body.FootAt(foot));
                    lifted = Mathf.Max(lifted, now.y);
                    if (now.y > ground || before[foot].y > ground)
                        continue;
                    stands++;
                    standing++;
                    slid += PetParts.Flat(now - before[foot]).magnitude;
                }
                neither += stands == 0 ? 1 : 0;
            }
            TestContext.WriteLine($"{slid / standing / step * 100f:F2} cm/s, lifted {lifted * 1000f:F0} mm, {standing} of 720 standing, {neither} times neither");
            Assert.Greater(standing, 330);
            Assert.Less(slid / standing / step, 0.12f * speed, "meters a second, of a foot that stands");
            Assert.Greater(lifted, 0.012f);

            void Walk()
            {
                root.position += speed * step * Vector3.forward;
                body.Update(step, speed, null);
            }
        }

        [Test]
        public void ItsWayThroughTheAirIsSmooth()
        {
            var from = new Vector3(0f, 0f, 0f);
            var to = new Vector3(1.6f, 0.75f, 1.1f);
            foreach (var higher in new[] { 0f, 0.4f })
            {
                var path = FlightPath.Over(from, to, higher);
                Assert.Less((path.At(0f) - from).magnitude, 1e-3f);
                Assert.Less((path.At(path.Length) - to).magnitude, 1e-3f);
                Assert.Less(path.Length, 1.9f * (to - from).magnitude);
                float time = 0f, far = 0f, fastest = 0f;
                var last = path.WayAt(0f);
                while (far < path.Length - 0.004f)
                {
                    var speed = path.SpeedAt(far);
                    fastest = Mathf.Max(fastest, speed);
                    far += speed / 60f;
                    time += 1f / 60f;
                    var way = path.WayAt(far);
                    Assert.Less(Vector3.Angle(last, way), 15f, $"a bend of this much in one frame, {far:F2} of {path.Length:F2} m");
                    last = way;
                    Assert.Less(time, 6f);
                }
                Assert.Less(path.SpeedAt(path.Length), 0.8f, "it comes down gently");
                Assert.Greater(fastest, 1.3f);
                Assert.LessOrEqual(fastest, FlightPath.k_Cruise);
                Assert.AreEqual(1f, path.BrakeAt(path.Length), 1e-3f);
                Assert.AreEqual(0f, path.BrakeAt(path.Length - 0.6f), 1e-3f);
            }
        }

        [Test]
        public void ItLivesAsAParrotDoes()
        {
            var mind = new ThistleMind(5);
            var did = new Dictionary<BirdGoal, int>();
            var high = false;
            float time = 0f, lastVisit = 0f, longest = 0f, onFloor = 0f;
            while (time < 7200f)
            {
                var goal = mind.Next(high);
                did[goal] = did.GetValueOrDefault(goal) + 1;
                if (goal == BirdGoal.Visit)
                {
                    longest = Mathf.Max(longest, time - lastVisit);
                    lastVisit = time;
                }
                if (goal is BirdGoal.Fly or BirdGoal.Lap)
                    high = true;
                else if (goal == BirdGoal.Visit)
                    high = false;
                var seconds = goal is BirdGoal.Fly or BirdGoal.Lap ? 4f : mind.Seconds;
                onFloor += high ? 0f : seconds;
                mind.Pass(seconds);
                time += seconds;
            }
            TestContext.WriteLine(string.Join(", ", did) + $", {onFloor / time:P0} of the time low, {longest:F0} s between visits at most");
            foreach (BirdGoal goal in Enum.GetValues(typeof(BirdGoal)))
                Assert.Greater(did.GetValueOrDefault(goal), 5, $"{goal} in two hours");
            Assert.That(did[BirdGoal.Visit], Is.InRange(45, 130), "a visit every minute or two");
            Assert.Less(longest, 220f);
            mind.Call();
            Assert.AreEqual(BirdGoal.Visit, mind.Next(true));
            mind.Startle();
            Assert.AreEqual(BirdGoal.Fly, mind.Next(false), "a cat came too near");
            Assert.AreEqual(BirdGoal.Watch, mind.Next(false, did: false), "nowhere to go");
        }

        GameObject Box(Vector3 middle, Vector3 size)
        {
            var box = new GameObject("Box", typeof(BoxCollider)) { layer = RoomSurfaces.k_RoomLayer };
            box.transform.position = middle;
            box.GetComponent<BoxCollider>().size = size;
            m_Made.Add(box);
            return box;
        }

        // Five meters by five, with a sofa and a table.
        Transform Room(Vector3 away)
        {
            Box(away + new Vector3(0f, -0.05f, 0f), new Vector3(5f, 0.1f, 5f));
            foreach (var (x, z) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                Box(away + new Vector3(2.5f * x, 1.25f, 2.5f * z), new Vector3(x != 0 ? 0.1f : 5f, 2.5f, z != 0 ? 0.1f : 5f));
            Box(away + new Vector3(0f, 2.55f, 0f), new Vector3(5f, 0.1f, 5f));
            Box(away + new Vector3(-1.4f, 0.21f, 0.6f), new Vector3(0.9f, 0.42f, 1.8f));
            Box(away + new Vector3(1.3f, 0.72f, 1.2f), new Vector3(1.2f, 0.04f, 0.8f));
            var eyes = new GameObject("Eyes").transform;
            m_Made.Add(eyes.gameObject);
            eyes.SetPositionAndRotation(away + new Vector3(0f, 1.6f, -1.6f), Quaternion.Euler(20f, 0f, 0f));
            Physics.SyncTransforms();
            return eyes;
        }

        ThistleLife Bird(Transform eyes, int seed)
        {
            var life = new GameObject("Thistle").AddComponent<ThistleLife>();
            m_Made.Add(life.gameObject);
            life.Initialize(Shape, Shader.Find("CardboardXR/Feather"), Shader.Find("CardboardXR/RoomObject"), Shader.Find("CardboardXR/ShadowCatcher"), eyes, null, () => null, seed);
            return life;
        }

        // Ten minutes in a room, as fast as the computer goes.
        [Test]
        public void ItFliesAroundARoomAndThroughNothing()
        {
            var away = new Vector3(300f, 0f, 600f);
            var eyes = Room(away);
            var life = Bird(eyes, 3);
            try
            {
                var walker = life.GetComponent<RoomWalker>();
                const float step = 1f / 30f;
                float time = 0f, walked = 0f, up = 0f, fastest = 0f, air = 0f;
                int visits = 0, flights = 0, hits = 0;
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
                    Assert.Less(Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)), 2.44f, $"through a wall at {time:0} s");
                    Assert.That(at.y, Is.InRange(-0.02f, 2.3f), $"at {time:0} s, {life.Goal}");
                    var moved = (life.transform.position - last).magnitude;
                    last = life.transform.position;
                    if (i > 60)
                        fastest = Mathf.Max(fastest, moved / step);
                    if (life.IsInTheAir)
                    {
                        air += step;
                        // Its body, in anything.
                        hits += Physics.CheckSphere(life.transform.position + 0.1f * Vector3.up, 0.05f, 1 << RoomSurfaces.k_RoomLayer) ? 1 : 0;
                    }
                    else
                    {
                        walked += i > 60 ? moved : 0f;
                        Assert.Less(Mathf.Min(Mathf.Abs(at.y), Mathf.Min(Mathf.Abs(at.y - 0.42f), Mathf.Abs(at.y - 0.74f))), 0.05f, $"on something at {time:0} s, {life.Goal}");
                    }
                    if (life.IsHigh)
                        up += step;
                    flights += life.IsInTheAir && !wasUp ? 1 : 0;
                    wasUp = life.IsInTheAir;
                    if (life.IsWithUser && !wasWith)
                    {
                        visits++;
                        Assert.Less(PetParts.Flat(life.transform.position - eyes.position).magnitude, 1.5f, "near the user");
                    }
                    wasWith = life.IsWithUser;
                }
                TestContext.WriteLine($"{flights} flights, {air:0} s in the air, walked {walked:0.0} m, {up:0} s up high, {visits} visits, {fastest:0.0} m/s at most, in something for {hits} frames");
                Assert.AreEqual(0, hits, "frames in the air with its body in something");
                Assert.Greater(flights, 15);
                Assert.Greater(walked, 1f);
                Assert.Greater(up, 150f, "it likes to sit high");
                Assert.Greater(visits, 2);
                Assert.Less(fastest, 2.6f, "no sudden jumps from place to place");
            }
            finally
            {
                Object.DestroyImmediate(life.gameObject);
            }
        }

        // The two of them in one room, for five minutes.
        [Test]
        public void ItAndTheCatGetAlong()
        {
            var away = new Vector3(300f, 0f, 900f);
            var eyes = Room(away);
            var bird = Bird(eyes, 4);
            var cat = new GameObject("Bramble").AddComponent<BrambleLife>();
            m_Made.Add(cat.gameObject);
            cat.Initialize(BrambleShape.Make(), Shader.Find("CardboardXR/Fur"), Shader.Find("CardboardXR/RoomObject"), Shader.Find("CardboardXR/ShadowCatcher"), eyes, null, () => null, 6);
            var both = new Pet[] { bird, cat };
            try
            {
                const float step = 1f / 30f;
                float time = 0f, nearest = 9f;
                int together = 0, overlaps = 0;
                foreach (var pet in both)
                    pet.Everyone = both;
                for (var i = 0; i < 300 * 30; i++)
                {
                    time += step;
                    foreach (var pet in both)
                    {
                        pet.Live(step, time);
                        if (pet.GetComponent<RoomWalker>() is { enabled: true } walker)
                            walker.Step(step);
                        if (i % 15 == 0)
                            pet.Move(15f * step, time);
                    }
                    if (!bird.IsHere || !cat.IsHere || bird.IsInTheAir || cat.IsInTheAir)
                        continue;
                    together++;
                    var far = bird.transform.position - cat.transform.position;
                    if (Mathf.Abs(far.y) > 0.2f)
                        continue;
                    nearest = Mathf.Min(nearest, far.magnitude);
                    overlaps += far.magnitude < 0.16f ? 1 : 0;
                }
                TestContext.WriteLine($"{together * step:0} s both on their feet, {nearest:0.00} m apart at least, in each other for {overlaps * step:0.0} s");
                Assert.Greater(together * step, 200f);
                Assert.Less(overlaps * step, 1f);
            }
            finally
            {
                Object.DestroyImmediate(bird.gameObject);
                Object.DestroyImmediate(cat.gameObject);
            }
        }

        [Test]
        public void ItsButtonSaysWhatItDoes()
        {
            Assert.AreEqual("Pick to bring in", PetsDemo.Words(false, false, true, false, "Flying"));
            StringAssert.Contains("again", PetsDemo.Words(true, true, false, false, ""));
            Assert.AreEqual("On the way…", PetsDemo.Words(true, false, false, false, ""));
            StringAssert.Contains("floor", PetsDemo.Words(true, false, true, false, ""));
            Assert.AreEqual("Flying", PetsDemo.Words(true, false, true, true, "Flying"));
            foreach (BirdGoal goal in Enum.GetValues(typeof(BirdGoal)))
            {
                Assert.IsNotEmpty(ThistleMind.Words(goal, true));
                Assert.Less(ThistleMind.Words(goal, false).Length, 26, "it fits under the face");
            }
        }

        // Something wrong with one of them may not come back every frame, nor leave half an animal in the room.
        [Test]
        public void OneThatCantComeSaysSoOnceAndCanBeAskedAgain()
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var core = new GameObject("Core") { hideFlags = HideFlags.DontSave }.AddComponent<CoreServices>();
            var pets = new GameObject("Pets").AddComponent<PetsDemo>();
            object Call(string name, params object[] with) => typeof(PetsDemo).GetMethod(name, any).Invoke(pets, with);
            try
            {
                // Without its shaders none can be made.
                typeof(PetsDemo).GetField("m_Core", any).SetValue(pets, core);
                Call("BuildPanel");
                var thistle = ((System.Collections.IList)typeof(PetsDemo).GetField("m_Kinds", any).GetValue(pets))[1];
                T Of<T>(string name) => (T)thistle.GetType().GetField(name, any).GetValue(thistle);
                for (var tries = 0; tries < 2; tries++)
                {
                    Call(tries == 0 ? "Put" : "Pick", tries == 0 ? new[] { thistle, true } : new[] { thistle });
                    Of<Task>("Shape").Wait();
                    // A second one would fail this.
                    LogAssert.Expect(LogType.Error, new Regex("Thistle couldn't come"));
                    for (var i = 0; i < 5; i++)
                        Call("Update");
                    Assert.IsNull(Of<Pet>("Life"));
                    Assert.IsNull(Object.FindAnyObjectByType<ThistleLife>(FindObjectsInactive.Include));
                    Assert.IsTrue(Of<Task>("Shape").IsFaulted);
                    var doing = Of<Component>("Doing");
                    Assert.AreEqual("Couldn't come: pick again", doing.GetType().GetProperty("text").GetValue(doing));
                }
            }
            finally
            {
                Object.DestroyImmediate(pets.gameObject);
                Object.DestroyImmediate(core.gameObject);
            }
        }
    }
}
