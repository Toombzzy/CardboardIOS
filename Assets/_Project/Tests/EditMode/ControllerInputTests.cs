using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class ControllerInputTests
    {
        [Test]
        public void AHeldStickStepsThenRepeats()
        {
            var steps = new StickSteps();
            Assert.IsNull(steps.Update(new Vector2(0.5f, 0f), 0f), "not pushed far enough");
            Assert.AreEqual(ControllerAction.Right, steps.Update(new Vector2(0.9f, 0.1f), 0.1f));
            Assert.IsNull(steps.Update(new Vector2(0.9f, 0.1f), 0.2f));
            var next = 0.1f + StickSteps.k_FirstSeconds + 0.01f;
            Assert.AreEqual(ControllerAction.Right, steps.Update(new Vector2(0.9f, 0f), next));
            Assert.IsNull(steps.Update(new Vector2(0.5f, 0f), next + 0.1f), "easing off is still holding");
            Assert.AreEqual(ControllerAction.Right, steps.Update(new Vector2(0.5f, 0f), next + StickSteps.k_RepeatSeconds + 0.01f));
        }

        [Test]
        public void LettingGoOrTurningStartsAgain()
        {
            var steps = new StickSteps();
            Assert.AreEqual(ControllerAction.Up, steps.Update(Vector2.up, 0f));
            Assert.AreEqual(ControllerAction.Down, steps.Update(Vector2.down, 0.05f));
            Assert.IsNull(steps.Update(Vector2.zero, 0.1f));
            Assert.AreEqual(ControllerAction.Down, steps.Update(Vector2.down, 0.15f));
        }

        [TestCase(PadButtons.A | PadButtons.ZR, PadButtons.B | PadButtons.ZR)]
        [TestCase(PadButtons.B, PadButtons.A)]
        [TestCase(PadButtons.A | PadButtons.B, PadButtons.A | PadButtons.B)]
        [TestCase(PadButtons.X, PadButtons.X)]
        public void SwappingChangesOnlyAAndB(PadButtons from, PadButtons to)
        {
            Assert.AreEqual(to, ControllerInput.SwapAb(from));
        }

        [Test]
        public void MinusIsATapOrAHoldButNeverBoth()
        {
            var minus = new HeldButton();
            Assert.AreEqual(HeldButton.Press.None, minus.Update(false, 0f));
            Assert.AreEqual(HeldButton.Press.None, minus.Update(true, 1f));
            Assert.AreEqual(HeldButton.Press.Tap, minus.Update(false, 1.2f));
            Assert.AreEqual(HeldButton.Press.None, minus.Update(false, 1.3f));
            Assert.AreEqual(HeldButton.Press.None, minus.Update(true, 2f));
            Assert.AreEqual(HeldButton.Press.Hold, minus.Update(true, 2f + HeldButton.k_HoldSeconds + 0.01f));
            Assert.AreEqual(HeldButton.Press.None, minus.Update(true, 4f), "told once");
            Assert.AreEqual(HeldButton.Press.None, minus.Update(false, 4.1f), "not a tap as well");
        }

        [Test]
        public void TheMenuSaysWhatsConnectedAndPressed()
        {
            var pad = new Pad { Name = "Joy-Con (R)", Battery = 0.654f, Charging = true, Buttons = PadButtons.A | PadButtons.Plus, RightStick = Vector2.up };
            Assert.AreEqual("Joy-Con (R): connected, battery 65%, charging", pad.Status);
            Assert.AreEqual("A, +, right stick", pad.Pressed);
            pad = new Pad { Name = "Pro Controller", Battery = -1f, LeftStick = new Vector2(0.05f, 0f) };
            Assert.AreEqual("Pro Controller: connected", pad.Status);
            Assert.IsEmpty(pad.Pressed);
        }
    }
}
