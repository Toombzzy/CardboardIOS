using System.Collections.Generic;
using System.Linq;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Tests
{
    // The photo and the screenshot that both hands take, and how see-through the windows are.
    public class TwoHandFrameTests
    {
        // A left hand with its back to the user, wrist down, in palm lengths: a thumb and index finger in an L, the others curled in.
        static readonly Vector2[] k_L =
        {
            new(0f, 0f), new(0.25f, 0.2f), new(0.45f, 0.45f), new(0.75f, 0.5f), new(1f, 0.52f),
            new(0.28f, 0.95f), new(0.3f, 1.35f), new(0.31f, 1.6f), new(0.32f, 1.8f),
            new(0.05f, 1f), new(0.06f, 1.2f), new(0.07f, 1f), new(0.07f, 0.85f),
            new(-0.15f, 0.95f), new(-0.15f, 1.12f), new(-0.14f, 0.95f), new(-0.14f, 0.8f),
            new(-0.32f, 0.85f), new(-0.32f, 1f), new(-0.3f, 0.85f), new(-0.3f, 0.72f),
        };

        // The left half of the frame from its thumb's side: fingers bent over at the top, thumb along the bottom, open to the right.
        static readonly Vector2[] k_C =
        {
            new(-0.7f, -0.75f), new(-0.4f, -0.65f), new(-0.1f, -0.55f), new(0.2f, -0.5f), new(0.45f, -0.45f),
            new(-0.1f, 0.2f), new(0.12f, 0.5f), new(0.4f, 0.55f), new(0.62f, 0.45f),
            new(-0.15f, 0.25f), new(0.1f, 0.58f), new(0.42f, 0.62f), new(0.66f, 0.5f),
            new(-0.22f, 0.22f), new(0.05f, 0.55f), new(0.38f, 0.6f), new(0.6f, 0.48f),
            new(-0.3f, 0.15f), new(-0.05f, 0.45f), new(0.25f, 0.5f), new(0.45f, 0.42f),
        };

        static Vector2[] Open() => k_L.Select((at, i) => i switch
        {
            12 => new Vector2(0.06f, 1.9f), 16 => new Vector2(-0.18f, 1.8f), 20 => new Vector2(-0.4f, 1.5f), _ => at,
        }).ToArray();

        static Vector3[] Hand(Vector2[] shape, Vector2 at, float turn = 0f, bool mirror = false, float size = 100f, float noise = 0f, int seed = 1)
        {
            var random = new System.Random(seed);
            float Off() => noise * (float)(random.NextDouble() * 2.0 - 1.0);
            return shape.Select(joint =>
            {
                Vector3 p = Quaternion.Euler(0f, 0f, turn) * new Vector2((mirror ? -joint.x : joint.x) + Off(), joint.y + Off());
                return new Vector3(at.x + p.x * size, at.y + p.y * size, 0.9f);
            }).ToArray();
        }

        static HandFrame Read(Vector3[] a, Vector3[] b)
        {
            var result = FrameGesture.Read(a, b);
            Assert.AreEqual(result, FrameGesture.Read(b, a), "whichever hand comes first");
            return result;
        }

        [Test]
        public void TwoLsMakeAScreenshot()
        {
            // The other is upside down and backwards, up and to the right of it.
            for (var seed = 0; seed < 20; seed++)
            {
                foreach (var tilt in new[] { -20f, 0f, 20f })
                {
                    Vector2 across = Quaternion.Euler(0f, 0f, tilt) * new Vector2(320f, 260f);
                    var a = Hand(k_L, Vector2.zero, tilt, noise: 0.03f, seed: seed);
                    Assert.AreEqual(HandFrame.Screenshot, Read(a, Hand(k_L, across, tilt + 180f, size: 85f, noise: 0.03f, seed: seed + 99)), $"{seed}, {tilt}");
                    // The palm of one and the back of the other: the thumb is on the other side, and so are the corners.
                    var b = Hand(k_L, Vector2.zero, tilt, mirror: true, noise: 0.03f, seed: seed);
                    Vector2 left = Quaternion.Euler(0f, 0f, tilt) * new Vector2(-320f, 260f);
                    Assert.AreEqual(HandFrame.Screenshot, Read(b, Hand(k_L, left, tilt + 180f, mirror: true, noise: 0.03f, seed: seed + 99)), $"{seed}, {tilt}");
                }
            }
        }

        [Test]
        public void TwoCsMakeAPhoto()
        {
            for (var seed = 0; seed < 20; seed++)
            {
                foreach (var tilt in new[] { -15f, 0f, 15f })
                {
                    var a = Hand(k_C, Vector2.zero, tilt, noise: 0.03f, seed: seed);
                    var b = Hand(k_C, new Vector2(330f, 20f), -tilt, mirror: true, size: 90f, noise: 0.03f, seed: seed + 99);
                    Assert.AreEqual(HandFrame.Photo, Read(a, b), $"{seed}, {tilt}");
                }
            }
        }

        [Test]
        public void TheFingersBehindACDontMatter()
        {
            Vector3[] a = Hand(k_C, Vector2.zero), b = Hand(k_C, new Vector2(330f, 0f), mirror: true);
            for (var i = 9; i < 21; i++)
                a[i] = b[i] = Vector3.zero;
            Assert.AreEqual(HandFrame.Photo, Read(a, b));
        }

        [Test]
        public void OtherHandsAreNothing()
        {
            var l = Hand(k_L, Vector2.zero);
            var c = Hand(k_C, Vector2.zero);
            var far = new Vector2(320f, 260f);
            Assert.AreEqual(HandFrame.None, Read(l, Hand(k_L, far)), "both upright");
            Assert.AreEqual(HandFrame.None, Read(l, Hand(k_L, -far, 180f)), "back to back");
            Assert.AreEqual(HandFrame.None, Read(l, Hand(k_L, far, 90f)), "a quarter turn");
            Assert.AreEqual(HandFrame.None, Read(l, Hand(k_L, new Vector2(20f, 10f), 180f)), "one hand seen twice");
            Assert.AreEqual(HandFrame.None, Read(l, Hand(k_L, far, 180f, size: 40f)), "one much farther away");
            Assert.AreEqual(HandFrame.None, Read(Hand(Open(), Vector2.zero), Hand(Open(), far, 180f)), "open hands");
            Assert.AreEqual(HandFrame.None, Read(Hand(Open(), Vector2.zero), Hand(Open(), new Vector2(300f, 0f), mirror: true)), "two palms held up");
            Assert.AreEqual(HandFrame.None, Read(c, Hand(k_C, new Vector2(330f, 0f))), "both open to the right");
            Assert.AreEqual(HandFrame.None, Read(c, Hand(k_C, new Vector2(-330f, 0f), mirror: true)), "open away from each other");
            Assert.AreEqual(HandFrame.None, Read(l, c), "one of each");
            Assert.AreEqual(HandFrame.None, Read(c, Hand(Pinched(), new Vector2(330f, 0f), mirror: true)), "a pinch");
            Assert.AreEqual(HandFrame.None, Read(Hand(Pinched(), Vector2.zero), Hand(Pinched(), new Vector2(330f, 0f), mirror: true)), "two pinches");
            var unsure = Hand(k_L, far, 180f);
            unsure[HandGeometry.IndexTip].z = 0.05f;
            Assert.AreEqual(HandFrame.None, Read(l, unsure), "a fingertip that isn't seen");
        }

        static Vector2[] Pinched()
        {
            var shape = k_C.ToArray();
            shape[4] = shape[8] + new Vector2(0f, -0.05f);
            return shape;
        }

        const double k_Step = 1.0 / 30.0;

        static int Hold(FrameHold hold, HandFrame frame, ref double time, double seconds, Vector2 at = default, System.Func<int, bool> drops = null)
        {
            var taken = 0;
            for (var i = 0; i < seconds / k_Step; i++, time += k_Step)
                taken += hold.Update(drops != null && drops(i) ? HandFrame.None : frame, at, 100f, time) != HandFrame.None ? 1 : 0;
            return taken;
        }

        [Test]
        public void AFrameHeldStillCountsOnceUntilItsLetGo()
        {
            var hold = new FrameHold();
            var time = 10.0;
            Assert.AreEqual(0, Hold(hold, HandFrame.Photo, ref time, 0.4), "too short");
            Assert.IsTrue(hold.IsForming(time));
            Assert.AreEqual(0, Hold(hold, HandFrame.None, ref time, 0.7));
            Assert.IsFalse(hold.IsForming(time));
            Assert.AreEqual(1, Hold(hold, HandFrame.Photo, ref time, 5.0), "once, however long");
            Assert.AreEqual(0, Hold(hold, HandFrame.None, ref time, 0.3));
            Assert.AreEqual(0, Hold(hold, HandFrame.Photo, ref time, 1.0), "barely gone");
            Assert.AreEqual(0, Hold(hold, HandFrame.None, ref time, 0.7));
            Assert.AreEqual(1, Hold(hold, HandFrame.Screenshot, ref time, 1.0));
        }

        [Test]
        public void PoorImagesInBetweenDontMatterButMovingDoes()
        {
            var hold = new FrameHold();
            var time = 10.0;
            Assert.AreEqual(1, Hold(hold, HandFrame.Photo, ref time, 1.2, drops: i => i % 4 == 3));
            hold = new FrameHold();
            time = 20.0;
            Assert.AreEqual(0, Hold(hold, HandFrame.Photo, ref time, 3.0, drops: i => i % 20 != 0), "only now and then");
            hold = new FrameHold();
            var taken = 0;
            for (var i = 0; i < 90; i++)
                taken += hold.Update(HandFrame.Photo, new Vector2(i * 12f, 0f), 100f, 30.0 + i * k_Step) != HandFrame.None ? 1 : 0;
            Assert.AreEqual(0, taken, "waving by");
        }

        [Test]
        public void NothingElseIsReadFromHandsThatMakeAFrame()
        {
            var guard = new GestureGuard();
            var hand = Hand(Pinched(), Vector2.zero, size: 0.1f).Select(joint => new Vector3(joint.x, joint.y, 0.4f)).ToArray();
            for (var i = 0; i < 40; i++)
                guard.Update(true, hand, Vector3.zero, 1f, 1f / 60f);
            var before = guard.MayPinch;
            GestureGuard.Framing = true;
            var during = guard.MayPinch;
            GestureGuard.Framing = false;
            Assert.IsTrue(before);
            Assert.IsFalse(during);
        }

        [Test]
        public void WindowsAreDarkerAndAsSeeThroughAsTheUserHasThem()
        {
            Assert.AreEqual(M3Backdrop.k_DefaultOpacity * 100f, VisionSettings.WindowOpacity.Default, 1e-3f);
            var panel = WorldUi.Panel("Test", null, new Vector2(300f, 200f), 1.5f);
            try
            {
                var image = panel.GetComponent<Image>();
                Assert.IsNotNull(panel.GetComponent<M3Backdrop>());
                M3Backdrop.Opacity = 0.5f;
                Assert.AreEqual(0.5f, image.color.a, 1e-3f);
                Assert.Less(image.color.r, 0.15f);
                panel.gameObject.SetActive(false);
                M3Backdrop.Opacity = 0.7f;
                panel.gameObject.SetActive(true);
                Assert.AreEqual(0.7f, image.color.a, 1e-3f, "changed while it was hidden");
                panel.GetComponent<M3Backdrop>().SetAtLeast(0.95f);
                Assert.AreEqual(0.95f, image.color.a, 1e-3f, "one in front of others");
            }
            finally
            {
                M3Backdrop.Opacity = M3Backdrop.k_DefaultOpacity;
                Object.DestroyImmediate(panel.gameObject);
            }
        }
    }
}
