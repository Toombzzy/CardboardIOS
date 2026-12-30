using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Crunchyroll
{
    // Where a flat page goes on the phone's screen so that each eye sees it on the window: the projective map from the page to the
    // window's four corners as that eye sees them through its lens. Between the corners the lens bends a little more than this can,
    // which shows as slightly bowed edges on a large window. Points on the page and on the screen are shares, from the top left.
    public static class SheetPlace
    {
        // The map from the page (0 to 1 across and down) to four points on the screen, for its corners in the order top left, top right,
        // bottom right, bottom left. Nine numbers in rows, the last 1; false if they make no proper shape.
        public static bool TryMap(Vector2[] to, float[] map)
        {
            var (a, b, c, d) = (to[0], to[1], to[2], to[3]);
            var sum = a - b + c - d;
            var u = b - c;
            var v = d - c;
            var det = u.x * v.y - v.x * u.y;
            if (Mathf.Abs(det) < 1e-7f)
                return false;
            var g = (sum.x * v.y - v.x * sum.y) / det;
            var h = (u.x * sum.y - sum.x * u.y) / det;
            map[0] = b.x - a.x + g * b.x;
            map[1] = d.x - a.x + h * d.x;
            map[2] = a.x;
            map[3] = b.y - a.y + g * b.y;
            map[4] = d.y - a.y + h * d.y;
            map[5] = a.y;
            map[6] = g;
            map[7] = h;
            map[8] = 1f;
            // All of it in front.
            return 1f + g > 0.05f && 1f + h > 0.05f && 1f + g + h > 0.05f;
        }

        public static Vector2 At(float[] map, Vector2 page)
        {
            var w = map[6] * page.x + map[7] * page.y + map[8];
            return new Vector2(map[0] * page.x + map[1] * page.y + map[2], map[3] * page.x + map[4] * page.y + map[5]) / w;
        }

        // The part of the page that stays on each eye's own half of the screen: the two eyes' pictures are one layer shown twice, so what
        // one may not show, neither does. Corners in order, none if nothing is left. The list is the same one each time: this is asked every frame.
        public static List<Vector2> Visible(float[] left, float[] right)
        {
            s_Shape.Clear();
            s_Shape.Add(Vector2.zero);
            s_Shape.Add(Vector2.right);
            s_Shape.Add(Vector2.one);
            s_Shape.Add(Vector2.up);
            Cut(s_Shape, s_Cut, left, -1f);
            Cut(s_Cut, s_Shape, right, 1f);
            return s_Shape;
        }

        static readonly List<Vector2> s_Shape = new();
        static readonly List<Vector2> s_Cut = new();

        static void Cut(List<Vector2> shape, List<Vector2> kept, float[] map, float side)
        {
            float Inside(Vector2 p) => side * (map[0] * p.x + map[1] * p.y + map[2] - 0.5f * (map[6] * p.x + map[7] * p.y + map[8]));
            kept.Clear();
            for (var i = 0; i < shape.Count; i++)
            {
                var (from, to) = (shape[i], shape[(i + 1) % shape.Count]);
                var (a, b) = (Inside(from), Inside(to));
                if (a >= 0f)
                    kept.Add(from);
                if (a >= 0f != b >= 0f)
                    kept.Add(Vector2.Lerp(from, to, a / (a - b)));
            }
        }
    }
}
