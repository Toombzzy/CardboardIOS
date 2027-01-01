using System.Collections.Generic;
using CardboardXR.Tracking;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class RoomMatchTests
    {
        // A box seen from inside or out, as a scan's grid of small triangles, and a room of them.
        sealed class Maker
        {
            readonly List<Vector3> m_Points = new();
            readonly List<int> m_Triangles = new();
            public readonly List<Bounds> Boxes = new();

            public Maker Box(Vector3 min, Vector3 max)
            {
                Boxes.Add(new Bounds((min + max) / 2f, max - min));
                for (var axis = 0; axis < 3; axis++)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    foreach (var side in new[] { min[axis], max[axis] })
                        Face(axis, u, v, side, min, max);
                }
                return this;
            }

            void Face(int axis, int u, int v, float side, Vector3 min, Vector3 max)
            {
                const float step = 0.06f;
                int across = Mathf.CeilToInt((max[u] - min[u]) / step), up = Mathf.CeilToInt((max[v] - min[v]) / step), first = m_Points.Count;
                for (var i = 0; i <= across; i++)
                {
                    for (var j = 0; j <= up; j++)
                    {
                        var p = Vector3.zero;
                        p[axis] = side;
                        p[u] = Mathf.Lerp(min[u], max[u], i / (float)across);
                        p[v] = Mathf.Lerp(min[v], max[v], j / (float)up);
                        m_Points.Add(p);
                        if (i == across || j == up)
                            continue;
                        var at = first + i * (up + 1) + j;
                        m_Triangles.AddRange(new[] { at, at + 1, at + up + 1, at + 1, at + up + 2, at + up + 1 });
                    }
                }
            }

            public RoomShape Shape(string id) => new(id, new RoomMesh(m_Points.ToArray(), m_Triangles.ToArray()));
        }

        static Maker Bedroom() => new Maker().Box(new Vector3(-2f, 0f, -1.7f), new Vector3(2f, 2.4f, 1.7f))
            .Box(new Vector3(-2f, 0f, -0.6f), new Vector3(0f, 0.55f, 0.9f)).Box(new Vector3(1.4f, 0f, -1.7f), new Vector3(2f, 2f, -0.7f))
            .Box(new Vector3(0.4f, 0f, 1.2f), new Vector3(1.6f, 0.75f, 1.7f));

        static Maker Lounge() => new Maker().Box(new Vector3(-2.6f, 0f, -2f), new Vector3(2.6f, 2.5f, 2f))
            .Box(new Vector3(-1f, 0f, 1.1f), new Vector3(1.2f, 0.8f, 2f)).Box(new Vector3(-2.6f, 0f, -1f), new Vector3(-2.2f, 1.2f, 0.6f))
            .Box(new Vector3(-0.4f, 0f, -0.3f), new Vector3(0.7f, 0.4f, 0.3f));

        // What the sensor sees from a place in the room, in the room's axes: the nearest surface along each ray, 1 cm out.
        static List<Vector3> Look(Maker room, Vector3 eye, float yaw, float pitch, System.Random random, int across = 28, int up = 20)
        {
            var points = new List<Vector3>();
            for (var i = 0; i < across; i++)
            {
                for (var j = 0; j < up; j++)
                {
                    var way = Quaternion.Euler(pitch, yaw, 0f) * new Vector3((i / (across - 1f) - 0.5f) * 1.4f, (j / (up - 1f) - 0.5f) * 1.05f, 1f).normalized;
                    var nearest = float.PositiveInfinity;
                    for (var b = 0; b < room.Boxes.Count; b++)
                    {
                        // The first box is the walls, seen from inside.
                        Vector3 min = room.Boxes[b].min, max = room.Boxes[b].max;
                        float enter = float.NegativeInfinity, leave = float.PositiveInfinity;
                        for (var axis = 0; axis < 3; axis++)
                        {
                            float p = (min[axis] - eye[axis]) / way[axis], q = (max[axis] - eye[axis]) / way[axis];
                            enter = Mathf.Max(enter, Mathf.Min(p, q));
                            leave = Mathf.Min(leave, Mathf.Max(p, q));
                        }
                        var far = b == 0 ? leave : enter;
                        if (far > 0f && (b == 0 || enter < leave))
                            nearest = Mathf.Min(nearest, far);
                    }
                    points.Add(eye + way * (nearest + ((float)random.NextDouble() - 0.5f) * 0.02f));
                }
            }
            return points;
        }

        static List<Vector3> LookAround(Maker room, Pose roomInSession, float arc = 220f)
        {
            var random = new System.Random(5);
            var seen = new RoomGlimpses();
            for (var yaw = 0f; yaw <= arc; yaw += 20f)
            {
                var points = Look(room, new Vector3(0.5f, 1.5f, -0.2f), yaw, yaw % 40f < 1f ? 25f : 5f, random)
                    .ConvertAll(p => roomInSession.position + roomInSession.rotation * p);
                seen.Add(points, yaw, 1f);
            }
            Assert.IsTrue(seen.IsEnough(2f));
            Assert.IsFalse(seen.IsEnough(100f));
            return seen.Points(2f);
        }

        static readonly Pose k_Room = new(new Vector3(1.3f, -1.45f, 2.2f), Quaternion.Euler(0f, 133f, 0f));

        static void AssertNear(Pose expected, Pose actual, float meters, float degrees)
        {
            Assert.Less(Vector3.Distance(expected.position, actual.position), meters);
            Assert.Less(Mathf.Abs(RoomMatch.Heading(expected.rotation * Quaternion.Inverse(actual.rotation))), degrees);
        }

        [Test]
        public void AKnownRoomIsOnlyFoundAgainForCertain()
        {
            Assert.IsTrue(RoomFinder.IsCertain(0.74f, false, 1, 0f, 0f, false), "the first time anything clear will do");
            Assert.IsFalse(RoomFinder.IsCertain(0.74f, true, 1, 0.3f, 2f, false), "the windows went nearly there, and then again");
            Assert.IsFalse(RoomFinder.IsCertain(0.9f, true, 1, 0.3f, 2f, false), "one look is never enough to move them");
            Assert.IsTrue(RoomFinder.IsCertain(0.9f, true, 2, 0.3f, 2f, false));
            Assert.IsTrue(RoomFinder.IsCertain(0.74f, true, 4, 0.3f, 2f, false), "there again and again, and near");
            // Across the room, or turned: a place that only looks alike.
            Assert.IsFalse(RoomFinder.IsCertain(0.74f, true, 50, 2.5f, 0f, false));
            Assert.IsFalse(RoomFinder.IsCertain(0.74f, true, 50, 0.2f, 180f, false));
            Assert.IsFalse(RoomFinder.IsCertain(0.9f, true, 3, 2.5f, 0f, false));
            Assert.IsTrue(RoomFinder.IsCertain(0.9f, true, 4, 2.5f, 0f, false));
            Assert.IsTrue(RoomFinder.IsCertain(0.74f, true, 2, 2.5f, 0f, true), "the user asked for it");
            // What the logs had while AR went on tracking: 38 cm is AR's mistake, 13 cm it putting itself right.
            Assert.IsTrue(HeadPoseFusion.IsDoubtful(0.376f * Vector3.right, 0f));
            Assert.IsFalse(HeadPoseFusion.IsDoubtful(0.129f * Vector3.right, 0f));
            // The head may have gone that far in a second that nobody saw it.
            Assert.IsFalse(HeadPoseFusion.IsDoubtful(0.376f * Vector3.right, 1f));
            Assert.IsTrue(HeadPoseFusion.IsDoubtful(1.4f * Vector3.right, 1f), "across the room");
            // And the turn after the phone's sensors failed.
            Assert.IsTrue(HeadPoseFusion.IsDoubtfulTurn(-28.2f, 1.8f));
            Assert.IsFalse(HeadPoseFusion.IsDoubtfulTurn(2f, 0.5f), "the gyroscope's drift");
        }

        [Test]
        public void ItFindsWhichRoomItsInAndWhere()
        {
            var points = LookAround(Bedroom(), k_Room);
            var results = RoomMatch.Search(Lounge().Shape("lounge"), points);
            results.AddRange(RoomMatch.Search(Bedroom().Shape("bedroom"), points));
            Assert.IsTrue(RoomMatch.TryChoose(results, out var best, out var why), why);
            Assert.AreEqual("bedroom", best.Id);
            AssertNear(k_Room, best.Room, 0.03f, 0.5f);
        }

        [Test]
        public void ARoomThatWasntScannedIsNotTakenForOneThatWas()
        {
            var points = LookAround(Bedroom(), k_Room);
            Assert.IsFalse(RoomMatch.TryChoose(RoomMatch.Search(Lounge().Shape("lounge"), points), out _, out var why), why);
        }

        [Test]
        public void AnEmptyBoxLooksTheSameBothWaysAroundSoItsNotGuessed()
        {
            var room = new Maker().Box(new Vector3(-2f, 0f, -1.5f), new Vector3(2f, 2.4f, 1.5f));
            Assert.IsFalse(RoomMatch.TryChoose(RoomMatch.Search(room.Shape("box"), LookAround(room, k_Room, 340f)), out _, out var why), why);
        }

        [Test]
        public void OneLookPutsASmallDriftRight()
        {
            var points = Look(Bedroom(), new Vector3(0.5f, 1.5f, -0.2f), 230f, 20f, new System.Random(2))
                .ConvertAll(p => k_Room.position + k_Room.rotation * p);
            var drifted = new Pose(k_Room.position + new Vector3(0.06f, 0.02f, -0.05f), k_Room.rotation * Quaternion.Euler(0f, 1.5f, 0f));
            var found = RoomMatch.Refine(Bedroom().Shape("bedroom"), points, drifted);
            Assert.Greater(found.Share, 0.85f);
            AssertNear(k_Room, found.Room, 0.015f, 0.4f);
        }

        [Test]
        public void ItFollowsAMinuteOfDriftWithoutJitter()
        {
            var shape = Bedroom().Shape("bedroom");
            var random = new System.Random(4);
            var eye = new Vector3(0.5f, 1.5f, -0.2f);
            var fix = new RoomFix();
            fix.Set(k_Room);
            float worst = 0f, jump = 0f;
            var last = eye;
            for (var second = 1; second <= 60; second++)
            {
                // AR's space slides 6 cm and turns 2 degrees, while the user looks around.
                var room = new Pose(k_Room.position + new Vector3(0.001f, 0f, 0.0005f) * second, k_Room.rotation * Quaternion.Euler(0f, second / 30f, 0f));
                var points = Look(Bedroom(), eye, second * 37f, second % 3 * 12f, random).ConvertAll(p => room.position + room.rotation * p);
                var found = RoomMatch.Refine(shape, points, fix.Room);
                Assert.IsFalse(fix.Add(found.Room, found.Share, room.position + room.rotation * eye), "no jump");
                // Where the user would be taken to be in the room.
                var back = RoomMatch.Inverse(fix.Room);
                var at = back.position + back.rotation * (room.position + room.rotation * eye);
                worst = Mathf.Max(worst, Vector3.Distance(eye, at));
                jump = Mathf.Max(jump, Vector3.Distance(last, at));
                last = at;
            }
            Assert.Less(worst, 0.02f);
            Assert.Less(jump, 0.01f);
            AssertNear(new Pose(k_Room.position + new Vector3(0.06f, 0f, 0.03f), k_Room.rotation * Quaternion.Euler(0f, 2f, 0f)), fix.Room, 0.04f, 0.5f);
        }

        [Test]
        public void ABareWallSaysNothingOfAlongIt()
        {
            var room = new Maker().Box(new Vector3(-4f, 0f, -2f), new Vector3(4f, 2.4f, 2f));
            // Straight at the far wall, near enough to see only it.
            var points = Look(room, new Vector3(0f, 1.2f, 0.9f), 0f, 0f, new System.Random(3));
            var found = RoomMatch.Refine(room.Shape("long"), points, new Pose(new Vector3(0.05f, 0f, 0.05f), Quaternion.identity));
            Assert.AreEqual(0f, found.Room.position.z, 0.01f, "toward the wall it's put right");
            Assert.AreEqual(0.05f, found.Room.position.x, 0.015f, "along it it's left alone");
        }

        [Test]
        public void SmallFixesAreTakenInSlowlyAndBigOnesOnlyOnceTheyAgree()
        {
            var fix = new RoomFix();
            fix.Set(k_Room);
            var eyes = new Vector3(0.4f, 0f, 1f);
            var near = new Pose(k_Room.position + Vector3.right * 0.04f, k_Room.rotation);
            fix.Add(near, 0.9f, eyes);
            Assert.AreEqual(0.01f, Vector3.Distance(k_Room.position, fix.Room.position), 1e-3f);
            fix.Set(k_Room);
            var far = new Pose(k_Room.position + Vector3.right * 0.5f, k_Room.rotation);
            Assert.IsFalse(fix.Add(far, 0.9f, eyes));
            Assert.IsFalse(fix.Add(new Pose(k_Room.position + Vector3.forward, k_Room.rotation), 0.9f, eyes), "another way");
            Assert.IsFalse(fix.Add(far, 0.9f, eyes));
            Assert.IsFalse(fix.Add(far, 0.9f, eyes));
            AssertNear(k_Room, fix.Room, 1e-3f, 0.05f);
            Assert.IsTrue(fix.Add(far, 0.9f, eyes));
            AssertNear(far, fix.Room, 1e-3f, 0.05f);
            // With little more than half of it fitting, there may be a better place still.
            fix.Set(k_Room);
            for (var i = 0; i < 20; i++)
                Assert.IsFalse(fix.Add(far, 0.6f, eyes));
            AssertNear(k_Room, fix.Room, 1e-3f, 0.05f);
            Assert.IsTrue(fix.IsLost, "so it's looked for again");
        }

        [Test]
        public void WalkingOutOfTheScannedRoomDoesntTakeTheWindowsAlongOverAndOver()
        {
            var fix = new RoomFix();
            fix.Set(k_Room);
            var eyes = new Vector3(0.4f, 0f, 1f);
            // The scan seems to fit somewhere else every few seconds, as a room that wasn't scanned does.
            var jumps = 0;
            for (var second = 0; second < 40; second++)
                jumps += fix.Add(new Pose(k_Room.position + Vector3.right * (0.5f * (1 + second / 5)), k_Room.rotation), 0.9f, eyes) ? 1 : 0;
            Assert.AreEqual(1, jumps, "once may be right, and again and again isn't");
            // One that stays is still believed.
            var there = new Pose(k_Room.position + Vector3.back * 2f, k_Room.rotation);
            var tries = 0;
            while (!fix.Add(there, 0.9f, eyes) && tries < 30)
                tries++;
            Assert.Less(tries, 30);
            AssertNear(there, fix.Room, 1e-3f, 0.05f);
        }

        [Test]
        public void TheDotGoesAsFarAsTheRoomIsThere()
        {
            // A pixel's way through the camera and back.
            var (center, focal, across, down) = (new Vector2(960f, 720f), new Vector2(1400f, 1400f), new Vector2(-1f, 0f), new Vector2(0f, 1f));
            var pixel = new Vector2(1100f, 500f);
            Assert.IsTrue(RoomFinder.TryToPixel(RoomFinder.FromCamera(pixel, 2.5f, center, focal, across, down), center, focal, across, down, out var back));
            Assert.AreEqual(0f, Vector2.Distance(pixel, back), 0.01f);
            Assert.IsFalse(RoomFinder.TryToPixel(Vector3.back, center, focal, across, down, out _));
            // At an edge it's one of the two and not in between, and a surface's own wavering doesn't move it.
            Assert.AreEqual(3f, RoomAhead.Middle(new[] { 3f, 1f, 3.01f, 1.01f, 3f, 99f, 99f }, 5), 0.02f);
            Assert.AreEqual(2f, RoomAhead.Steady(2f, 2.05f));
            Assert.AreEqual(2.2f, RoomAhead.Steady(2f, 2.2f));
            Assert.AreEqual(2f, RoomAhead.Steady(0f, 2f));
        }

        [Test]
        public void JustFoundItIsPutRightWithinASecond()
        {
            var shape = Bedroom().Shape("bedroom");
            var random = new System.Random(7);
            var eye = new Vector3(0.5f, 1.5f, -0.2f);
            // Four quick checks after a search that was 8 cm and 2 degrees off.
            var fix = new RoomFix();
            fix.Set(new Pose(k_Room.position + new Vector3(0.07f, 0.01f, -0.04f), k_Room.rotation * Quaternion.Euler(0f, 2f, 0f)));
            for (var i = 0; i < 4; i++)
            {
                var points = Look(Bedroom(), eye, 200f + i * 15f, 15f, random).ConvertAll(p => k_Room.position + k_Room.rotation * p);
                var found = RoomMatch.Refine(shape, points, fix.Room);
                fix.Add(found.Room, found.Share, k_Room.position + k_Room.rotation * eye, true);
            }
            AssertNear(k_Room, fix.Room, 0.02f, 0.3f);
        }

        [Test]
        public void WhatDoesntFitIsNotBelievedAndInTheEndItsLost()
        {
            var fix = new RoomFix();
            fix.Set(k_Room);
            for (var i = 0; i < 12; i++)
            {
                Assert.IsFalse(fix.IsLost);
                fix.Add(Pose.identity, 0.3f, Vector3.zero);
            }
            Assert.IsTrue(fix.IsLost);
            AssertNear(k_Room, fix.Room, 1e-3f, 0.05f);
        }

        [Test]
        public void APixelsDepthIsPutWhereTheScreenShowsIt()
        {
            // ARKit's landscape image as it is on a landscape screen: right is right and down is down.
            var at = RoomFinder.FromCamera(new Vector2(1500f, 300f), 2f, new Vector2(1000f, 700f), new Vector2(1000f, 1000f), Vector2.right, Vector2.down);
            Assert.Less(Vector3.Distance(new Vector3(1f, 0.8f, 2f), at), 1e-4f);
            var room = HeadPoseFusion.RoomFrom(new Pose(k_Room.position + k_Room.rotation * Vector3.one, k_Room.rotation), Vector3.one);
            AssertNear(k_Room, room, 1e-4f, 0.01f);
        }

        [Test]
        public void ASteadyPointLosesItsTrembleAndTrailsAMovementByMillimeters()
        {
            var random = new System.Random(1);
            double Noise() => (random.NextDouble() + random.NextDouble() - 1) * 0.0025;
            var steady = new SteadyPoint();
            double before = 0, after = 0, lastRaw = 0, lastShown = 0;
            for (var i = 0; i < 600; i++)
            {
                var raw = Noise();
                var shown = steady.Update((i + 1) * 16_666_667L, new Vector3d(raw, 0, 0)).x;
                if (i > 60)
                {
                    before += (raw - lastRaw) * (raw - lastRaw);
                    after += (shown - lastShown) * (shown - lastShown);
                }
                lastRaw = raw;
                lastShown = shown;
            }
            Assert.Less(System.Math.Sqrt(after), System.Math.Sqrt(before) / 8);
            for (var i = 0; i < 60; i++)
            {
                var at = i * 0.02;
                var shown = steady.Update((601 + i) * 16_666_667L, new Vector3d(at, 0, 0)).x;
                Assert.LessOrEqual(System.Math.Abs(shown - at), SteadyPoint.k_Leash + 1e-9);
            }
        }
    }
}
