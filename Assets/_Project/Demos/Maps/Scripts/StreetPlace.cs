using CardboardXR.Demos.Crunchyroll;
using UnityEngine;

namespace CardboardXR.Demos.Maps
{
    // Where Street View's picture goes on the phone's screen. It's flat and square, a little wider than the view, and drawn for the way the head looked a
    // few frames ago. Put where that was, rather than where the head looks now, the street stays still as the head turns, and level as it tilts. The street is
    // far away, so both eyes see it in the same directions: Google has no depth to show. The lens bends more than this can (SheetPlace), so what's
    // toward the edges of the view bows a little.
    public static class StreetPlace
    {
        // Points in the view the picture is fitted at, as tangents from straight ahead: well inside, where the lens and the eye are at their best.
        public const float k_Fit = 0.42f;
        // Looking lower than this is at the way back to the map, which lies on the ground (maps-page.html).
        public const float k_DownPitch = -40f;

        // From the middle to the edge of the picture, as a tangent, by Google's zoom.
        public static float HalfWidth(float zoom) => Mathf.Pow(2f, 1f - zoom);

        // The way a rotation faces, in degrees: right of the world's ahead, and up.
        public static Vector2 Facing(Quaternion rotation)
        {
            var ahead = rotation * Vector3.forward;
            // Straight up or down, the top or the bottom of the head says which way it's turned.
            var level = Mathf.Abs(ahead.y) > 0.999f ? rotation * Vector3.up * -Mathf.Sign(ahead.y) : ahead;
            return new Vector2(Mathf.Atan2(level.x, level.z) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(ahead.y, -1f, 1f)) * Mathf.Rad2Deg);
        }

        public static Quaternion Rotation(Vector2 facing) => Quaternion.Euler(-facing.y, facing.x, 0f);

        // The four directions it's fitted at, from the head: top left, top right, bottom right, bottom left.
        public static Vector3 Fit(int corner) => new(corner is 1 or 2 ? k_Fit : -k_Fit, corner < 2 ? k_Fit : -k_Fit, 1f);

        // Where a direction in the world is on a picture that was drawn facing this way, in shares from the top left; false behind it.
        public static bool TryOnPicture(Vector3 direction, Vector2 drawn, float half, out Vector2 at)
        {
            var seen = Quaternion.Inverse(Rotation(drawn)) * direction;
            at = default;
            if (seen.z < 0.05f)
                return false;
            at = new Vector2(0.5f + seen.x / seen.z / (2f * half), 0.5f - seen.y / seen.z / (2f * half));
            return true;
        }

        // Kept, as this is asked twice a frame.
        static readonly float[] s_Picture = new float[9];
        static readonly float[] s_Screen = new float[9];
        static readonly float[] s_Back = new float[9];

        // The map from the picture to the screen, from where Fit's four are on each. False if that leaves part of the picture behind the viewer.
        public static bool TryMap(Vector2[] onPicture, Vector2[] onScreen, float[] map)
        {
            var picture = s_Picture;
            var screen = s_Screen;
            if (!SheetPlace.TryMap(onPicture, picture) || !SheetPlace.TryMap(onScreen, screen))
                return false;
            // The first one backward, up to a factor, then the second.
            float a = picture[0], b = picture[1], c = picture[2], d = picture[3], e = picture[4], f = picture[5], g = picture[6], h = picture[7], i = picture[8];
            var back = s_Back;
            (back[0], back[1], back[2], back[3], back[4], back[5], back[6], back[7], back[8]) = (e * i - f * h, c * h - b * i, b * f - c * e, f * g - d * i, a * i - c * g, c * d - a * f, d * h - e * g, b * g - a * h, a * e - b * d);
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                    map[row * 3 + column] = screen[row * 3] * back[column] + screen[row * 3 + 1] * back[3 + column] + screen[row * 3 + 2] * back[6 + column];
            }
            // How far ahead a corner is, against the point in the middle of the four, which is in front.
            var inside = (onPicture[0] + onPicture[2]) / 2f;
            float Ahead(Vector2 at) => map[6] * at.x + map[7] * at.y + map[8];
            var middle = Ahead(inside);
            if (Mathf.Min(Mathf.Min(Ahead(Vector2.zero) / middle, Ahead(Vector2.right) / middle),
                    Mathf.Min(Ahead(Vector2.one) / middle, Ahead(Vector2.up) / middle)) < 0.05f)
                return false;
            var scale = 1f / map[8];
            for (var at = 0; at < 9; at++)
                map[at] *= scale;
            return true;
        }
    }
}
