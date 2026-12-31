using CardboardXR.Demos.Netflix;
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
        }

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
