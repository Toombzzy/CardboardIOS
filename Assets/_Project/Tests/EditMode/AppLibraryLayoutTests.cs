using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // The app library pages instead of growing taller, so the settings panel below it stays put.
    public class AppLibraryLayoutTests
    {
        [Test]
        public void FourAppsFitOnOnePage()
        {
            Assert.AreEqual(1, AppLibrary.Pages(4));
            // A row of four, with no arrows or dots.
            Assert.AreEqual(new Vector2(596f, 284f), AppLibrary.Size(4));
            Assert.AreEqual(AppLibrary.Size(4), AppLibrary.Size(3));
        }

        [Test]
        public void MoreAppsTurnPagesInsteadOfGrowing()
        {
            Assert.AreEqual(2, AppLibrary.Pages(5));
            Assert.AreEqual(2, AppLibrary.Pages(8));
            Assert.AreEqual(3, AppLibrary.Pages(9));
            Assert.AreEqual(AppLibrary.Size(5), AppLibrary.Size(30));
            // Only the page dots' row taller, and the arrows' width wider.
            Assert.AreEqual(14f, AppLibrary.Size(5).y - AppLibrary.Size(4).y, 1e-4f);
            Assert.AreEqual(2f * (56f + 8f), AppLibrary.Size(5).x - AppLibrary.Size(4).x, 1e-4f);
        }

        // The settings menu opens in the same place, and is as wide as anything there should be.
        [Test]
        public void IsNoWiderThanTheSettingsMenu() => Assert.LessOrEqual(AppLibrary.Size(30).x, VisionPanel.k_Width);

        [Test]
        public void AppsOnLaterPagesTakeTheSamePlaces()
        {
            Assert.AreEqual(0, AppLibrary.PageOf(3));
            Assert.AreEqual(1, AppLibrary.PageOf(4));
            Assert.AreEqual(2, AppLibrary.PageOf(8));
            for (var slot = 0; slot < 4; slot++)
                Assert.AreEqual(AppLibrary.CellPosition(slot, 9), AppLibrary.CellPosition(slot + 8, 9));
        }

        [Test]
        public void CellsStayInsideAndClearOfTheArrows()
        {
            foreach (var rows in new[] { 1, 2 })
            foreach (var apps in new[] { 1, 4, 5, 13 })
            {
                var size = AppLibrary.Size(apps, rows);
                var inner = size.x / 2f - 16f - (AppLibrary.Pages(apps, rows) > 1 ? 56f + 8f : 0f);
                for (var i = 0; i < apps; i++)
                {
                    var cell = AppLibrary.CellPosition(i, apps, rows);
                    Assert.LessOrEqual(Mathf.Abs(cell.x) + AppLibrary.k_CellWidth / 2f, inner + 1e-3f, $"{apps} apps, cell {i}");
                    // Under the time.
                    Assert.LessOrEqual(cell.y + AppLibrary.k_CellHeight / 2f, size.y / 2f - 16f - 24f, $"{apps} apps, cell {i}");
                    Assert.Greater(cell.y - AppLibrary.k_CellHeight / 2f, AppLibrary.TaglinePosition(size).y + 14f, $"{apps} apps, cell {i}");
                }
            }
        }

        [Test]
        public void MoreRowsMakeFewerPages()
        {
            Assert.AreEqual(8, AppLibrary.PerPage(2));
            Assert.AreEqual(1, AppLibrary.Pages(8, rows: 2));
            Assert.AreEqual(1, AppLibrary.PageOf(8, rows: 2));
            Assert.Greater(AppLibrary.Size(8, rows: 2).y, AppLibrary.Size(8).y);
        }

        [Test]
        public void ShowsTheBatteryOnlyWhereThereIsOne()
        {
            var now = new System.DateTime(2026, 1, 2, 9, 5, 0);
            StringAssert.EndsWith("    85%", AppLibrary.Status(now, 0.85f));
            Assert.AreEqual(now.ToString("t"), AppLibrary.Status(now, -1f));
        }
    }
}
