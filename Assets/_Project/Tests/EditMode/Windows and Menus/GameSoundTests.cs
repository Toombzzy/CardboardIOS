using CardboardXR.Demos;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class GameSoundTests
    {
        // Without one every game is silent, as they were until 2026-12-31.
        [Test]
        public void ThereIsOneToHearTheGames()
        {
            var listener = GameSound.Listen();
            try
            {
                Assert.IsTrue(listener != null && listener.isActiveAndEnabled);
                Assert.AreSame(listener, GameSound.Listen(), "never a second one");
                Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length);
            }
            finally
            {
                Object.DestroyImmediate(listener.gameObject);
            }
        }
    }
}
