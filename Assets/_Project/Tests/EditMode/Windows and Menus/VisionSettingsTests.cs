using System;
using System.Collections.Generic;
using CardboardXR.Demos;
using CardboardXR.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Nothing here sets a VisionSettings value, which would save it on this computer.
    public class VisionSettingsTests
    {
        const float k_ScreenWidth = 0.1466f;
        const float k_ScreenHeight = 0.0657f;

        static VisionSetting Range(float min, float max, float step, float value) =>
            new(VisionPage.Lenses, "test", "Test", "", min, max, step, () => value, v => v.ToString());

        static VisionSetting Choice(float value, params float[] choices) =>
            new(VisionPage.Lenses, "test", "Test", "", choices[0], choices[^1], 1f, () => value, v => v.ToString(), choices);

        static ViewerParams Adjust(ViewerParams viewer, float focal = 0.042f, float spacing = 0.06f, float raise = 0f,
            float distortion = 1f, float fov = 40f) =>
            VisionSettings.Adjust(viewer, k_ScreenHeight, focal, spacing, raise, distortion, new[] { fov, fov, fov, fov });

        [Test]
        public void TheHandIsntIgnoredUnlessTheUserAsksForAWait()
        {
            var wait = VisionSettings.HandWait;
            Assert.AreEqual(0f, wait.Default);
            Assert.AreEqual(0f, wait.Min);
            Assert.AreEqual(6f, wait.Max);
            Assert.IsFalse(RoomBoundary.IsWaiting(0f, 0f), "not even for a frame");
            Assert.IsTrue(RoomBoundary.IsWaiting(5.9f, 6f));
            Assert.IsFalse(RoomBoundary.IsWaiting(6f, 6f));
        }

        [Test]
        public void MotionBlurIsHowLongTheCameraMayTake()
        {
            Assert.AreEqual(1f / 60f, CameraShutter.Longest(100f), 1e-5f, "as long as there is between two images");
            Assert.AreEqual(0.01f, CameraShutter.Longest(VisionSettings.MotionBlur.Default), 1e-5f, "even under lamps on 50 Hz");
            Assert.Less(CameraShutter.Longest(10f), CameraShutter.Longest(20f));
            Assert.Greater(CameraShutter.Longest(0f), 0f);
        }

        [Test]
        public void EverySettingFitsTheMenu()
        {
            var ids = new HashSet<string>();
            foreach (var setting in VisionSettings.All)
            {
                Assert.IsTrue(ids.Add(setting.Id), $"{setting.Id} is used twice");
                Assert.IsNotEmpty(setting.Title, setting.Id);
                Assert.IsNotEmpty(setting.Hint, setting.Id);
                Assert.Less(setting.Min, setting.Max, setting.Id);
                Assert.Greater(setting.Step, 0f, setting.Id);
                Assert.That(setting.Default, Is.InRange(setting.Min, setting.Max), setting.Id);
                Assert.AreEqual(setting.Default, setting.Snap(setting.Default), 1e-3f, $"{setting.Id}'s default isn't on a step");
            }
            foreach (VisionPage page in Enum.GetValues(typeof(VisionPage)))
            {
                Assert.That(VisionSettings.OnPage(page).Count, Is.InRange(1, VisionPanel.k_MaxRows), page.ToString());
                Assert.IsNotEmpty(M3Icons.Glyph(VisionSettings.PageIcon(page)), page.ToString());
            }
            Assert.LessOrEqual(Enum.GetValues(typeof(VisionPage)).Length, VisionPanel.k_MaxPages);
        }

        [Test]
        public void EveryCameraQualityIsFinerThanTheLast()
        {
            Assert.AreEqual("High", VisionSettings.CameraQuality.Text, "unless it was changed on this computer");
            Assert.AreEqual(CameraQuality.Names.Length, VisionSettings.CameraQuality.Choices.Length);
            for (var i = 1; i < CameraQuality.Names.Length; i++)
            {
                var (less, more) = (CameraQuality.At(i - 1), CameraQuality.At(i));
                Assert.GreaterOrEqual(more.Height(1440, 1440), less.Height(1440, 1440));
                Assert.GreaterOrEqual(more.Filter, less.Filter);
                Assert.GreaterOrEqual(more.Eyes, less.Eyes);
                Assert.GreaterOrEqual(more.Outline, less.Outline);
                Assert.Greater(more.Height(1440, 1440) + more.Filter + more.Eyes, less.Height(1440, 1440) + less.Filter + less.Eyes);
            }
            Assert.AreEqual(1440, CameraQuality.At(3f).Height(1440, 3024), "High is as it was");
            Assert.AreEqual(3024, CameraQuality.At(4f).Height(1440, 3024));
        }

        // Only a picture as tall and as quick is worth being larger.
        [Test]
        public void UltraNeverGivesUpTheRateOrTheShapeForSize()
        {
            var usual = new Vector2Int(1920, 1440);
            const int ultra = 4096;
            Assert.IsTrue(CameraFormat.IsBetter(new Vector2Int(4032, 3024), 60, usual, 60, ultra));
            Assert.IsFalse(CameraFormat.IsBetter(new Vector2Int(4032, 3024), 60, usual, 60));
            Assert.IsFalse(CameraFormat.IsBetter(new Vector2Int(4032, 3024), 30, usual, 60, ultra));
            Assert.IsFalse(CameraFormat.IsBetter(new Vector2Int(3840, 2160), 60, usual, 60, ultra));
            Assert.IsTrue(CameraFormat.IsBetter(usual, 60, new Vector2Int(4032, 3024), 60), "and back again");
        }

        [Test]
        public void StepsStopAtTheEnds()
        {
            Assert.AreEqual(42.5f, Range(25f, 70f, 0.5f, 42f).Stepped(1), 1e-4f);
            Assert.AreEqual(70f, Range(25f, 70f, 0.5f, 70f).Stepped(1), 1e-4f);
            Assert.AreEqual(25f, Range(25f, 70f, 0.5f, 25f).Stepped(-1), 1e-4f);
            // A viewer's own number can be outside the range offered.
            Assert.AreEqual(70f, Range(25f, 70f, 0.5f, 90f).Stepped(-1), 1e-4f);
        }

        [Test]
        public void ChoicesStepFromOneToTheNext()
        {
            Assert.AreEqual(4f, Choice(2f, 1f, 2f, 4f, 8f).Stepped(1));
            Assert.AreEqual(8f, Choice(8f, 1f, 2f, 4f, 8f).Stepped(1));
            Assert.AreEqual(1f / 3f, Choice(2f, 1f, 2f, 4f, 8f).Fraction, 1e-5f);
            Assert.AreEqual(60f, Choice(120f, 30f, 60f, 120f).Snap(70f));
        }

        [Test]
        public void TheViewersOwnNumbersChangeNothing()
        {
            var viewer = ViewerParams.CardboardV1;
            var before = new LensDistortion(viewer, k_ScreenWidth, k_ScreenHeight);
            var after = new LensDistortion(Adjust(viewer), k_ScreenWidth, k_ScreenHeight);
            Assert.AreEqual(before.GetFieldOfView(Eye.Left), after.GetFieldOfView(Eye.Left));
            var uv = new Vector2(0.2f, 0.7f);
            Assert.AreEqual(before.TextureUvToScreenUv(uv, Eye.Right), after.TextureUvToScreenUv(uv, Eye.Right));
        }

        [Test]
        public void TheScannedViewerIsNotChanged()
        {
            var viewer = ViewerParams.CardboardV1;
            Adjust(viewer, focal: 0.05f, distortion: 0f, fov: 60f);
            Assert.AreEqual(0.042f, viewer.screenToLensDistance);
            Assert.AreEqual(0.441f, viewer.distortionCoefficients[0]);
            Assert.AreEqual(40f, viewer.leftEyeFieldOfViewAngles[0]);
        }

        // Up on the screen for every kind of viewer, by the distance asked for.
        [TestCase(ViewerParams.VerticalAlignment.Bottom)]
        [TestCase(ViewerParams.VerticalAlignment.Center)]
        [TestCase(ViewerParams.VerticalAlignment.Top)]
        public void PictureHeightMovesTheLensCenterUp(ViewerParams.VerticalAlignment alignment)
        {
            var viewer = ViewerParams.CardboardV1;
            viewer.verticalAlignment = alignment;
            const float raise = 0.004f;
            var before = Center(Adjust(viewer));
            var after = Center(Adjust(viewer, raise: raise));
            Assert.AreEqual(raise / k_ScreenHeight, after.y - before.y, 1e-4f);
            Assert.AreEqual(before.x, after.x, 1e-4f);
        }

        // Where the middle of the lens is on the screen: straight ahead, whatever the view's edges.
        static Vector2 Center(ViewerParams viewer)
        {
            var lens = new LensDistortion(viewer, k_ScreenWidth, k_ScreenHeight);
            var fov = lens.GetFieldOfView(Eye.Left);
            var ahead = new Vector2(Mathf.Tan(fov.x) / (Mathf.Tan(fov.x) + Mathf.Tan(fov.y)),
                Mathf.Tan(fov.z) / (Mathf.Tan(fov.z) + Mathf.Tan(fov.w)));
            return lens.TextureUvToScreenUv(ahead, Eye.Left);
        }

        // The first Cardboard's own numbers stop at 40 degrees each way, where a phone's screen goes on.
        [Test]
        public void SeesAsFarAsTheScreenReaches()
        {
            foreach (var edge in new[] { VisionSettings.OuterEdge, VisionSettings.InnerEdge, VisionSettings.TopEdge, VisionSettings.BottomEdge })
                Assert.GreaterOrEqual(edge.Default, 60f, edge.Title);
            // An iPhone 15 Pro.
            var view = new LensDistortion(Adjust(ViewerParams.CardboardV1, fov: 60f), 0.1411f, 0.0651f).GetFieldOfView(Eye.Left) * Mathf.Rad2Deg;
            Debug.Log($"Outer {view.x:F0}, inner {view.y:F0}, lower {view.z:F0}, upper {view.w:F0}");
            Assert.Greater(view.x, 50f);
            Assert.Greater(view.y, 40f);
            Assert.Greater(view.z, 40f);
            Assert.Greater(view.w, 40f);
        }

        // A wider view gets a larger picture, not a softer one.
        [Test]
        public void AWiderViewIsAsSharp()
        {
            const float perMeter = 1179f / 0.0651f;
            Vector2 Detail(float fov)
            {
                var viewer = Adjust(ViewerParams.CardboardV1, fov: fov);
                var view = new LensDistortion(viewer, 0.1411f, 0.0651f).GetFieldOfView(Eye.Left);
                var size = StereoRig.EyeTextureSize(view, viewer.screenToLensDistance, perMeter, 1.4f);
                Debug.Log($"{fov} degrees: {size.x}x{size.y}");
                Assert.LessOrEqual(Mathf.Max(size.x, size.y), 3072);
                return new Vector2(size.x / (Mathf.Tan(view.x) + Mathf.Tan(view.y)), size.y / (Mathf.Tan(view.z) + Mathf.Tan(view.w)));
            }
            var narrow = Detail(40f);
            var wide = Detail(60f);
            Assert.AreEqual(narrow.x, wide.x, 2f);
            Assert.AreEqual(narrow.y, wide.y, 2f);
            Assert.AreEqual(wide.x, wide.y, 2f);
        }

        // Anything less is drawn small and stretched to the screen, which blurs it and costs a copy.
        [Test]
        public void EveryQualityLevelDrawsTheWholeScreen()
        {
            for (var i = 0; i < QualitySettings.count; i++)
            {
                var pipeline = QualitySettings.GetRenderPipelineAssetAt(i);
                Assert.IsNotNull(pipeline);
                Assert.AreEqual(1f, new UnityEditor.SerializedObject(pipeline).FindProperty("m_RenderScale").floatValue, pipeline.name);
            }
        }

        [Test]
        public void LongerFocalLengthMagnifies()
        {
            // The same angle off the middle lands farther out on the screen.
            float Reach(float focal)
            {
                var viewer = Adjust(ViewerParams.CardboardV1, focal: focal);
                var lens = new LensDistortion(viewer, k_ScreenWidth, k_ScreenHeight);
                var tan = Mathf.Tan(10f * Mathf.Deg2Rad);
                return lens.Distortion.DistortInverse(new Vector2(tan, 0f)).x * focal;
            }
            Assert.Greater(Reach(0.05f), Reach(0.042f));
        }

        // The menu can't reach numbers that break the picture.
        [Test]
        public void EveryExtremeStillDrawsAPicture()
        {
            foreach (var focal in new[] { VisionSettings.FocalLength.Min, VisionSettings.FocalLength.Max })
            foreach (var spacing in new[] { VisionSettings.LensSpacing.Min, VisionSettings.LensSpacing.Max })
            foreach (var raise in new[] { VisionSettings.LensHeight.Min, VisionSettings.LensHeight.Max })
            foreach (var distortion in new[] { VisionSettings.Distortion.Min, VisionSettings.Distortion.Max })
            foreach (var fov in new[] { VisionSettings.OuterEdge.Min, VisionSettings.OuterEdge.Max })
            {
                var viewer = Adjust(ViewerParams.CardboardV1, focal / 1000f, spacing / 1000f, raise / 1000f, distortion / 100f, fov);
                var lens = new LensDistortion(viewer, k_ScreenWidth, k_ScreenHeight);
                var name = $"{focal} mm, {spacing} mm, {raise} mm, {distortion}%, {fov} deg";
                foreach (var eye in new[] { Eye.Left, Eye.Right })
                {
                    var view = lens.GetFieldOfView(eye);
                    for (var i = 0; i < 4; i++)
                        Assert.That(view[i], Is.InRange(0.1f, 1.4f), name);
                    var mesh = lens.CreateDistortionMesh(eye);
                    try
                    {
                        foreach (var vertex in mesh.vertices)
                            Assert.Less(Mathf.Abs(vertex.x) + Mathf.Abs(vertex.y), 10f, name);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(mesh);
                    }
                }
            }
        }
    }
}
