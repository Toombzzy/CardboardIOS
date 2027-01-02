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
            Assert.AreEqual(new Vector2(596f, 372f), AppLibrary.Size(4));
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

        // The apps that play games are left out, and there's always room for the games' arrows.
        [Test]
        public void GamesAreNotAmongTheApps()
        {
            var catalog = ScriptableObject.CreateInstance<DemoCatalog>();
            try
            {
                void Set(string entries) => JsonUtility.FromJsonOverwrite("{\"m_Demos\":[" + entries + "]}", catalog);
                const string app = "{\"Id\":\"a\"}", game = "{\"Id\":\"g\",\"PlaysGames\":true}";
                Set($"{app},{app}");
                Assert.AreEqual(2, AppLibrary.Room(catalog));
                Set($"{app},{game},{app}");
                Assert.AreEqual(5, AppLibrary.Room(catalog));
                Set($"{app},{app},{app},{app},{app},{game}");
                Assert.AreEqual(5, AppLibrary.Room(catalog));
                // The first ones are one tile, their folder, which may need pages itself.
                const string old = "{\"Id\":\"o\",\"Original\":true}";
                Set($"{app},{old},{old}");
                Assert.AreEqual(2, AppLibrary.Room(catalog));
                Set($"{app},{old},{old},{old},{old},{old}");
                Assert.AreEqual(5, AppLibrary.Room(catalog));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        // As the user asked: the videos and the music first.
        [Test]
        public void TheFirstPageIsForVideosAndMusic()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<DemoCatalog>("Assets/_Project/Demos/DemoCatalog.asset");
            var shown = new System.Collections.Generic.List<string>();
            foreach (var entry in catalog.Demos)
            {
                if (!entry.PlaysGames && !entry.Original)
                    shown.Add(entry.Id);
            }
            CollectionAssert.AreEquivalent(new[] { "youtube", "netflix", "spotify", "crunchyroll" }, shown.GetRange(0, 4));
            CollectionAssert.Contains(shown, "safari");
            Assert.AreEqual("disney", shown[4], "first of the next page");
            Assert.AreEqual("my-room", shown[7], "the eighth, before 3Dpencil");
            foreach (var id in new[] { "sandbox", "portal", "rush", "video" })
                Assert.IsTrue(catalog.TryGet(catalog.IndexOf(id), out var entry) && entry.Original, id);
            foreach (var entry in catalog.Demos)
                Assert.IsTrue(entry.PlaysGames || AppLogo.For(entry.Id) != null, $"{entry.Id} has a logo");
            CollectionAssert.DoesNotContain(shown, "steam", "it has a round button beside the games'");
            Assert.IsNotNull(AppLogo.For("steam-round"));
            Assert.IsNotNull(AppLogo.For(AppLogo.k_Originals));
            Assert.AreEqual(-1, catalog.IndexOf("scan-room"), "scanning is in My Room");
            Assert.IsTrue(catalog.TryGet(catalog.IndexOf("paint"), out var pencil) && pencil.ClosesMenu, "the menu isn't in the way of drawing");
        }

        [Test]
        public void TheShelfHasEveryAppsGamesByName()
        {
            try
            {
                GameShelf.Add("test-one", () => new[] { new InstalledGame { App = "test-one", File = "z", Title = "zebra" }, new InstalledGame { App = "test-one", File = "b", Title = "Bear" } });
                GameShelf.Add("test-two", () => new[] { new InstalledGame { App = "test-two", Title = "Cat" } });
                GameShelf.Add("test-broken", () => throw new System.IO.IOException("busy"));
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "[Demos] busy");
                var titles = GameShelf.Find().FindAll(game => game.App.StartsWith("test-")).ConvertAll(game => game.Title);
                CollectionAssert.AreEqual(new[] { "Bear", "Cat", "zebra" }, titles);
            }
            finally
            {
                foreach (var app in new[] { "test-one", "test-two", "test-broken" })
                    GameShelf.Remove(app);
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
