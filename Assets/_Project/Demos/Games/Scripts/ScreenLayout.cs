using UnityEngine;

namespace CardboardXR.Demos.Games
{
    // Where a game's one or two screens go in the window, in dp from the middle of the picture area. Pure, for testing.
    public static class ScreenLayout
    {
        public const float k_Width = 704f;
        // The most a picture is high for that width, as on a television.
        const float k_LeastAspect = 4f / 3f;
        const float k_Gap = 12f;
        const float k_BigShare = 0.64f;
        // The second screen in the big one's corner, full screen.
        const float k_InsetShare = 0.3f;
        const float k_InsetMargin = 16f;

        // The picture area for one screen of this shape: all of it, but no higher than a television's.
        public static Vector2 One(float aspect) => new(k_Width, k_Width / Mathf.Max(aspect, k_LeastAspect));

        // The biggest of a shape that fits in an area.
        public static Vector2 Fit(float aspect, Vector2 area) =>
            area.x / area.y > aspect ? new Vector2(area.y * aspect, area.y) : new Vector2(area.x, area.x / aspect);

        // Two screens of the same shape. Full screen the big one fills the view and the other is in its corner; in the
        // window they're side by side.
        public static (Vector2 area, Rect big, Rect small) Two(float aspect, bool full)
        {
            if (full)
            {
                var area = new Vector2(k_Width, k_Width / aspect);
                var inset = area * k_InsetShare;
                var corner = new Vector2(area.x / 2f - k_InsetMargin - inset.x, -area.y / 2f + k_InsetMargin);
                return (area, new Rect(-area / 2f, area), new Rect(corner, inset));
            }
            var bigWidth = Mathf.Round((k_Width - k_Gap) * k_BigShare);
            var big = new Vector2(bigWidth, bigWidth / aspect);
            var smallWidth = k_Width - k_Gap - bigWidth;
            var small = new Vector2(smallWidth, smallWidth / aspect);
            return (new Vector2(k_Width, big.y), new Rect(-k_Width / 2f, -big.y / 2f, big.x, big.y),
                new Rect(k_Width / 2f - small.x, -big.y / 2f, small.x, small.y));
        }

        // From a place on the lower of two screens, 0 to 1 from its top left, to the same on the whole picture.
        public static Vector2 OnWhole(Vector2 onLower) => new(onLower.x, 0.5f + onLower.y / 2f);
    }
}
