using System.IO;
using System.Linq;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class LicenseTextTests
    {
        [Test]
        public void HeadingsStartBlocksAndAreBold()
        {
            var blocks = LicenseText.Blocks("# Notices\n\n## First\n\nSome text.\n\n## Second\n\nMore text.");
            Assert.AreEqual(3, blocks.Count);
            Assert.AreEqual("<b><size=140%><noparse>Notices</noparse></size></b>", blocks[0]);
            StringAssert.StartsWith("<b><size=120%><noparse>First</noparse></size></b>\n\n", blocks[1]);
            StringAssert.EndsWith("<noparse>More text.</noparse>", blocks[2]);
        }

        [Test]
        public void WrappedLinesJoinAndListItemsBecomeBullets()
        {
            var blocks = LicenseText.Blocks("Parts are ports\n  of the SDK:\n\n- `One.cs` — from one\n  and more\n- Two");
            Assert.AreEqual(1, blocks.Count);
            Assert.AreEqual("<noparse>Parts are ports of the SDK:</noparse>\n\n" +
                            "• <noparse>One.cs — from one and more</noparse>\n• <noparse>Two</noparse>", blocks[0]);
        }

        [Test]
        public void AngleBracketsStayLiteral()
        {
            var blocks = LicenseText.Blocks("Use <b>this</b> as is");
            Assert.AreEqual("<noparse>Use <b>this</b> as is</noparse>", blocks[0]);
        }

        [Test]
        public void LongTextSplitsAtParagraphs()
        {
            var paragraph = new string('a', 400);
            var text = string.Join("\n\n", Enumerable.Repeat(paragraph, 20));
            var blocks = LicenseText.Blocks(text, 1000);
            Assert.Greater(blocks.Count, 1);
            Assert.IsTrue(blocks.All(b => b.Length <= 1000 + "<noparse></noparse>".Length * 3));
            Assert.AreEqual(20, blocks.Sum(b => b.Split(new[] { "\n\n" }, System.StringSplitOptions.None).Length));
        }

        [Test]
        public void EmptyTextHasNoBlocks()
        {
            Assert.IsEmpty(LicenseText.Blocks(""));
            Assert.IsEmpty(LicenseText.Blocks("\n \n\t\n"));
        }

        // The real files: every block stays well under a canvas mesh's vertex limit.
        [Test]
        public void TheRepositoryFilesFitInBlocks()
        {
            var root = Path.GetDirectoryName(Application.dataPath);
            foreach (var name in new[] { "THIRD_PARTY_NOTICES.md", "LICENSE" })
            {
                var blocks = LicenseText.Blocks(File.ReadAllText(Path.Combine(root, name)));
                Assert.Greater(blocks.Count, 0, name);
                Assert.IsTrue(blocks.All(b => b.Length < 8000), name);
            }
        }
    }
}
