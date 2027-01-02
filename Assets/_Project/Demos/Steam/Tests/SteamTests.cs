using System;
using System.Linq;
using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Steam.Tests
{
    public class SteamTests
    {
        [TestCase("100.101.102.103", "100.101.102.103", PcAddress.k_Port)]
        [TestCase("  100.101.102.103\n", "100.101.102.103", PcAddress.k_Port)]
        [TestCase("192.168.1.20:48000", "192.168.1.20", 48000)]
        [TestCase("Gaming-PC", "gaming-pc", PcAddress.k_Port)]
        [TestCase("gaming-pc.tail1234.ts.net.", "gaming-pc.tail1234.ts.net", PcAddress.k_Port)]
        // Sunshine's own page, copied from a browser.
        [TestCase("https://100.101.102.103:47990/pin", "100.101.102.103", PcAddress.k_Port)]
        [TestCase("fd7a:115c:a1e0::1", "fd7a:115c:a1e0::1", PcAddress.k_Port)]
        [TestCase("[fd7a:115c:a1e0::1]:48000", "fd7a:115c:a1e0::1", 48000)]
        public void AnAddressIsReadHoweverItsCopied(string text, string host, int port)
        {
            Assert.IsTrue(PcAddress.TryParse(text, out var address));
            Assert.AreEqual(host, address.Host);
            Assert.AreEqual(port, address.Port);
            // As it's kept.
            Assert.IsTrue(PcAddress.TryParse(address.ToString(), out var again));
            Assert.AreEqual(address, again);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("   ")]
        [TestCase("100.101.102")]
        [TestCase("100.101.102.300")]
        [TestCase("100.101.102.103:0")]
        [TestCase("100.101.102.103:99999")]
        [TestCase("100.101.102.103:x")]
        [TestCase("https://")]
        [TestCase("pc name?")]
        [TestCase("-pc-")]
        [TestCase("a..b")]
        [TestCase("[fd7a::1")]
        [TestCase("1:2:3")]
        public void AnythingElseIsnt(string text)
        {
            // "pc name?" is two words with a page behind them: what's left is a name.
            Assert.AreEqual(text == "pc name?", PcAddress.TryParse(text, out var address));
            Assert.AreEqual(text == "pc name?", address.IsSet);
        }

        [TestCase("100.64.0.1", "Tailscale's")]
        [TestCase("100.127.255.1", "Tailscale's")]
        [TestCase("100.128.0.1", "a number")]
        [TestCase("192.168.1.20", "a number")]
        [TestCase("pc.tail1234.ts.net", "Tailscale's")]
        [TestCase("gaming-pc", "a name")]
        public void TheLogSaysOnlyWhatKindItIs(string text, string kind)
        {
            Assert.IsTrue(PcAddress.TryParse(text, out var address));
            Assert.AreEqual(kind, address.Kind);
            StringAssert.DoesNotContain(text, address.Kind);
        }

        [Test]
        public void BigPictureComesFirstThenTheDesktop()
        {
            var apps = PcApp.Parse("1\tLow Res Desktop\n2\tDesktop\n\nbad\n3\t\n4\tSteam Big Picture\n5\tA\tgame");
            CollectionAssert.AreEqual(new[] { "Steam Big Picture", "Desktop", "Low Res Desktop", "A\tgame" }, apps.Select(app => app.Title));
            CollectionAssert.AreEqual(new[] { "4", "2", "1", "5" }, apps.Select(app => app.Id));
            Assert.IsEmpty(PcApp.Parse(""));
            Assert.IsEmpty(PcApp.Parse(null));
        }

        // Every problem has words of its own, which say what to press, and the button they name works.
        [Test]
        public void EveryProblemSaysWhatToDo()
        {
            var problems = Enum.GetValues(typeof(SteamProblem)).Cast<SteamProblem>().Where(problem => problem is not (SteamProblem.None or SteamProblem.Forgotten)).ToList();
            var words = problems.Select(problem => SteamWords.For(SteamState.Failed, problem, false, "")).ToList();
            CollectionAssert.AllItemsAreUnique(words);
            for (var i = 0; i < problems.Count; i++)
                Assert.AreEqual(words[i].Contains("press Pair", StringComparison.OrdinalIgnoreCase), SteamWords.CanPair(SteamState.Failed, problems[i]), $"{problems[i]}: {words[i]}");
        }

        // The window only has Try again and Your PC.
        [Test]
        public void TheWindowNamesItsOwnButtons()
        {
            foreach (SteamState state in Enum.GetValues(typeof(SteamState)))
            {
                foreach (SteamProblem problem in Enum.GetValues(typeof(SteamProblem)))
                {
                    var words = SteamWords.InWindow(state, problem, "GAMING-PC");
                    StringAssert.DoesNotContain("press Connect", words.Replace("Press", "press"));
                    Assert.IsTrue(words.Contains("ress Try again") || words.Contains("Your PC, below"), $"{state}, {problem}: {words}");
                }
            }
        }

        // What the PC can start, as the app library shows it, until it's told to show the buttons instead.
        [Test]
        public void ItsPageHasTheAppsOfThePc()
        {
            var before = SteamPc.Apps;
            try
            {
                SteamPc.Set(new System.Collections.Generic.List<PcApp>());
                var page = new SteamHome();
                Assert.IsEmpty(page.Games);
                Assert.IsTrue(page.ShowsOwn, "nothing to pick, so how to connect");
                SteamPc.Set(PcApp.Parse("1\tDesktop\n2\tA game\n3\tSteam Big Picture"));
                Assert.IsFalse(page.ShowsOwn);
                CollectionAssert.AreEqual(new[] { "3", "1", "2" }, page.Games.Select(game => game.File));
                CollectionAssert.AreEqual(new[] { "steam", null, null }, page.Games.Select(game => game.Logo));
                Assert.IsTrue(page.Games.All(game => game.App == "steam"));
                page.WantsOwn = true;
                Assert.IsTrue(page.ShowsOwn);
                Assert.AreEqual("Desktop", SteamPc.App("1").Title);
                Assert.AreEqual("99", SteamPc.App("99").Id, "taken off the list since");
            }
            finally
            {
                SteamPc.Set(before);
            }
        }

        [Test]
        public void PairingIsOfferedOnlyWhereItHelps()
        {
            Assert.IsTrue(SteamWords.CanPair(SteamState.NotPaired, SteamProblem.None));
            Assert.IsTrue(SteamWords.CanPair(SteamState.NotPaired, SteamProblem.Forgotten));
            foreach (var state in new[] { SteamState.Off, SteamState.Looking, SteamState.Pairing, SteamState.Ready })
            {
                foreach (SteamProblem problem in Enum.GetValues(typeof(SteamProblem)))
                    Assert.IsFalse(SteamWords.CanPair(state, problem), $"{state}, {problem}");
            }
            Assert.IsTrue(SteamWords.MayBeMended(SteamState.Failed, SteamProblem.TailscaleOff));
            Assert.IsFalse(SteamWords.MayBeMended(SteamState.Failed, SteamProblem.WrongPin), "a new PIN is only made when asked for");
            Assert.IsFalse(SteamWords.MayBeMended(SteamState.Ready, SteamProblem.NoAnswer));
        }

        [TestCase(0, 0, "Checking", false)]
        [TestCase(18, 30, "any game", false)]
        [TestCase(40, 90, "any game", false)]
        [TestCase(40, 91, "any game", true)]
        [TestCase(60, 70, "most games", false)]
        [TestCase(140, 1000, "late", true)]
        public void TheConnectionIsPutInWords(int delay, int worst, string says, bool stutters)
        {
            var words = SteamWords.Speed(delay, worst);
            StringAssert.Contains(says, words);
            StringAssert.StartsWith(SteamWords.Usual(delay), words);
            Assert.Less(SteamWords.Usual(delay).Length, 75, "one line in the app library");
            Assert.AreEqual(stutters, words.Contains("stutters"));
        }

        // The numbers are the framework's.
        [Test]
        public void TheStatesAreTheFrameworksOwn()
        {
            var header = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "../Native/Steam/cardboard_steam.h"));
            static string Plain(string name) => name.Replace("_", "").ToLowerInvariant();
            var names = System.Text.RegularExpressions.Regex.Matches(header, @"^\s+STEAM_(\w+),", System.Text.RegularExpressions.RegexOptions.Multiline)
                .Select(match => Plain(match.Groups[1].Value)).ToList();
            var states = Enum.GetNames(typeof(SteamState)).Select(Plain).ToList();
            var problems = Enum.GetNames(typeof(SteamProblem)).Select(name => name == "None" ? "fine" : Plain(name)).ToList();
            CollectionAssert.AreEqual(states.Concat(problems).Concat(new[] { "textpin", "textname", "textapps", "numberdelay", "numberworst", "numbervideo", "numberwifi" })
                .Concat(Enum.GetNames(typeof(SteamStream)).Select(name => "stream" + Plain(name)))
                .Concat(Enum.GetNames(typeof(SteamStreamProblem)).Select(name => "stream" + (name == "None" ? "fine" : Plain(name))))
                .Concat(Enum.GetNames(typeof(SteamPad)).Select(name => "pad" + Plain(name))), names);
        }

        [Test]
        public void JoyConsAreAnXboxController()
        {
            var pad = new XboxPad(PadButtons.A | PadButtons.Plus | PadButtons.ZR | PadButtons.L | PadButtons.Home, new Vector2(0.03f, 0.02f), new Vector2(0f, 1.2f));
            // A, Start and the left shoulder; Home stays the app's.
            Assert.AreEqual(0x1000 | 0x0010 | 0x0100, pad.Buttons);
            Assert.AreEqual(0, pad.LeftTrigger);
            Assert.AreEqual(255, pad.RightTrigger);
            // One stick is at rest, and the other all the way up.
            Assert.AreEqual(Vector2.zero, pad.Left);
            Assert.AreEqual(0f, pad.Right.x, 0.001f);
            Assert.AreEqual(1f, pad.Right.y, 0.001f);
            Assert.AreEqual(XboxPad.k_Steam, new XboxPad(PadButtons.None, Vector2.zero, Vector2.zero, true).Buttons);
        }

        [Test]
        public void NothingHeldIsTheSameAsNoController() => Assert.IsTrue(default(XboxPad).Equals(new XboxPad(PadButtons.None, new Vector2(0.05f, 0f), Vector2.zero)));

        [Test]
        public void TheQualitiesGoAround()
        {
            Assert.AreEqual(1080, StreamQuality.At(0).Height);
            Assert.AreEqual(15, StreamQuality.At(-5).Megabits);
            var at = 0;
            for (var i = 0; i < 3; i++)
                at = StreamQuality.Next(at);
            Assert.AreEqual(0, at);
            Assert.AreEqual(720, StreamQuality.Lightest.Height);
            // A connection that can't carry 30 Mb gets 15, then 10, and then no less.
            Assert.AreEqual(30, StreamQuality.At(1).Megabits);
            at = StreamQuality.Easier(1);
            Assert.AreEqual(15, StreamQuality.At(at).Megabits);
            at = StreamQuality.Easier(at);
            Assert.AreEqual(10, StreamQuality.At(at).Megabits);
            Assert.AreEqual(at, StreamQuality.Easier(at));
            Assert.IsTrue(SteamDemo.IsChoked(65f, 235f));
            Assert.IsFalse(SteamDemo.IsChoked(295f, 5f));
            Assert.IsFalse(SteamDemo.IsChoked(0f, 0f));
            Assert.AreEqual(6.75f, StreamQuality.At(0).GigabytesAnHour, 0.001f);
        }

        [Test]
        public void EveryReasonForNoPictureHasWords()
        {
            foreach (SteamStreamProblem problem in Enum.GetValues(typeof(SteamStreamProblem)))
                StringAssert.Contains(problem == SteamStreamProblem.Forgotten ? "Press Your PC, then Pair" : "press Try again", SteamWords.For(problem).Replace("Press Try", "press Try"));
            Assert.IsTrue(SteamWords.MayComeBack(SteamStreamProblem.Lost));
            Assert.IsTrue(SteamWords.MayComeBack(SteamStreamProblem.NoScreen));
            Assert.IsFalse(SteamWords.MayComeBack(SteamStreamProblem.EndedThere));
        }

        [Test]
        public void MegabytesGoOnPastTheirEnd()
        {
            Assert.AreEqual(5f, SteamDemo.Grown(10f, 15f), 0.001f);
            Assert.AreEqual(5f, SteamDemo.Grown(4292.967f, 3f), 0.01f);
        }

        [Test]
        public void OnlyASmallWindowHalvesThePicture()
        {
            Assert.IsTrue(HalfPicture.IsBetter(1920, 700f, false));
            Assert.IsFalse(HalfPicture.IsBetter(1920, 1300f, false));
            // Not back and forth in between.
            Assert.IsTrue(HalfPicture.IsBetter(1920, 1000f, true));
            Assert.IsFalse(HalfPicture.IsBetter(1920, 1000f, false));
            Assert.IsFalse(HalfPicture.IsBetter(1920, 0f, true));
        }

        [Test]
        public void HalfAPictureIsTheSameWayUp()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("No graphics here");
            // White at the bottom left, black elsewhere, in quarters.
            var picture = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
                picture.SetPixel(x, y, x < 4 && y < 4 ? Color.white : Color.black);
            picture.Apply(false);
            var half = new HalfPicture();
            var made = (RenderTexture)half.Of(picture, 1f);
            Assert.AreEqual(4, made.width);
            var read = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            RenderTexture.active = made;
            read.ReadPixels(new Rect(0f, 0f, 4f, 4f), 0, 0);
            RenderTexture.active = null;
            for (var y = 0; y < 4; y++)
            for (var x = 0; x < 4; x++)
                Assert.AreEqual(x < 2 && y < 2 ? 1f : 0f, read.GetPixel(x, y).r, 0.02f, $"{x}, {y}");
            half.Dispose();
            UnityEngine.Object.DestroyImmediate(picture);
            UnityEngine.Object.DestroyImmediate(read);
        }
    }
}
