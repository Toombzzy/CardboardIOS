using UnityEngine;

namespace CardboardXR.Demos.Crunchyroll
{
    // Where a flat page goes on the phone's screen, bent as the lens needs: a grid of points on the page and where each eye sees them.
    // The lens bends a picture less in its middle than at its edges, so a page pinned only by its corners (SheetPlace) looks bowed and
    // seems to slide as the head turns; small pieces, each in its own place, look flat. Points on the page and on the screen are shares,
    // from the top left. No garbage: it's made for every frame.
    public sealed class SheetMesh
    {
        // Points across and down. With these a piece is off by less than a pixel (SheetMeshTests).
        public const int k_Across = 15;
        public const int k_Down = 9;
        // Page across and down, then screen across and down.
        public const int k_Numbers = 4;
        // Less of a row than this isn't worth showing, and a piece without any width can hang the phone's own drawing.
        const float k_LeastShare = 0.02f;
        const int k_Halvings = 7;

        // Where an eye sees a point of the page; false if it's behind the eye or far out of its view.
        public delegate bool Seen(int eye, Vector2 page, out Vector2 at);

        // Eye by eye, row by row.
        public readonly float[] Points = new float[2 * k_Down * k_Across * k_Numbers];
        // Whether each row of each eye shows at all: a piece needs the row above and below it.
        public readonly int[] Rows = new int[2 * k_Down];

        // Each eye's picture stays on its own half of the screen: a row ends where it would leave it. False if nothing shows.
        public bool Fill(Seen seen, int eyes)
        {
            var any = false;
            for (var eye = 0; eye < 2; eye++)
            {
                for (var row = 0; row < k_Down; row++)
                {
                    var shows = eye < eyes && FillRow(seen, eye, eyes, row);
                    Rows[eye * k_Down + row] = shows ? 1 : 0;
                    any |= shows && row > 0 && Rows[eye * k_Down + row - 1] != 0;
                }
            }
            return any;
        }

        bool FillRow(Seen seen, int eye, int eyes, int row)
        {
            var down = row / (k_Down - 1f);
            int first = -1, last = -1;
            for (var i = 0; i < k_Across; i++)
            {
                if (Put(seen, eye, eyes, row, i, i / (k_Across - 1f), down))
                {
                    if (first < 0)
                        first = i;
                    last = i;
                }
                else if (first >= 0)
                {
                    break;
                }
            }
            if (first < 0)
                return false;
            if (first == 0 && last == k_Across - 1)
                return true;
            var from = first == 0 ? 0f : Edge(seen, eye, eyes, down, first / (k_Across - 1f), (first - 1) / (k_Across - 1f));
            var to = last == k_Across - 1 ? 1f : Edge(seen, eye, eyes, down, last / (k_Across - 1f), (last + 1) / (k_Across - 1f));
            if (to - from < k_LeastShare)
                return false;
            for (var i = 0; i < k_Across; i++)
            {
                if (!Put(seen, eye, eyes, row, i, Mathf.Lerp(from, to, i / (k_Across - 1f)), down))
                    return false;
            }
            return true;
        }

        // The last share that shows, going from one that does to one that doesn't.
        static float Edge(Seen seen, int eye, int eyes, float down, float shown, float hidden)
        {
            for (var i = 0; i < k_Halvings; i++)
            {
                var middle = (shown + hidden) / 2f;
                if (Shows(seen, eye, eyes, new Vector2(middle, down), out _))
                    shown = middle;
                else
                    hidden = middle;
            }
            return shown;
        }

        bool Put(Seen seen, int eye, int eyes, int row, int column, float across, float down)
        {
            var shows = Shows(seen, eye, eyes, new Vector2(across, down), out var at);
            var i = ((eye * k_Down + row) * k_Across + column) * k_Numbers;
            Points[i] = across;
            Points[i + 1] = down;
            Points[i + 2] = at.x;
            Points[i + 3] = at.y;
            return shows;
        }

        static bool Shows(Seen seen, int eye, int eyes, Vector2 page, out Vector2 at)
        {
            if (!seen(eye, page, out at) || !(Mathf.Abs(at.y) < 3f))
                return false;
            var (left, right) = eyes == 1 ? (0f, 1f) : eye == 0 ? (0f, 0.5f) : (0.5f, 1f);
            return at.x >= left && at.x <= right;
        }
    }
}
