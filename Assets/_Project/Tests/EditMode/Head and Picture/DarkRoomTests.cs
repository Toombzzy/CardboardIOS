using CardboardXR.Hands;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class DarkRoomTests
    {
        const float k_Lit = 5f;
        const float k_Dark = 70f;

        static void Run(LightLevel level, float needed, float seconds, bool allowed = false, float under = 0f)
        {
            for (var t = 0f; t < seconds; t += 0.25f)
                level.Update(needed, under, allowed, 0.25f);
        }

        [Test]
        public void ItsDarkOnceItStaysSo()
        {
            var level = new LightLevel();
            Run(level, k_Lit, 5f);
            Run(level, k_Dark, 0.5f);
            Assert.IsFalse(level.IsDark, "a hand over the lens");
            Run(level, k_Lit, 1f);
            Run(level, k_Dark, LightLevel.k_DarkSeconds + 0.25f);
            Assert.IsTrue(level.IsDark);
            Assert.IsFalse(level.WantsLight, "the user hasn't allowed it");
            Run(level, 30f, 10f);
            Assert.IsTrue(level.IsDark, "in between it stays as it was");
            Run(level, k_Lit, LightLevel.k_LightSeconds + 0.25f);
            Assert.IsFalse(level.IsDark);
        }

        [Test]
        public void APictureThatStaysTooDarkIsDarkToo()
        {
            var level = new LightLevel();
            Run(level, 30f, 3f, under: 1.5f);
            Assert.IsTrue(level.IsDark);
        }

        [Test]
        public void TheLightComesOnWithoutBlinking()
        {
            var level = new LightLevel();
            Run(level, k_Dark, 3f, true);
            Assert.IsTrue(level.WantsLight);
            // The room looks lit by it, and a wall that comes near very much so.
            Run(level, 10f, 100f, true);
            Assert.IsTrue(level.WantsLight && level.IsDark);
            Run(level, 1f, 1f, true);
            Run(level, 10f, 5f, true);
            Assert.IsTrue(level.WantsLight);
            Run(level, 1f, 4f, true);
            Assert.IsFalse(level.WantsLight || level.IsDark, "somebody turned on a lamp");
            Run(level, k_Dark, 3f, true);
            Run(level, 10f, 0.25f, false);
            Assert.IsFalse(level.WantsLight, "switched off in the settings");
        }

        [Test]
        public void ApplesModelGetsTheSameBrightness()
        {
            Assert.AreEqual(0f, HandVision.Stops(1.5f));
            Assert.AreEqual(4.4f, HandVision.Stops(4f), 0.01f);
            Assert.LessOrEqual(HandVision.Stops(12f), 6f);
        }

        [Test]
        public void SofteningTakesOutGrainAndNotTheLight()
        {
            const int size = 64;
            var pixels = new byte[size * size * 4];
            var random = new System.Random(5);
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = (byte)(10 + random.Next(-4, 5));
            using var image = new NativeArray<byte>(pixels, Allocator.TempJob);
            var region = new HandRegion { center = new Vector2(32f, 32f), size = 40f, rotation = 0.4f };
            var output = new float[64 * 64 * 3];
            ImageSampler.SampleRegion(image, size, size, region, 64, output);
            var grain = Spread(output, out var middle);
            ImageSampler.SampleRegion(image, size, size, region, 64, output, true);
            // Each is brightened to its own brightest tenth.
            var left = Spread(output, out var softMiddle);
            Assert.Less(left / softMiddle, 0.65f * grain / middle);
        }

        static float Spread(float[] values, out float mean)
        {
            mean = 0f;
            foreach (var value in values)
                mean += value / values.Length;
            var sum = 0f;
            foreach (var value in values)
                sum += (value - mean) * (value - mean) / values.Length;
            return Mathf.Sqrt(sum);
        }

        [Test]
        public void AfterALossTheRoomIsLookedForSooner()
        {
            int UntilLost(bool doubt)
            {
                var fix = new RoomFix();
                fix.Set(Pose.identity);
                if (doubt)
                    fix.Doubt();
                var checks = 0;
                for (; !fix.IsLost && checks < 50; checks++)
                    fix.Add(Pose.identity, 0.2f, Vector3.zero, true);
                return checks;
            }
            Assert.AreEqual(RoomFix.k_ToLoseInDoubt, UntilLost(true));
            Assert.Greater(UntilLost(false), RoomFix.k_ToLoseInDoubt);
            // It's still where it was: nothing to look for.
            var same = new RoomFix();
            same.Doubt();
            same.Add(Pose.identity, 0.9f, Vector3.zero, true);
            Assert.IsFalse(same.IsLost);
        }

        [Test]
        public void GoingBackByTheScanStartsSoonerAfterALoss()
        {
            float Seconds(float settle)
            {
                var room = new RoomReturn { SettleSeconds = settle };
                var anchor = new Pose(new Vector3(1f, 1f, 1f), Quaternion.identity);
                for (var i = 0; i < 10; i++)
                    room.Update(Pose.identity, anchor, Vector3.zero, true, 1f / 60f);
                room.Update(Pose.identity, anchor, Vector3.zero, false, 1f / 60f);
                // AR came back 40 cm off, and the scan was found there.
                anchor.position.x += 0.4f;
                var seconds = 0f;
                for (; !room.IsReturning && seconds < 10f; seconds += 1f / 60f)
                    room.Update(Pose.identity, anchor, Vector3.zero, true, 1f / 60f);
                Assert.AreEqual(0.4f, room.Way.magnitude, 0.01f);
                return seconds;
            }
            Assert.AreEqual(RoomReturn.k_QuickSettleSeconds, Seconds(RoomReturn.k_QuickSettleSeconds), 0.1f);
            Assert.AreEqual(RoomReturn.k_SettleSeconds, Seconds(RoomReturn.k_SettleSeconds), 0.1f);
        }

        [Test]
        public void AShapeLostInTheGrainDoesntStartTheOpenHandOver()
        {
            var trust = new HandTrust();
            for (var i = 0; i < HandTrust.k_OpenResults; i++)
            {
                trust.Add(0.09f, 0.45f, 0.45f, true, 0f);
                trust.Add(float.NaN, 0.45f, 0.45f, true, 0f);
            }
            Assert.IsTrue(trust.MayPinch);
        }
    }
}
