using System;
using System.IO;
using System.Linq;
using CardboardXR.Hands;
using CardboardXR.Stereo;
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

        // The three ways a DS's screens lie, in the window and full screen.
        [Test]
        public void TwoScreensLieAsAsked([Values] ScreenOrder order, [Values] bool full)
        {
            const float aspect = 4f / 3f;
            var (area, upper, lower) = ScreenLayout.Two(aspect, full, order);
            var window = new Rect(-area / 2f - Vector2.one * 0.01f, area + Vector2.one * 0.02f);
            foreach (var screen in new[] { upper, lower })
            {
                Assert.AreEqual(aspect, screen.width / screen.height, 1e-3f);
                Assert.IsTrue(window.Contains(screen.min) && window.Contains(screen.max), $"{screen} in {window}");
            }
            if (order == ScreenOrder.OneSmaller)
                return;
            Assert.AreEqual(upper.width, lower.width, 1e-3f, "the same size");
            Assert.IsFalse(upper.Overlaps(lower));
            if (order == ScreenOrder.Stacked)
                Assert.Greater(upper.yMin, lower.yMax);
            else
                Assert.Less(upper.xMax, lower.xMin);
            Assert.AreEqual(ScreenOrder.OneSmaller, ScreenLayout.Next(ScreenLayout.Next(ScreenLayout.Next(ScreenOrder.OneSmaller))));
        }

        // No black beside the picture.
        [Test]
        public void TheWindowIsAsWideAsThePicture()
        {
            var area = ScreenLayout.One(10f / 9f, false);
            Assert.AreEqual(10f / 9f, area.x / area.y, 1e-3f);
            Assert.AreEqual(ScreenLayout.Window.y, area.y, 1e-3f);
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

        // A 3DS's screens are 400 and 320 wide and both 240 high, in a picture of 400 by 480.
        [Test]
        public void A3DSsLowerScreenIsNarrower([Values] ScreenOrder order, [Values] bool full)
        {
            Put("Kart.CCI");
            var system = GameFile.In(m_Root).Single().System;
            Assert.AreEqual("Nintendo 3DS", system.Name);
            Assert.AreEqual(40f / 400f, ScreenLayout.OnWhole(Vector2.zero, system.LowerShare).x, 1e-4f);
            Assert.AreEqual(360f / 400f, ScreenLayout.OnWhole(Vector2.one, system.LowerShare).x, 1e-4f);
            var (_, upper, lower) = ScreenLayout.Two(400f / 480f * 2f, full, order);
            var inside = ScreenLayout.Inside(lower, system.LowerShare);
            Assert.AreEqual(400f / 240f, upper.width / upper.height, 1e-3f);
            Assert.AreEqual(320f / 240f, inside.width / inside.height, 1e-3f);
            Assert.AreEqual(lower.center.x, inside.center.x, 1e-3f);
        }

        // Side by side at the same size there's only a little between them, whichever is left, and they fill the window's width.
        [Test]
        public void TwoOfTheSameSizeLieAgainstEachOther([Values(1f, 0.8f)] float share, [Values] bool lowerLeft, [Values] bool full)
        {
            var (area, left, right) = ScreenLayout.Two(5f / 3f, full, ScreenOrder.SameSize, lowerLeft ? share : 1f, lowerLeft ? 1f : share);
            left = ScreenLayout.Inside(left, lowerLeft ? share : 1f);
            right = ScreenLayout.Inside(right, lowerLeft ? 1f : share);
            Assert.That(right.xMin - left.xMax, Is.InRange(1f, 5f));
            Assert.AreEqual(-area.x / 2f, left.xMin, 1e-2f);
            Assert.AreEqual(area.x / 2f, right.xMax, 1e-2f);
            Assert.AreEqual(left.height, right.height, 1e-3f);
            Assert.AreEqual(full ? ScreenLayout.k_Width : ScreenLayout.Window.x, area.x, 1e-2f);
        }

        [Test]
        public void A3DSIsDrawnAsSharpAsTheUserLikes()
        {
            var options = ConsoleSystem.For("a.3ds").OptionsNow;
            StringAssert.Contains($"citra_resolution_factor={VisionSettings.GameSharpness.Value:F0}\n", options);
            StringAssert.DoesNotContain("{", options);
        }

        [Test]
        public void A3DSIsPlayedWithTheTriggers()
        {
            var with3D = ConsoleSystem.For("a.cci");
            Assert.AreEqual(PadButtons.R | PadButtons.A, with3D.Mapped(PadButtons.ZR | PadButtons.A), "drifting");
            Assert.AreEqual(PadButtons.L, with3D.Mapped(PadButtons.ZL));
            Assert.AreEqual(PadButtons.ZR | PadButtons.ZL, with3D.Mapped(PadButtons.R | PadButtons.L), "touching, and hiding the small screen");
            Assert.AreEqual(PadButtons.R, with3D.Pressed(with3D.Mapped(PadButtons.ZR), Vector2.zero), "and it reaches the game");
            Assert.AreEqual(PadButtons.ZR | PadButtons.L, ConsoleSystem.For("a.nds").Mapped(PadButtons.ZR | PadButtons.L), "as it was");
        }

        [Test]
        public void TheStickSteersOnlyWhereTheConsoleHasNone()
        {
            var ds = ConsoleSystem.For("a.nds");
            var with3D = ConsoleSystem.For("a.3ds");
            Assert.AreEqual(PadButtons.A | PadButtons.Up | PadButtons.Left, ds.Pressed(PadButtons.A | PadButtons.ZR, new Vector2(-0.7f, 0.7f)));
            Assert.AreEqual(PadButtons.Down | PadButtons.Right, ds.Pressed(PadButtons.None, new Vector2(0.7f, -0.7f)));
            Assert.AreEqual(PadButtons.None, ds.Pressed(PadButtons.None, new Vector2(0.4f, -0.4f)));
            Assert.AreEqual(PadButtons.A, with3D.Pressed(PadButtons.A | PadButtons.ZR, new Vector2(-0.7f, 0.7f)));
        }
    }
}
