using CardboardXR.Demos;
using UnityEngine;

namespace CardboardXR.Demos.Games
{
    // How a game's two screens lie in the window.
    public enum ScreenOrder { OneSmaller, SameSize, Stacked }

    // Where a game's one or two screens go in the window, in dp from the middle of the picture area. Pure, for testing.
    public static class ScreenLayout
    {
        public const float k_Width = 704f;
        // The most a picture is high for that width, as on a television.
        const float k_LeastAspect = 4f / 3f;
        // Between two screens: only a hint of one.
        const float k_Gap = 4f;
        const float k_BigShare = 0.64f;
        // The second screen in the big one's corner, full screen.
        const float k_InsetShare = 0.3f;
        const float k_InsetMargin = 16f;

        // How high two screens over each other may be in the window: more than one alone, or they'd be small.
        const float k_StackHeight = 520f;

        // The most the window has for pictures.
        public static readonly Vector2 Window = new(WorldUi.k_InnerWidth, WorldUi.k_InnerHeight);

        // The picture area for one screen of this shape: in the window only as wide as the picture, and full screen no higher than a television's.
        public static Vector2 One(float aspect, bool full) => !full ? Fit(aspect, Window) : new(k_Width, k_Width / Mathf.Max(aspect, k_LeastAspect));

        public static ScreenOrder Next(ScreenOrder order) => (ScreenOrder)(((int)order + 1) % 3);

        // Two screens of the same shape. upper: over or left of the other, or the big one. shares: how much of their widths the left and right one of two
        // of the same size show (Inside), which then lie against each other, as a 3DS's lower screen is narrower.
        public static (Vector2 area, Rect upper, Rect lower) Two(float aspect, bool full, ScreenOrder order, float leftShare = 1f, float rightShare = 1f)
        {
            if (order == ScreenOrder.OneSmaller)
                return Two(aspect, full);
            var whole = full ? new Vector2(k_Width, k_Width / k_LeastAspect) : Window;
            if (order == ScreenOrder.SameSize)
            {
                var wide = Fit(aspect, new Vector2((whole.x - k_Gap) / (leftShare + rightShare), whole.y));
                float left = wide.x * leftShare, right = wide.x * rightShare, all = left + right + k_Gap;
                return (new Vector2(all, wide.y), new Rect((left - all - wide.x) / 2f, -wide.y / 2f, wide.x, wide.y),
                    new Rect((all - right - wide.x) / 2f, -wide.y / 2f, wide.x, wide.y));
            }
            var size = Fit(aspect, new Vector2(whole.x, ((full ? whole.y : k_StackHeight) - k_Gap) / 2f));
            return (new Vector2(size.x, 2f * size.y + k_Gap), new Rect(-size.x / 2f, k_Gap / 2f, size.x, size.y),
                new Rect(-size.x / 2f, -k_Gap / 2f - size.y, size.x, size.y));
        }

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
            var whole = Window.x - k_Gap;
            var bigWidth = Mathf.Min(Mathf.Round(whole * k_BigShare), Window.y * aspect);
            var big = new Vector2(bigWidth, bigWidth / aspect);
            var smallWidth = whole - bigWidth;
            var small = new Vector2(smallWidth, smallWidth / aspect);
            return (Window, new Rect(-Window.x / 2f, -big.y / 2f, big.x, big.y),
                new Rect(Window.x / 2f - small.x, -big.y / 2f, small.x, small.y));
        }

        // From a place on the lower of two screens, 0 to 1 from its top left, to the same on the whole picture.
        // share: how much of the picture's width the lower screen has, in the middle.
        public static Vector2 OnWhole(Vector2 onLower, float share = 1f) => new(0.5f + (onLower.x - 0.5f) * share, 0.5f + onLower.y / 2f);

        // The place in the middle of another for a screen that has this share of its width.
        public static Rect Inside(Rect place, float share) => new(place.center.x - place.width * share / 2f, place.y, place.width * share, place.height);
    }
}
