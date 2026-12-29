using System.Collections.Generic;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Where apps' windows open: side by side in a flat row ahead of where the user was facing, so they're all parallel. The
    // first is in the middle and each new one goes in the free spot nearest to it: to either side, and then above and below, as the
    // far ends of a long row are seen too much from the side to read.
    //   While the app library or settings menu shows in the middle, windows go to either side of it, and once it closes they come
    // together where it was (Arrange).
    public sealed class WindowRow
    {
        // Between windows side by side, and over each other, where there's the circle too (WindowBadge); in meters.
        public const float k_Gap = 0.08f;
        public const float k_GapAbove = 0.14f;
        const float k_UpCost = 1.6f;
        // A window this far in front of or behind the row isn't in its way, in meters.
        const float k_Depth = 0.6f;
        // The row is made anew where the user is once they've turned or walked this far from it, in degrees and meters.
        const float k_Turned = 55f;
        const float k_Walked = 1.2f;

        Vector3 m_Head;
        float m_Yaw;
        bool m_IsMade;

        // Windows whose middles are this near the row's height are in it, rather than over or under it, in meters.
        const float k_Level = 0.3f;
        // As good as in the middle, in meters.
        const float k_Middle = 0.05f;

        public void Forget() => m_IsMade = false;

        // Whether a heading from here is still toward the row.
        public bool IsToward(Vector3 head, float yaw) =>
            m_IsMade && Mathf.Abs(Mathf.DeltaAngle(yaw, m_Yaw)) < k_Turned && Vector3.Distance(head, m_Head) < k_Walked;

        // Turns the row to be ahead of here, whatever it was.
        public void Aim(Vector3 head, float yaw)
        {
            m_IsMade = true;
            m_Head = head;
            m_Yaw = yaw;
        }

        // Ahead of a head at this heading, unless the row there is still does.
        public void Face(Vector3 head, float yaw)
        {
            if (!IsToward(head, yaw))
                Aim(head, yaw);
        }

        Quaternion Turn => Quaternion.Euler(0f, m_Yaw, 0f);

        Vector3 Middle => m_Head + Turn * Quaternion.Euler(-M3Theme.k_PanelPitch, 0f, 0f) * Vector3.forward * M3Theme.k_PanelDistance;

        // Where a place is in the row: across and up from its middle. False if it's well in front of or behind it.
        public bool TryInRow(Vector3 place, out Vector2 at)
        {
            var from = Quaternion.Inverse(Turn) * (place - Middle);
            at = from;
            return m_IsMade && Mathf.Abs(from.z) < k_Depth;
        }

        public Pose InWorld(Vector2 at) => new(Middle + Turn * at, Turn);

        // Where a window of this size goes among the others, given by their middles and sizes, in meters.
        // The middle is kept free for a menu this wide, if there is one.
        public Pose Place(Vector2 size, IEnumerable<(Vector3 middle, Vector2 size)> others, float menuWidth = 0f)
        {
            var taken = new List<Rect>();
            if (menuWidth > 0f)
                taken.Add(Column(menuWidth));
            foreach (var (place, wide) in others)
            {
                if (TryInRow(place, out var at))
                    taken.Add(Around(at, wide));
            }
            return InWorld(FreeSpot(size, taken));
        }

        // What a menu in the middle takes: nothing goes over or under it either.
        static Rect Column(float width) => Around(Vector2.zero, new Vector2(width, 20f));

        // Where the middles of these windows go, in the row's own places, all moved at once. Around a menu this wide, each stays on
        // its side of it; without one (0), those side by side come together in the middle, in the order they were. Those over or
        // under them, and any that don't fit for others that stay put, go where there's room. Pure, for testing.
        public static Vector2[] Arrange(IReadOnlyList<Rect> windows, float menuWidth, IReadOnlyList<Rect> others)
        {
            var places = new Vector2[windows.Count];
            var row = new List<int>();
            var rest = new List<int>();
            for (var i = 0; i < windows.Count; i++)
                (Mathf.Abs(windows[i].center.y) < k_Level ? row : rest).Add(i);
            row.Sort((a, b) => windows[a].center.x.CompareTo(windows[b].center.x));
            if (menuWidth > 0f)
            {
                var left = row.FindAll(i => windows[i].center.x < -k_Middle);
                var right = row.FindAll(i => windows[i].center.x > k_Middle);
                foreach (var i in row.FindAll(i => Mathf.Abs(windows[i].center.x) <= k_Middle))
                {
                    if (left.Count < right.Count)
                        left.Add(i);
                    else
                        right.Insert(0, i);
                }
                left.Reverse();
                Line(right, menuWidth / 2f + k_Gap, 1f);
                Line(left, menuWidth / 2f + k_Gap, -1f);
            }
            else
            {
                var wide = -k_Gap;
                foreach (var i in row)
                    wide += windows[i].width + k_Gap;
                Line(row, -wide / 2f, 1f);
            }

            var taken = new List<Rect>(others);
            if (menuWidth > 0f)
                taken.Add(Column(menuWidth));
            if (row.Exists(i => IsTaken(places[i], windows[i].size, taken)))
            {
                rest.AddRange(row);
                row.Clear();
            }
            foreach (var i in row)
                taken.Add(Around(places[i], windows[i].size));
            rest.Sort((a, b) => windows[a].center.sqrMagnitude.CompareTo(windows[b].center.sqrMagnitude));
            foreach (var i in rest)
            {
                places[i] = FreeSpot(windows[i].size, taken);
                taken.Add(Around(places[i], windows[i].size));
            }
            return places;

            // One after another from an edge, to the right (1) or left (-1).
            void Line(List<int> line, float edge, float way)
            {
                foreach (var i in line)
                {
                    places[i] = new Vector2(way * (edge + windows[i].width / 2f), 0f);
                    edge += windows[i].width + k_Gap;
                }
            }
        }

        public static Rect Around(Vector2 middle, Vector2 size) => new(middle - size / 2f, size);

        // The nearest to the middle that a window this size fits, beside the others or over or under them; the right of two as
        // near. Up and down count for more, since the neck and the lenses reach less far that way. Public, for testing.
        public static Vector2 FreeSpot(Vector2 size, IReadOnlyList<Rect> taken)
        {
            var across = new List<float> { 0f };
            var up = new List<float> { 0f };
            foreach (var other in taken)
            {
                across.Add(other.xMax + k_Gap + size.x / 2f);
                across.Add(other.xMin - k_Gap - size.x / 2f);
                up.Add(other.yMax + k_GapAbove + size.y / 2f);
                up.Add(other.yMin - k_GapAbove - size.y / 2f);
            }
            var best = Vector2.zero;
            var least = float.PositiveInfinity;
            foreach (var y in up)
            {
                foreach (var x in across)
                {
                    var cost = new Vector2(x, y * k_UpCost).magnitude - (x > 0f ? 1e-3f : 0f) - (y > 0f ? 5e-4f : 0f);
                    if (cost >= least || IsTaken(new Vector2(x, y), size, taken))
                        continue;
                    least = cost;
                    best = new Vector2(x, y);
                }
            }
            return best;
        }

        static bool IsTaken(Vector2 middle, Vector2 size, IReadOnlyList<Rect> taken)
        {
            foreach (var other in taken)
            {
                var apart = middle - other.center;
                if (Mathf.Abs(apart.x) < (size.x + other.width) / 2f + k_Gap - 1e-4f &&
                    Mathf.Abs(apart.y) < (size.y + other.height) / 2f + k_GapAbove - 1e-4f)
                    return true;
            }
            return false;
        }
    }
}
