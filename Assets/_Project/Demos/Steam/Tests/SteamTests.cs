using System;
using System.Linq;
using NUnit.Framework;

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
            CollectionAssert.AreEqual(states.Concat(problems).Concat(new[] { "textpin", "textname", "textapps", "numberdelay", "numberworst", "numbervideo", "numberwifi" }), names);
        }
    }
}
