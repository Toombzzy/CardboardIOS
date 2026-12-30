using System.Collections.Generic;
using CardboardXR.Interaction;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class ButtonFocusTests
    {
        GameObject m_Head;
        RectTransform m_Panel;
        GazePointer m_Gaze;
        ButtonFocus m_Focus;
        readonly List<string> m_Clicks = new();

        [SetUp]
        public void SetUp()
        {
            m_Clicks.Clear();
            m_Head = new GameObject("Head");
            m_Gaze = m_Head.AddComponent<GazePointer>();
            m_Panel = M3.Canvas("Panel", null, new Vector2(600f, 400f), 2f);
            m_Panel.gameObject.AddComponent<GazeCanvas>();
            m_Panel.position = new Vector3(0f, 0f, 2f);
            m_Focus = new ButtonFocus(m_Gaze);
            // Two rows of three, and one alone under them.
            for (var i = 0; i < 6; i++)
                Add(((char)('A' + i)).ToString(), new Vector2(-150f + i % 3 * 150f, i < 3 ? 100f : 30f));
            Add("Close", new Vector2(0f, -100f));
            Canvas.ForceUpdateCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Panel.gameObject);
            Object.DestroyImmediate(m_Head);
        }

        M3Button Add(string name, Vector2 at) =>
            M3.Button(name, m_Panel, name, M3Button.Variant.Tonal, at, () => m_Clicks.Add(name), width: 100f);

        string Go(params Vector2[] steps)
        {
            var names = "";
            foreach (var step in steps)
            {
                m_Focus.Step(step);
                m_Focus.Update();
                names += (m_Focus.Target != null ? m_Focus.Target.name : "none") + " ";
            }
            return names.TrimEnd();
        }

        [Test]
        public void StepsAlongRowsAndBetweenThem()
        {
            // It starts at the nearest to the middle of the view.
            Assert.AreEqual("E F F C B A A D Close E", Go(Vector2.up, Vector2.right, Vector2.right, Vector2.up, Vector2.left,
                Vector2.left, Vector2.left, Vector2.down, Vector2.down, Vector2.up));
        }

        [Test]
        public void TheRingedButtonIsWhatAPressClicks()
        {
            Go(Vector2.up, Vector2.right);
            m_Gaze.UpdateGaze();
            m_Gaze.ClickPinchTarget();
            Assert.AreEqual(new[] { "F" }, m_Clicks);
            Assert.IsNotNull(m_Focus.Target.transform.Find("Focus Ring"));
        }

        [Test]
        public void SkipsButtonsThatDontWork()
        {
            m_Panel.Find("B").GetComponent<M3Button>().Interactable = false;
            Assert.AreEqual("E D A C", Go(Vector2.up, Vector2.left, Vector2.up, Vector2.right));
        }

        [Test]
        public void LetsGoWhenTheButtonGoesOrThePointerIsTaken()
        {
            Go(Vector2.up);
            m_Panel.Find("E").gameObject.SetActive(false);
            m_Focus.Update();
            Assert.IsNull(m_Focus.Target);
            Assert.IsNull(m_Gaze.RayOverride);
            StringAssert.IsMatch("^[BDF]$|^Close$", Go(Vector2.up), "it goes on nearby");
            m_Gaze.ReturnToHead();
            m_Focus.Update();
            Assert.IsNull(m_Focus.Target);
        }

        [Test]
        public void StaysUnderTheGivenRoot()
        {
            var other = new GameObject("Other");
            m_Focus.Step(Vector2.up, other.transform);
            Assert.IsNull(m_Focus.Target);
            Object.DestroyImmediate(other);
        }

        [Test]
        public void AWideButtonDoesntSkipTheRowBesideIt()
        {
            // A keyboard's space bar, the button to its right, and keys just over both.
            var space = new Rect(0f, 0f, 4f, 0.8f);
            var others = new[] { new Rect(4.1f, 0f, 2f, 0.8f), new Rect(3f, 1f, 0.9f, 0.8f), new Rect(4f, 1f, 0.9f, 0.8f) };
            Assert.AreEqual(0, ButtonFocus.Pick(space, others, Vector2.right));
            Assert.AreEqual(1, ButtonFocus.Pick(space, others, Vector2.up));
            Assert.AreEqual(-1, ButtonFocus.Pick(space, others, Vector2.down));
        }
    }
}
