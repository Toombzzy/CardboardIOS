using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class MenuScrollTests
    {
        const float k_Frame = 1f / 60f;

        [Test]
        public void ASmallMoveIsAPressAndALargerOnePulls()
        {
            var pull = new PinchPull();
            pull.Begin(Vector3.zero, 10f);
            Assert.AreEqual(0f, pull.Move(Vector3.up * 0.015f, Vector3.up, k_Frame));
            Assert.IsFalse(pull.End(10.2f), "it only pressed");

            pull.Begin(Vector3.zero, 11f);
            var pulled = 0f;
            for (var i = 1; i <= 60; i++)
                pulled += pull.Move(Vector3.up * Mathf.Min(0.1f, i * 0.004f), Vector3.up, k_Frame);
            Assert.AreEqual(0.1f - PinchPull.k_Meters, pulled, 0.004f);
            Assert.IsTrue(pull.End(12f));
        }

        // The fingers seem to open for a moment in the middle of a quick pull.
        [Test]
        public void APinchRightAfterAPullGoesOnPullingAndPressesNothing()
        {
            var pull = new PinchPull();
            pull.Begin(Vector3.zero, 10f);
            for (var i = 1; i <= 10; i++)
                pull.Move(Vector3.up * i * 0.005f, Vector3.up, k_Frame);
            Assert.IsTrue(pull.End(10.2f));
            pull.Begin(Vector3.up * 0.06f, 10.4f);
            Assert.IsTrue(pull.IsPulling);
            Assert.Greater(pull.Move(Vector3.up * 0.07f, Vector3.up, k_Frame), 0f, "from the first bit on");
            Assert.IsTrue(pull.End(10.5f));
            pull.Begin(Vector3.zero, 12f);
            Assert.IsFalse(pull.End(12.1f), "later it's a press again");
        }

        [Test]
        public void AHandLostWhileStillPressedAndOneLostOnItsWayDidnt()
        {
            var pull = new PinchPull();
            pull.Begin(Vector3.zero, 10f);
            pull.Move(Vector3.up * 0.004f, Vector3.up, k_Frame);
            Assert.IsFalse(pull.End(10.2f, lost: true), "a press, and the hand went down");
            pull.Begin(Vector3.zero, 12f);
            pull.Move(Vector3.up * 0.016f, Vector3.up, k_Frame);
            Assert.IsTrue(pull.End(12.1f, lost: true), "it was about to pull");
        }

        [Test]
        public void AHandFoundElsewhereDoesntPull()
        {
            var pull = new PinchPull();
            pull.Begin(Vector3.zero, 10f);
            Assert.AreEqual(0f, pull.Move(Vector3.up * 0.3f, Vector3.up, k_Frame));
            Assert.IsFalse(pull.IsPulling);
        }

        [Test]
        public void AListStopsAtItsEndsAndOnlyWhatShowsCanBePressed()
        {
            var panel = WorldUi.Panel("Test", null, new Vector2(300f, 220f), M3Theme.k_PanelDistance);
            try
            {
                var list = MenuScroll.Add("List", panel, Vector2.zero, new Vector2(200f, 200f), 600f);
                var buttons = new M3Button[12];
                for (var i = 0; i < buttons.Length; i++)
                    buttons[i] = M3.Button($"Button {i}", list.Content, "Button", M3Button.Variant.Tonal, new Vector2(0f, 275f - i * 50f), null, null, 180f);
                Assert.IsTrue(list.CanScroll);
                Assert.AreEqual(400f, list.Most, 1e-3f);
                list.Offset = -50f;
                Assert.AreEqual(0f, list.Offset);
                list.Offset = 1000f;
                Assert.AreEqual(400f, list.Offset, 1e-3f);

                list.Offset = 0f;
                list.BringIntoView((RectTransform)buttons[6].transform, atOnce: true);
                // The first is gone from it now, though it's still right there over the list.
                var canvas = panel.GetComponent<GazeCanvas>();
                bool Hits(M3Button button)
                {
                    var at = button.transform.position;
                    return canvas.Raycast(new Ray(at - panel.forward * 0.5f, panel.forward), 1f, out var hit, out _) && hit.transform.IsChildOf(button.transform);
                }
                Canvas.ForceUpdateCanvases();
                Assert.IsTrue(Hits(buttons[6]));
                Assert.IsFalse(Hits(buttons[0]));
                Assert.IsFalse(Hits(buttons[11]));

                // A pinch on it that moves pulls it along with the hand; what fits needs none.
                list.Offset = 100f;
                Assert.IsTrue(list.BeginPull(Vector3.zero));
                for (var i = 1; i <= 30; i++)
                    list.Pull(Vector3.up * Mathf.Min(0.08f, i * 0.004f), Vector3.up, k_Frame);
                Assert.Greater(list.Offset, 150f);
                Assert.IsTrue(list.EndPull(false));
                Assert.IsTrue(MenuScroll.IsOn(buttons[6].gameObject));
                Assert.IsFalse(MenuScroll.Add("Short", panel, Vector2.zero, new Vector2(200f, 200f), 150f).BeginPull(Vector3.zero));
            }
            finally
            {
                Object.DestroyImmediate(panel.gameObject);
            }
        }
    }
}
