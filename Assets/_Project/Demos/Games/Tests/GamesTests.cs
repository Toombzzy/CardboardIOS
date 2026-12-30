using System;
using System.IO;
using System.Linq;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Games.Tests
{
    public class GamesTests
    {
        string m_Root;

        [SetUp]
        public void SetUp() => m_Root = Path.Combine(Path.GetTempPath(), "games-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_Root))
                Directory.Delete(m_Root, true);
        }

        void Put(string file)
        {
            var path = Path.Combine(m_Root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "");
        }

        [Test]
        public void ListsGamesByNameWithTheirConsole()
        {
            Put("Zebra (USA) [!].NDS");
            Put("DS/Apple_Game.gba");
            Put("notes.txt");
            Put("mario.z64");
            Put(".hidden.nds");
            CollectionAssert.AreEqual(new[] { "Apple Game: Game Boy Advance", "Zebra: Nintendo DS" },
                GameFile.In(m_Root).Select(game => $"{game.Title}: {game.System.Name}"));
        }

        [Test]
        public void AGameIsOpenedByItsFile()
        {
            Put("Apple_Game.gba");
            var shown = GameFile.In(m_Root).Single().Installed();
            Assert.AreEqual(("games", "Apple Game", "Game Boy Advance"), (shown.App, shown.Title, shown.Console));
            Assert.AreEqual("Apple Game", GameFile.At(shown.File).Title);
            File.Delete(shown.File);
            Assert.IsNull(GameFile.At(shown.File));
            Assert.IsNull(GameFile.At(Path.Combine(m_Root, "notes.txt")));
        }

        [Test]
        public void EveryConsoleHasItsOwnColor()
        {
            foreach (var system in ConsoleSystem.All)
                Put(system.Name + system.Endings[0]);
            var tints = GameFile.In(m_Root).Select(game => game.Installed().Tint).ToList();
            Assert.AreEqual(ConsoleSystem.All.Count, tints.Distinct().Count());
        }

        [Test]
        public void NoFolderIsNoGames() => Assert.IsEmpty(GameFile.In(m_Root));

        [Test]
        public void ANameThatIsAllInBracketsStays() => Assert.AreEqual("(demo)", GameFile.Clean("(demo)"));

        [Test]
        public void EveryEndingIsForOneConsole()
        {
            var endings = ConsoleSystem.All.SelectMany(system => system.Endings).ToList();
            CollectionAssert.AllItemsAreUnique(endings);
            foreach (var ending in endings)
                Assert.AreEqual(ending.ToLowerInvariant(), ending);
        }

        // Each console's emulator has to be one that the build puts in the app.
        [Test]
        public void EveryEmulatorIsPutInTheApp()
        {
            var build = File.ReadAllText("Native/Consoles/build.py");
            foreach (var system in ConsoleSystem.All)
                StringAssert.Contains($"\"{system.Core}\":", build);
        }

        // The loader has them by number.
        [Test]
        public void ButtonsAreWhereTheLoaderLooks()
        {
            var order = new[]
            {
                PadButtons.B, PadButtons.Y, PadButtons.Minus, PadButtons.Plus, PadButtons.Up, PadButtons.Down, PadButtons.Left, PadButtons.Right,
                PadButtons.A, PadButtons.X, PadButtons.L, PadButtons.R, PadButtons.ZL, PadButtons.ZR, PadButtons.LeftStick, PadButtons.RightStick,
            };
            var code = File.ReadAllText("Assets/Plugins/iOS/CardboardXRConsoles.cpp");
            var from = code.IndexOf("k_Buttons[] = {", StringComparison.Ordinal) + 15;
            var list = System.Text.RegularExpressions.Regex.Replace(code.Substring(from, code.IndexOf('}', from) - from), @"/\*.*?\*/", "");
            CollectionAssert.AreEqual(order.Select(button => (int)Mathf.Log((int)button, 2f)), list.Split(',').Select(each => int.Parse(each.Trim())));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TwoScreensStayInTheWindow(bool full)
        {
            var (area, big, small) = ScreenLayout.Two(4f / 3f, full);
            var window = new Rect(-area / 2f, area);
            foreach (var screen in new[] { big, small })
            {
                Assert.AreEqual(4f / 3f, screen.width / screen.height, 1e-3f);
                Assert.IsTrue(window.xMin <= screen.xMin + 0.01f && window.xMax >= screen.xMax - 0.01f && window.yMin <= screen.yMin + 0.01f &&
                    window.yMax >= screen.yMax - 0.01f, $"{screen} in {window}");
            }
            Assert.Greater(big.width, small.width * 1.5f);
            Assert.AreEqual(full, big.Overlaps(small), "only over it full screen");
        }

        [Test]
        public void OneScreenKeepsItsShape()
        {
            foreach (var aspect in new[] { 10f / 9f, 4f / 3f, 3f / 2f })
            {
                var area = ScreenLayout.One(aspect, true);
                var inWindow = ScreenLayout.Fit(aspect, ScreenLayout.One(aspect, false));
                Assert.AreEqual(aspect, inWindow.x / inWindow.y, 1e-3f);
                Assert.LessOrEqual(inWindow.y, WorldUi.k_InnerHeight + 0.01f);
                var size = ScreenLayout.Fit(aspect, area);
                Assert.AreEqual(aspect, size.x / size.y, 1e-3f);
                Assert.LessOrEqual(size.x, area.x + 0.01f);
                Assert.LessOrEqual(size.y, area.y + 0.01f);
            }
        }

        [Test]
        public void TouchesGoToTheLowerHalf()
        {
            Assert.AreEqual(new Vector2(0f, 0.5f), ScreenLayout.OnWhole(Vector2.zero));
            Assert.AreEqual(new Vector2(1f, 1f), ScreenLayout.OnWhole(Vector2.one));
        }
    }
}
