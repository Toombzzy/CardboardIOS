using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Which edge of the camera image the hand is about to leave by. Pure, for testing.
    public static class HandEdge
    {
        // The warning starts with a landmark this close to an edge, as a share of the image's size
        // across it, and is full at k_Full.
        public const float k_Start = 0.1f;
        public const float k_Full = 0.02f;

        // How near leaving the hand is, 0 to 1, and the way out in the image (x right, y down).
        public static float Nearest(IReadOnlyList<Vector2> landmarks, int width, int height, out Vector2 wayOut)
        {
            wayOut = Vector2.zero;
            if (width <= 0 || height <= 0)
                return 0f;
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < landmarks.Count; i++)
            {
                var x = landmarks[i].x / width;
                var y = landmarks[i].y / height;
                Check(x, Vector2.left, ref nearest, ref wayOut);
                Check(1f - x, Vector2.right, ref nearest, ref wayOut);
                // The image's y runs down, so its top edge is toward -y.
                Check(y, new Vector2(0f, -1f), ref nearest, ref wayOut);
                Check(1f - y, new Vector2(0f, 1f), ref nearest, ref wayOut);
            }
            return Mathf.InverseLerp(k_Start, k_Full, nearest);
        }

        static void Check(float distance, Vector2 way, ref float nearest, ref Vector2 wayOut)
        {
            if (distance >= nearest)
                return;
            nearest = distance;
            wayOut = way;
        }
    }
}
