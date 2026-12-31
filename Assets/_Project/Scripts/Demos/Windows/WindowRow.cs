using System.Collections.Generic;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Where apps' windows open: side by side on a circle around the user, upright, level with each other and each turned to face
    // them, so none is seen from the side and their edges don't run off in perspective. The first is ahead of where the user was
    // facing and each new one goes in the free spot nearest to it: around to either side, and then above and below.
    //   Places here are along the circle and up from its middle, in meters, and a window's width is what it takes up of the
    // circle (OnCircle), all as if the circle were M3Theme.k_PanelDistance away. How far away it really is (Aim) only counts in the
    // world: windows look as large from any distance, so what fits beside what stays the same. One nearer a wall than that is put in front of it (Clear).
    //   While the app library or settings menu shows in the middle, windows go to either side of it, and once it closes they come
    // together where it was (Arrange).
    public sealed class WindowRow
    {
        // Between windows side by side, and over each other, where there's the circle too (WindowBadge); in meters.
        public const float k_Gap = 0.05f;
        public const float k_GapAbove = 0.14f;
        // Turning the head or body is easier than looking up or down.
        const float k_UpCost = 2.4f;
        // No window opens with an edge farther around than this, some 135 degrees: past it they'd meet behind the user.
        public const float k_Reach = 4.1f;
        // How far away the windows are, or farther if the middle of the room is, up to this; and never nearer than this for a wall, and how far in front of it.
        public const float k_Distance = 2.6f;
        public const float k_Farthest = 3.4f;
        const float k_Nearest = 1.2f;
        // A window opens this much smaller to the eye than it would at the distance it's made for, as if it were farther off, so the head turns less to the ones beside it.
        public const float k_Apparent = 0.86f;
        const float k_FromWall = 0.15f;
        // The middle of the room is what windows are put toward if it's this near to straight ahead, in degrees, and not where the user stands, in meters.
        const float k_Toward = 40f;
        const float k_InMiddle = 0.7f;
        // From the user to the windows, level.
        static readonly float k_Radius = M3Theme.k_PanelDistance * Mathf.Cos(M3Theme.k_PanelPitch * Mathf.Deg2Rad);
        // A window this much nearer or farther than the circle isn't in its way, in meters.
        const float k_Depth = 0.6f;
        const float k_DepthNearer = 1.1f;
        // The row is made anew where the user is once they've turned or walked this far from it, in degrees and meters.
        const float k_Turned = 55f;
        const float k_Walked = 1.2f;

        Vector3 m_Head;
        float m_Yaw;
        float m_Distance = M3Theme.k_PanelDistance;
        bool m_IsMade;

        // How far it's clear from a place that way, up to a distance, if anything's known of the room.
        public System.Func<Vector3, Vector3, float, float> Clear { get; set; }

        public float Yaw => m_Yaw;

        // Windows whose middles are this near the row's height are in it, rather than over or under it, in meters.
        const float k_Level = 0.3f;
        // As good as in the middle, in meters.
        const float k_Middle = 0.05f;

        public void Forget() => m_IsMade = false;

        // Whether a heading from here is still toward the row.
        public bool IsToward(Vector3 head, float yaw) =>
            m_IsMade && Mathf.Abs(Mathf.DeltaAngle(yaw, m_Yaw)) < k_Turned && Vector3.Distance(head, m_Head) < k_Walked;

        // Turns the row to be ahead of here, whatever it was.
        public void Aim(Vector3 head, float yaw, float distance = M3Theme.k_PanelDistance)
        {
            m_IsMade = true;
            m_Head = head;
            m_Yaw = yaw;
            m_Distance = distance;
        }

        // The view was moved up or down to meet the floor.
        public void Raise(float by) => m_Head.y += by;

        // Which way and how far away the windows go for someone at head who faces along yaw: the middle of the room, if that's about ahead.
        public static (float yaw, float distance) Toward(Vector3 head, float yaw, Vector3? middle)
        {
            if (middle is not { } at)
                return (yaw, k_Distance);
            var to = at - head;
            to.y = 0f;
            var heading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            return to.magnitude < k_InMiddle || Mathf.Abs(Mathf.DeltaAngle(yaw, heading)) > k_Toward
                ? (yaw, k_Distance) : (heading, Mathf.Clamp(to.magnitude, k_Distance, k_Farthest));
        }

        // Ahead of a head at this heading, unless the row there is still does.
        public void Face(Vector3 head, float yaw)
        {
            if (!IsToward(head, yaw))
                Aim(head, yaw);
        }

        Quaternion Turn => Quaternion.Euler(0f, m_Yaw, 0f);

        // The height of the windows' middles over the eyes.
        static readonly float k_Up = M3Theme.k_PanelDistance * Mathf.Sin(M3Theme.k_PanelPitch * Mathf.Deg2Rad);

        // How far away a window at this place is meant to be seen from, for its canvas (M3Canvas).
        public float DistanceOf(Vector3 place)
        {
            var to = place - m_Head;
            to.y = 0f;
            return to.magnitude * M3Theme.k_PanelDistance / k_Radius * k_Apparent;
        }

        // This far from someone at from, or less if there's a wall in the way.
        public float Reach(Vector3 from, Vector3 way, float distance) => Clear == null ? distance
            : Mathf.Max(Mathf.Min(distance, k_Nearest), Mathf.Min(distance, Clear(from, way, distance + k_FromWall) - k_FromWall));

        // A window this size, in meters, by how much of the circle it takes up: flat, it touches the circle at its middle.
        public static Vector2 OnCircle(Vector2 size) => new(2f * k_Radius * Mathf.Atan(size.x * k_Apparent / 2f / k_Radius), size.y * k_Apparent);

        // Where a place is in the row: around and up from its middle. False if it's well inside or outside the circle.
        public bool TryInRow(Vector3 place, out Vector2 at)
        {
            var from = Quaternion.Inverse(Turn) * (place - m_Head);
            var away = Mathf.Max(0.01f, new Vector2(from.x, from.z).magnitude);
            at = new Vector2(Mathf.Atan2(from.x, from.z) * k_Radius, from.y * k_Radius / away - k_Up);
            return m_IsMade && away * M3Theme.k_PanelDistance / m_Distance - k_Radius is > -k_DepthNearer and < k_Depth;
        }

        public Pose InWorld(Vector2 at)
        {
            var turn = Quaternion.Euler(0f, m_Yaw + at.x / k_Radius * Mathf.Rad2Deg, 0f);
            var way = turn * new Vector3(0f, k_Up + at.y, k_Radius) / k_Radius;
            var away = m_Distance * k_Radius / M3Theme.k_PanelDistance;
            // Those level with the row stand upright. One over or under it leans to face the user, or it would be seen from the side.
            var lean = Mathf.Abs(at.y) < k_Level ? 0f : -Mathf.Atan2(k_Up + at.y, k_Radius) * Mathf.Rad2Deg;
            return new Pose(m_Head + way * Reach(m_Head, way, away), turn * Quaternion.Euler(lean, 0f, 0f));
        }

        // Part of the way from one place to another: along the circle if both are on it, as straight across comes nearer the user.
        public Vector3 Between(Vector3 from, Vector3 to, float share)
        {
            if (!TryInRow(from, out var a) || !TryInRow(to, out var b))
                return Vector3.Lerp(from, to, share);
            return InWorld(Vector2.Lerp(a, b, share)).position + (from - InWorld(a).position) * (1f - share) + (to - InWorld(b).position) * share;
        }

        // Where a window of this size goes among the others, given by their middles and sizes, all as OnCircle has them.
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
        // near. Up and down count for more, since the neck and the lenses reach less far that way, and too far around isn't one. Public, for testing.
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
                    if (cost >= least || x != 0f && Mathf.Abs(x) + size.x / 2f > k_Reach || IsTaken(new Vector2(x, y), size, taken))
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
