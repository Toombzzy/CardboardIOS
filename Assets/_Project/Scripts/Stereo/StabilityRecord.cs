using System.Collections.Generic;

namespace CardboardXR.Stereo
{
    // What can make the view or a screen in it move by itself, or look as if it did.
    public enum StabilityEvent
    {
        // AR's position or heading jumped.
        Jump,
        // The view carried on from where it was in AR's moved space: what the jump, or a gap in tracking,
        // left behind for good.
        Reanchor,
        Lost,
        ScreenMoved,
        ScreenResized,
        Recentered,
    }

    // The latest events and how big they were, and a line or two about them. Times are in seconds, sizes in
    // meters, or 0 for one without.
    public sealed class StabilityRecord
    {
        public const float k_WindowSeconds = 300f;
        const int k_Kept = 256;

        readonly Queue<(StabilityEvent what, float size, float time)> m_Events = new();

        public void Add(StabilityEvent what, float size, float time)
        {
            m_Events.Enqueue((what, size, time));
            if (m_Events.Count > k_Kept)
                m_Events.Dequeue();
        }

        // How many there were in the window before now, and the biggest.
        public int Count(StabilityEvent what, float now, out float largest)
        {
            var count = 0;
            largest = 0f;
            foreach (var each in m_Events)
            {
                if (each.what != what || now - each.time > k_WindowSeconds)
                    continue;
                count++;
                if (each.size > largest)
                    largest = each.size;
            }
            return count;
        }

        public string Tracking(float now)
        {
            var jumps = Count(StabilityEvent.Jump, now, out var jumped);
            var anchors = Count(StabilityEvent.Reanchor, now, out var shifted);
            var losses = Count(StabilityEvent.Lost, now, out _);
            if (jumps + anchors + losses == 0)
                return "Steady";
            return $"{Times(jumps, "jump")}{UpTo(jumped)}, {Times(losses, "loss", "losses")}, {Times(anchors, "shift")}{UpTo(shifted)}";
        }

        public string Screens(float now)
        {
            var moves = Count(StabilityEvent.ScreenMoved, now, out _);
            var resizes = Count(StabilityEvent.ScreenResized, now, out _);
            var recenters = Count(StabilityEvent.Recentered, now, out _);
            return moves + resizes + recenters == 0
                ? "Not moved"
                : $"{Times(moves, "move")}, {Times(resizes, "resize")}, {Times(recenters, "recenter")}";
        }

        static string Times(int count, string one, string many = null) => $"{count} {(count == 1 ? one : many ?? one + "s")}";

        static string UpTo(float size) => size >= 0.005f ? $" up to {size * 100f:F0} cm" : "";
    }
}
