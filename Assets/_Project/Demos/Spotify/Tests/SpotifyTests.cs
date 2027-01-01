using CardboardXR.Demos.Disney;
using CardboardXR.Demos.Netflix;
using CardboardXR.Demos.Safari;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Spotify.Tests
{
    public class SpotifyTests
    {
        [Test]
        public void SearchesAreAnAddress()
        {
            Assert.AreEqual("https://open.spotify.com/search/one%20%26%20two%2Fthree", SpotifyDemo.SearchAddress("one & two/three"));
            Assert.AreEqual("https://www.netflix.com/search?q=one%20two", NetflixDemo.SearchAddress("one two"));
            Assert.AreEqual("https://www.disneyplus.com/browse/search#cr-search=one%20%26%20two", DisneyDemo.SearchAddress("one & two"));
        }

        [TestCase("bbc.co.uk", "https://bbc.co.uk")]
        [TestCase(" https://example.com/a?b=c ", "https://example.com/a?b=c")]
        [TestCase("example dot com slash news", "https://example.com/news")]
        [TestCase("weather in Paris", "https://www.google.com/search?q=weather%20in%20Paris")]
        [TestCase("3.5", "https://www.google.com/search?q=3.5")]
        [TestCase("what is example.com", "https://www.google.com/search?q=what%20is%20example.com")]
        [TestCase("javascript:alert(1)", "https://www.google.com/search?q=javascript%3Aalert%281%29")]
        public void SafariOpensAddressesAndSearchesForTheRest(string wanted, string address) => Assert.AreEqual(address, SafariDemo.AddressFor(wanted));

        [Test]
        public void ASongIsReadAsThePageSaysIt()
        {
            Assert.IsTrue(Track.TryRead("A <b>Song</b>\nSomebody\nhttps://i.scdn.co/image/1\n1\n65\n200", out var track));
            Assert.AreEqual("A <b>Song</b>", track.Title);
            Assert.AreEqual("Somebody", track.Artist);
            Assert.IsTrue(track.IsPlaying);
            Assert.AreEqual((65, 200), (track.At, track.Length));
            Assert.IsTrue(Track.TryRead("\n\n\n0\n0\n0", out var none));
            Assert.AreEqual("", none.Title);
            Assert.IsFalse(Track.TryRead("", out _));
        }

        [Test]
        public void TheMenusLineComesWithMusicAndStaysForAPause()
        {
            Assert.IsFalse(MusicLine.Shows(false, true, false), "a song that isn't playing brings nothing up");
            Assert.IsTrue(MusicLine.Shows(false, true, true));
            Assert.IsTrue(MusicLine.Shows(true, true, false), "paused from the line itself");
            Assert.IsFalse(MusicLine.Shows(true, false, false));
        }

        // The one that plays, then the one shown last, then one whose window has been put away.
        [Test]
        public void TheMenusLineIsForWhatPlays()
        {
            object song = new(), film = new();
            var before = NowPlaying.IsAside;
            try
            {
                NowPlaying.IsAside = owner => owner == film;
                NowPlaying.Set(song, "Song", "", true, null, null, null, "spotify");
                Assert.AreEqual("spotify", NowPlaying.App);
                Assert.IsFalse(NowPlaying.IsPutAway);
                NowPlaying.Set(film, "Film", "", true, null, null, null, "netflix", isVideo: true);
                Assert.AreEqual("netflix", NowPlaying.App, "the last one to start");
                NowPlaying.Set(film, "Film", "", false, null, null, null, "netflix", isVideo: true);
                Assert.AreEqual("spotify", NowPlaying.App);
                NowPlaying.Set(song, "Song", "", false, null, null, null, "spotify");
                Assert.AreEqual("spotify", NowPlaying.App, "paused from the line, it stays");
                NowPlaying.Clear(song);
                Assert.IsTrue(NowPlaying.IsPutAway && NowPlaying.IsVideo);
            }
            finally
            {
                NowPlaying.IsAside = before;
                NowPlaying.Clear(song);
                NowPlaying.Clear(film);
            }
        }

        [Test]
        public void TheLineMovesTheMenusXAndGivesItBack()
        {
            var menu = M3.Canvas("Menu", null, new Vector2(600f, 100f), 1f);
            var owner = new object();
            var paused = 0;
            try
            {
                var close = M3.Group("Close", menu, new Vector2(0f, -98f), Vector2.one * 56f);
                var line = menu.gameObject.AddComponent<MusicLine>();
                var update = typeof(MusicLine).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                update.Invoke(line, null);
                Assert.IsNull(menu.Find("Music"), "nothing plays");
                NowPlaying.Set(owner, "Song", "Somebody", true, () => paused++, null, null);
                update.Invoke(line, null);
                var music = (RectTransform)menu.Find("Music");
                Assert.IsTrue(line.IsShown);
                var bottom = music.anchoredPosition.y - music.rect.height / 2f;
                Assert.Less(close.anchoredPosition.y + 28f, bottom, "the X is clear of it");
                NowPlaying.Toggle();
                Assert.AreEqual(1, paused);
                NowPlaying.Clear(new object());
                Assert.IsTrue(NowPlaying.IsThere, "somebody else's isn't cleared");
                NowPlaying.Clear(owner);
                update.Invoke(line, null);
                Assert.IsFalse(line.IsShown);
                Assert.AreEqual(-98f, close.anchoredPosition.y, 1e-3f);
            }
            finally
            {
                NowPlaying.Clear(owner);
                Object.DestroyImmediate(menu.gameObject);
            }
        }
    }
}
