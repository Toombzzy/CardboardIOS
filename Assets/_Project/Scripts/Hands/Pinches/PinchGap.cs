using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Hands
{
    // How far apart the thumb and index fingertips are, in palm widths, for PinchSensor: about 0.23
    // pinched and 1.8 to 2.1 open. There are two readings and the smaller counts. The gap in the
    // image can read 1.0 to 1.6 in the middle of a real pinch, when one fingertip hides the other,
    // which missed pinches; the model's 3D hand shape keeps them together then. The shape only counts
    // while it fits the image, since it collapses when it doesn't. Pure, for testing.
    public static class PinchGap
    {
        // A shape that misses the palm in the image by more than this share of the image's width isn't
        // used: HandTracker's 25 pixels of 640.
        public const float k_MaxFitError = 25f / 640f;
        // The image's width over the camera's focal length, for its 64 degrees across (SettingsSummoner).
        const float k_FocalLength = 0.8f;

        // The gap from both readings. shape is the model's joints in the image's axes, in any unit.
        public static float Measure(Vector2[] image, Vector3[] shape, Vector2 imageSize)
        {
            var inImage = Vector2.Distance(image[HandGeometry.ThumbTip], image[HandGeometry.IndexTip]) /
                          Mathf.Max(1f, HandGeometry.PalmSpan(image));
            var palm = HandGeometry.PalmSize(shape);
            if (!(palm > 1e-5f))
                return inImage;
            var focal = imageSize.x * k_FocalLength;
            HandGeometry.FitPosition(image, shape, HandGeometry.Palm, new Vector2(focal, focal), imageSize / 2f, out var error);
            if (!(error <= k_MaxFitError * imageSize.x))
                return inImage;
            return Mathf.Min(inImage, FromShape(Vector3.Distance(shape[HandGeometry.ThumbTip], shape[HandGeometry.IndexTip]) / palm));
        }

        // The shape's gap over its palm size on the image gap's scale: the pinch study's 2-3 cm pinched
        // and 9.5-10.4 cm open, over a 5.5 cm palm, against 0.23 and 1.8 to 2.1.
        public static float FromShape(float ratio) => Mathf.Max(0f, 0.23f + (ratio - 0.45f) * 1.3f);

        // The gap that starts a pinch, for the user's Pinch sensitivity (0 to 2).
        public static float CloseRatio => CloseRatioFor(VisionSettings.PinchSensitivity.Value);

        public static float CloseRatioFor(float sensitivity) => sensitivity < 0.5f ? 0.4f : sensitivity < 1.5f ? 0.55f : 0.75f;

        // The same for hand tracking's pinch distances: how many times as far apart as usual.
        public static float DistanceScale =>
            VisionSettings.PinchSensitivity.Value < 0.5f ? 0.8f : VisionSettings.PinchSensitivity.Value < 1.5f ? 1f : 1.2f;
    }
}
