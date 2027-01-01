using NUnit.Framework;

namespace CardboardXR.Demos.Bramble.Tests
{
    public class FurBudgetTests
    {
        const float k_Frame = 1f / 60f;

        static int After(FurBudget budget, float seconds, float frame, float graphics)
        {
            for (var t = 0f; t < seconds; t += frame)
                budget.Update(frame, graphics);
            return budget.Layers;
        }

        [Test]
        public void ItGrowsToAllItsFurWhileThePhoneKeepsUp()
        {
            var budget = new FurBudget(8);
            Assert.AreEqual(FurBudget.k_First, budget.Layers);
            // Close to a whole frame, as the iPhone slows its graphics chip down to that.
            Assert.AreEqual(8, After(budget, 8f, k_Frame, 15.5f));
        }

        // As in the log of 2027-01-01.
        [Test]
        public void ItThinsAtOnceWhenPicturesComeLate()
        {
            var budget = new FurBudget(8);
            After(budget, 8f, k_Frame, 15f);
            Assert.AreEqual(FurBudget.k_Fewest, After(budget, 0.6f, 0.038f, 63f));
        }

        [Test]
        public void ItDoesntKeepTryingWhatWasTooMuch()
        {
            var budget = new FurBudget(8);
            var changes = 0;
            for (var t = 0f; t < 120f; t += k_Frame)
            {
                var before = budget.Layers;
                // Five are too many.
                budget.Update(before > 4 ? 0.033f : k_Frame, before > 4 ? 25f : 15f);
                changes += budget.Layers != before ? 1 : 0;
            }
            Assert.LessOrEqual(budget.Layers, 5);
            Assert.Less(changes, 24);
        }

        [Test]
        public void ASingleHitchChangesNothing()
        {
            var budget = new FurBudget(8);
            After(budget, 8f, k_Frame, 15f);
            budget.Update(1.2f, 15f);
            budget.Update(0.05f, 15f);
            Assert.AreEqual(8, After(budget, 1f, k_Frame, 15f));
        }
    }
}
