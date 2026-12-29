using System.Collections.Generic;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Where apps' windows open: side by side in a flat row ahead of where the user was facing, so they're all parallel. The
    // first is in the middle and each new one goes in the free spot nearest to it: to either side, and then above and below, as the
    // far ends of a long row are seen too much from the side to read.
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

        public void Forget() => m_IsMade = false;

        // Ahead of a head at this heading, unless the row there is still does.
        public void Face(Vector3 head, float yaw)
        {
            if (m_IsMade && Mathf.Abs(Mathf.DeltaAngle(yaw, m_Yaw)) < k_Turned && Vector3.Distance(head, m_Head) < k_Walked)
                return;
            m_IsMade = true;
            m_Head = head;
            m_Yaw = yaw;
        }

        // Where a window of this size goes among the others, given by their middles and sizes, in meters.
        public Pose Place(Vector2 size, IEnumerable<(Vector3 middle, Vector2 size)> others)
        {
            var turn = Quaternion.Euler(0f, m_Yaw, 0f);
            var middle = m_Head + turn * Quaternion.Euler(-M3Theme.k_PanelPitch, 0f, 0f) * Vector3.forward * M3Theme.k_PanelDistance;
            var taken = new List<Rect>();
            foreach (var (at, wide) in others)
            {
                var from = Quaternion.Inverse(turn) * (at - middle);
                if (Mathf.Abs(from.z) < k_Depth)
                    taken.Add(Around(from, wide));
            }
            return new Pose(middle + turn * FreeSpot(size, taken), turn);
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
