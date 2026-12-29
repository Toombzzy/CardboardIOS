using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Demos.Mario.Tests
{
    public class MarioTests
    {
        string m_Root;
        string m_Game;
        byte[] m_Rom;
        string m_Hash;

        [SetUp]
        public void SetUp()
        {
            m_Root = Path.Combine(Path.GetTempPath(), "mario-" + Guid.NewGuid().ToString("N"));
            m_Game = Path.Combine(m_Root, "Mario64");
            Directory.CreateDirectory(m_Game);
            m_Rom = new byte[] { 1, 2, 3, 4 };
            using var md5 = MD5.Create();
            m_Hash = BitConverter.ToString(md5.ComputeHash(m_Rom)).Replace("-", "").ToLowerInvariant();
        }

        [TearDown]
        public void TearDown() => Directory.Delete(m_Root, true);

        MarioRom.Found Find() => MarioRom.Find(m_Hash, m_Rom.Length, m_Game, m_Root);

        [Test]
        public void FindsTheRomInItsFolderWhateverItsName()
        {
            Assert.AreEqual(MarioRom.Found.None, Find());
            File.WriteAllBytes(Path.Combine(m_Game, "My Game.Z64"), m_Rom);
            Assert.AreEqual(MarioRom.Found.Right, Find());
        }

        [Test]
        public void ItsTileIsThereOnceAFileIs()
        {
            Assert.IsFalse(MarioRom.IsThere(m_Game, m_Root, Path.Combine(m_Root, "missing")));
            File.WriteAllBytes(Path.Combine(m_Root, "any.z64"), new byte[] { 9 });
            Assert.IsTrue(MarioRom.IsThere(m_Game, m_Root));
        }

        [Test]
        public void ARomBesideTheFolderIsCopiedIntoIt()
        {
            File.WriteAllBytes(Path.Combine(m_Root, "mario.z64"), m_Rom);
            Assert.AreEqual(MarioRom.Found.Right, Find());
            CollectionAssert.AreEqual(m_Rom, File.ReadAllBytes(Path.Combine(m_Game, "baserom.us.z64")));
        }

        // As in the ROMs folder, which has other games in it too.
        [Test]
        public void FindsTheRomAmongOtherGames()
        {
            var roms = Path.Combine(m_Root, "ROMs");
            Directory.CreateDirectory(roms);
            File.WriteAllBytes(Path.Combine(roms, "another.z64"), new byte[] { 4, 3, 2, 1 });
            File.WriteAllBytes(Path.Combine(roms, "handheld.nds"), new byte[] { 5 });
            Assert.AreEqual(MarioRom.Found.Wrong, MarioRom.Find(m_Hash, m_Rom.Length, m_Game, roms, m_Root));
            File.WriteAllBytes(Path.Combine(roms, "mario.z64"), m_Rom);
            Assert.AreEqual(MarioRom.Found.Right, MarioRom.Find(m_Hash, m_Rom.Length, m_Game, roms, m_Root));
            Assert.IsTrue(File.Exists(Path.Combine(m_Game, "baserom.us.z64")));
        }

        [Test]
        public void AnotherVersionIsTurnedDownButDoesntHideTheRightOne()
        {
            File.WriteAllBytes(Path.Combine(m_Game, "a.z64"), new byte[] { 4, 3, 2, 1 });
            Assert.AreEqual(MarioRom.Found.Wrong, Find());
            File.WriteAllBytes(Path.Combine(m_Game, "b.z64"), m_Rom);
            Assert.AreEqual(MarioRom.Found.Right, Find());
        }

        [Test]
        public void AMissingFolderIsNoRom()
        {
            Assert.AreEqual(MarioRom.Found.None, MarioRom.Find(m_Hash, 4, Path.Combine(m_Root, "nowhere")));
        }

        // Full screen, the picture reaches both the sides and the top and bottom of the view, or nearly.
        [Test]
        public void FullScreenFillsTheView()
        {
            var size = new Vector2(MarioDemo.k_Width, MarioDemo.k_Height) * UI.M3Theme.DpToMeters(1f, UI.M3Theme.k_PanelDistance);
            var full = size * DemoManager.FullScale(size, 110f);
            Assert.AreEqual(110f, Across(full.x), 1f);
            Assert.AreEqual(88f, Across(full.y), 1f);

            static float Across(float length) => 2f * Mathf.Atan(length / 2f / UI.M3Theme.k_PanelDistance) * Mathf.Rad2Deg;
        }

        // The pictures' size is written down in two places.
        [Test]
        public void ThePictureIsTheSizeTheGameDraws()
        {
            var header = File.ReadAllText("Native/Mario64/cardboard_mario.h");
            StringAssert.Contains($"#define MARIO_WIDTH {MarioNative.k_Width}\n", header.Replace("\r", ""));
            StringAssert.Contains($"#define MARIO_HEIGHT {MarioNative.k_Height}\n", header.Replace("\r", ""));
        }

        [Test]
        public void SaysWhereToPutTheRom()
        {
            StringAssert.Contains("On My iPhone > CardboardXR > ROMs", MarioDemo.Words(MarioRom.Found.None, "CardboardXR"));
        }
    }
}
