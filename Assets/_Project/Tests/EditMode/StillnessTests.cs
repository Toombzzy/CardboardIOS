using System;
using CardboardXR.Tracking;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace CardboardXR.Stereo.Tests
{
    public class StillnessTests
    {
        const long k_SensorStepNs = 10_000_000;
        const long k_FrameNs = 16_666_667;

        static long Ns(double seconds) => (long)(seconds * 1e9) + 1;

        // Runs the sensors for a time, saying at the end whether they call it still.
        static StillnessDetector Feel(Func<double, Vector3d> push, Func<double, double> turn, double seconds)
        {
            var detector = new StillnessDetector();
            for (double t = 0; t < seconds; t += k_SensorStepNs * 1e-9)
            {
                detector.AddTurn(Ns(t), turn(t));
                detector.AddAcceleration(Ns(t), push(t));
            }
            return detector;
        }

        [Test]
        public void ARestingHeadIsStillWhateverTheSensorsBias()
        {
            var random = new Random(3);
            double Noise() => (random.NextDouble() - 0.5) * 0.1;
            var bias = new Vector3d(0.2, -0.3, 0.1);
            // A sway of 3 mm every 4 s.
            Vector3d Sway(double t) => new(-0.003 * 2.5 * Math.Sin(1.57 * t), 0, 0);
            Assert.IsTrue(Feel(t => bias + Sway(t) + new Vector3d(Noise(), Noise(), Noise()), _ => 0.015, 5).IsStill);
        }

        [Test]
        public void ASlowTurnIsMeasuredFromOneFrameToTheNext()
        {
            // 5 degrees a second at 60 frames a second, from somewhere ordinary.
            var from = Quaternion.Euler(12f, 140f, 5f);
            var to = from * Quaternion.Euler(0f, 5f / 60f, 0f);
            Assert.AreEqual(5f, HeadPoseFusion.AngleBetween(from, to) * 60f * Mathf.Rad2Deg, 0.1f);
        }

        [Test]
        public void ItTakesAMomentToCount() => Assert.IsFalse(Feel(_ => Vector3d.Zero, _ => 0, 0.4).IsStill);

        [Test]
        public void ALeanOrATurnIsFeltAtOnce()
        {
            // 10 cm there in about a second.
            Vector3d Lean(double t) => t < 3 ? Vector3d.Zero : new Vector3d(0.1 * 4.9 * Math.Cos(Math.PI * (t - 3)), 0, 0);
            Assert.IsTrue(Feel(Lean, _ => 0, 2.9).IsStill);
            Assert.IsFalse(Feel(Lean, _ => 0, 3.1).IsStill);
            Assert.IsFalse(Feel(_ => Vector3d.Zero, t => t < 3 ? 0 : 0.35, 3.1).IsStill);
        }

        static StillHold Run(StillHold hold, Func<double, Vector3d> position, bool still, double from, double to, Action<double, Vector3d> seen = null)
        {
            for (var t = from; t < to; t += k_FrameNs * 1e-9)
            {
                hold.Update(Ns(t), position(t), still);
                seen?.Invoke(t, position(t) + hold.Offset);
            }
            return hold;
        }

        [Test]
        public void DriftIsNotSeenWhileStill()
        {
            var hold = new StillHold();
            var worst = 0.0;
            Run(hold, t => new Vector3d(0.005 * t, 0, 0), true, 0, 120, (_, shown) => worst = Math.Max(worst, shown.Length));
            Assert.Less(worst, 0.002);
        }

        [Test]
        public void ASlideFasterThanAnyoneStartsUnfeltIsNotSeenEither()
        {
            var worst = 0.0;
            Run(new StillHold(), t => new Vector3d(0, -0.3 * t, 0), true, 0, 5, (_, shown) => worst = Math.Max(worst, shown.Length));
            Assert.Less(worst, 0.002);
        }

        [Test]
        public void AVerySlowLeanStillArrivesInFull()
        {
            var last = Vector3d.Zero;
            var hold = new StillHold();
            // 3 cm/s for 5 s, never felt, then resting there.
            Vector3d Lean(double t) => new(0.03 * Math.Min(t, 5), 0, 0);
            Run(hold, Lean, true, 0, 8, (_, shown) => last = shown);
            Assert.AreEqual(0.15, last.x, 0.004);
        }

        [Test]
        public void FeltMovementShowsAtFullSizeAndNothingSnapsBack()
        {
            var hold = new StillHold();
            Vector3d Drift(double t) => new(0.005 * t, 0, 0);
            Run(hold, Drift, true, 0, 10);
            var before = Drift(10) + hold.Offset;
            var previous = before;
            var step = 0.0;
            Vector3d Move(double t) => Drift(10) + new Vector3d(0, 0, 0.5 * (t - 10));
            Run(hold, Move, false, 10, 11, (_, shown) =>
            {
                step = Math.Max(step, (shown - previous).Length);
                previous = shown;
            });
            Assert.AreEqual(0.5, (previous - before).z, 0.01);
            Assert.AreEqual(0, (previous - before).x, 1e-9);
            Assert.Less(step, 0.01, "no frame moves more than the head did");
        }

        [Test]
        public void TheWorldIsOnlyPutRightWhileTheHeadMoves()
        {
            Assert.AreEqual(0, HiddenCorrection.Speed(0.01, 0.02));
            Assert.Greater(HiddenCorrection.Speed(0.3, 0), 0.03);
            Assert.Greater(HiddenCorrection.Speed(0, 0.8), 0.02);
            Assert.LessOrEqual(HiddenCorrection.Speed(3, 5), 0.08);
        }
    }
}
