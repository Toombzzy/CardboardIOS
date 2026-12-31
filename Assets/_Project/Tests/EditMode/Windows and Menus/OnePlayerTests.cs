using CardboardXR.Demos;
using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    public class OnePlayerTests
    {
        // An app that stops a little after it's told to, as a web page does.
        sealed class App
        {
            public bool Plays;
            public bool Obeys = true;
            public int Told;
            float m_StopsAt = float.PositiveInfinity;
            float m_Now;

            public void Look(float now)
            {
                m_Now = now;
                if (now >= m_StopsAt && Obeys)
                {
                    Plays = false;
                    m_StopsAt = float.PositiveInfinity;
                }
                OnePlayer.Report(this, Plays, Pause, now);
            }

            void Pause()
            {
                Told++;
                if (Plays)
                    m_StopsAt = m_Now + 0.6f;
            }
        }

        App m_Music;
        App m_Video;

        // New ones for each test: NUnit keeps this object for all of them.
        [SetUp]
        public void Open()
        {
            m_Music = new App();
            m_Video = new App();
        }

        [TearDown]
        public void Leave()
        {
            OnePlayer.Leave(m_Music);
            OnePlayer.Leave(m_Video);
        }

        void Run(float from, float seconds)
        {
            for (var t = from; t < from + seconds; t += 0.1f)
            {
                m_Music.Look(t);
                m_Video.Look(t);
            }
        }

        [Test]
        public void TheOneStartedLastPlays()
        {
            Run(0f, 1f);
            m_Music.Plays = true;
            Run(1f, 2f);
            Assert.IsTrue(m_Music.Plays);
            m_Video.Plays = true;
            // The music still says it plays for a while, which isn't it starting.
            Run(3f, 3f);
            Assert.IsTrue(m_Video.Plays);
            Assert.IsFalse(m_Music.Plays);
            m_Music.Plays = true;
            Run(6f, 3f);
            Assert.IsTrue(m_Music.Plays);
            Assert.IsFalse(m_Video.Plays);
            // Stopping one starts nothing.
            m_Music.Plays = false;
            Run(9f, 2f);
            Assert.IsFalse(m_Video.Plays);
        }

        [Test]
        public void OneThatRestsIsToldToo()
        {
            m_Video.Plays = true;
            Run(0f, 1f);
            OnePlayer.Rest(m_Video);
            var told = m_Video.Told;
            m_Music.Plays = true;
            m_Music.Look(1f);
            Assert.AreEqual(told + 1, m_Video.Told);
            // One that goes on after its rest has started again.
            m_Video.Plays = true;
            m_Video.Look(2f);
            Assert.AreEqual(1, m_Music.Told);
        }

        [Test]
        public void OneThatWontStopIsntAskedForever()
        {
            m_Music.Obeys = false;
            m_Music.Plays = true;
            Run(0f, 1f);
            m_Video.Plays = true;
            Run(1f, 30f);
            Assert.AreEqual(3, m_Music.Told);
            Assert.IsTrue(m_Video.Plays, "and doesn't stop what was started after it");
        }

        [Test]
        public void ACancelledRestDoesntPressPlay()
        {
            var plays = new PlaysOn();
            plays.Sleep(true);
            plays.Cancel();
            plays.Wake(10f);
            Assert.IsFalse(plays.Needs(false, 20f));
        }
    }
}
