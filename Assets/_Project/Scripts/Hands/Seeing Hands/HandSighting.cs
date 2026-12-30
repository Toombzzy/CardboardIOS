using UnityEngine;

namespace CardboardXR.Hands
{
    // One hand as Apple's hand model saw it in one camera image (HandVision): its 21 joints in
    // MediaPipe's order, as shares of the image across and down, and how sure the model is of each. Its
    // points sit in slightly different places on the hand than MediaPipe's, so the two are only compared
    // by what they agree on: where the palm is, how it moves, and whether the fingertips touch. Pure,
    // for testing.
    public class HandSighting
    {
        // Joints less sure than this aren't used.
        public const float k_MinConfidence = 0.3f;

        // The camera image's time.
        public long TimeNs;
        // x and y as shares of the image, y down, and the confidence.
        public readonly Vector3[] Joints = new Vector3[HandGeometry.JointCount];

        // For working out a gap: used many times a second, and only by one thread.
        static readonly Vector2[] s_Points = new Vector2[HandGeometry.JointCount];

        public bool HasPalm => Has(HandGeometry.Palm);

        // Whether every joint that places the hand's region (HandRegion.FromLandmarks) is seen.
        public bool HasRegion => Has(HandRegion.TrackingLandmarks);

        bool Has(int[] ids)
        {
            foreach (var id in ids)
            {
                if (!(Joints[id].z >= k_MinConfidence))
                    return false;
            }
            return true;
        }

        // The palm's middle, in pixels of an image this size.
        public Vector2 Palm(int width, int height)
        {
            var sum = Vector2.zero;
            foreach (var id in HandGeometry.Palm)
                sum += new Vector2(Joints[id].x * width, Joints[id].y * height);
            return sum / HandGeometry.Palm.Length;
        }

        public void ToPixels(int width, int height, Vector2[] points)
        {
            for (var i = 0; i < Joints.Length; i++)
                points[i] = new Vector2(Joints[i].x * width, Joints[i].y * height);
        }

        // The gap between the thumb and index fingertips over the palm's size, as HandTracker.PinchRatio;
        // NaN if the model isn't sure of them, as when one hides behind the other.
        public float Gap(int width, int height)
        {
            var thumb = Joints[HandGeometry.ThumbTip];
            var index = Joints[HandGeometry.IndexTip];
            if (!HasPalm || !(thumb.z >= k_MinConfidence) || !(index.z >= k_MinConfidence))
                return float.NaN;
            ToPixels(width, height, s_Points);
            return Vector2.Distance(s_Points[HandGeometry.ThumbTip], s_Points[HandGeometry.IndexTip]) /
                   Mathf.Max(1f, HandGeometry.PalmSpan(s_Points));
        }

        // The palm's size in pixels of an image this size (HandGeometry.PalmSpan).
        public float Span(int width, int height)
        {
            ToPixels(width, height, s_Points);
            return HandGeometry.PalmSpan(s_Points);
        }

        // Which way up Apple's model should read the camera image, as an EXIF orientation, from the
        // screen directions of the image's x and y axes (HandGeometry.ImageAxesOnScreen).
        public static int Orientation(Vector2 imageX, Vector2 imageY)
        {
            if (Mathf.Abs(imageX.x) >= Mathf.Abs(imageX.y))
                return imageX.x >= 0f ? 1 : 3;
            return imageX.y < 0f ? 6 : 8;
        }

        // A point the model gives in the turned image, as shares from its lower left corner, as shares of
        // the camera image from its top left.
        public static Vector2 ToCameraImage(Vector2 point, int orientation)
        {
            var across = point.x;
            var down = 1f - point.y;
            return orientation switch
            {
                3 => new Vector2(1f - across, 1f - down),
                6 => new Vector2(down, 1f - across),
                8 => new Vector2(1f - down, across),
                _ => new Vector2(across, down),
            };
        }
    }
}
