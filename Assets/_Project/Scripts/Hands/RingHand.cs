using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    // A hand rolled into an O, like holding a small tube and looking through it: all the fingers curl round together to meet the
    // thumb, and the hole they leave can be seen into. Held for a moment it recenters (RecenterGesture). A pinch also closes a loop, but a flat
    // one, or with the other fingers somewhere else. The hole is judged from the hand's joints as the camera sees them, so
    // it has to be turned toward the camera, open and round. The depth sensor may also see through it, which makes it sure (HandTracker.SeesThrough), but a
    // small hole is about as fine as it sees, so the O also counts without, only held for longer.
    //   The numbers are from recorded hands: with the first, stricter ones an O was seen in a third of the images, and never for long enough.
    public sealed class RingHand
    {
        // How long it's held, in seconds: with the camera seeing through it, and without. While it isn't seen the time runs back, so an image or
        // two that miss it don't matter.
        public const float k_ThroughSeconds = 0.6f;
        public const float k_HoldSeconds = 1f;
        // It has to be gone for this long before it does anything again.
        public const float k_AgainSeconds = 0.5f;
        // In lengths of the palm, wrist to middle knuckle. The hole's radius between the joints, of which the fingers' own thickness takes
        // about 0.1; how far apart the thumb's and index finger's tips are at most; and one fingertip from the next.
        const float k_Hole = 0.16f;
        const float k_Closed = 0.45f;
        const float k_Together = 0.5f;
        // How round it is: a circle is 1, and a square 0.79.
        const float k_Round = 0.4f;
        // One that's plainly an O, which a pinch with curled fingers hardly ever is: a pinch waits for it (HandInteractorRig).
        const float k_ClearHole = 0.22f;
        const float k_ClearRound = 0.5f;
        // Tracking wavers, so once it's there it may be this much further off.
        const float k_Slack = 1.2f;

        // Around the hole: the thumb from its second joint, then the index finger from its tip to its knuckle.
        static readonly int[] k_Loop = { 2, 3, 4, 8, 7, 6, 5 };
        static readonly Vector2[] s_Seen = new Vector2[HandGeometry.JointCount];

        // From 0 to 1.
        float m_Held;
        float m_GoneFor = float.PositiveInfinity;
        bool m_Done;

        // Whether a hand shows it now, or did a moment ago.
        public bool IsShown => m_Held > 0f;
        // Whether it plainly does right now.
        public bool IsClear { get; private set; }
        // How much of the time it has been held for, from 0 to 1.
        public float Progress => m_Held;
        // The middle of the hole and its radius to the joints, in meters.
        public Vector3 Center { get; private set; }
        public float Radius { get; private set; }
        // Counts each time it has been held for long enough.
        public int Count { get; private set; }

        // Each frame, with the hand's joints, or null without a hand, where the camera is, whether it sees through the hole, and whether the O may count: not
        // while a pinch carries something, say.
        public void Update(IReadOnlyList<Vector3> joints, Vector3 camera, bool seesThrough, bool mayCount, float deltaTime)
        {
            IsClear = false;
            if (joints != null && mayCount && Read(joints, camera, IsShown, out var center, out var radius, out var isClear))
            {
                IsClear = isClear;
                Center = center;
                Radius = radius;
                m_GoneFor = 0f;
                m_Held = Mathf.Min(1f, m_Held + deltaTime / (seesThrough ? k_ThroughSeconds : k_HoldSeconds));
                if (m_Done || m_Held < 1f)
                    return;
                m_Done = true;
                Count++;
                return;
            }
            m_GoneFor += deltaTime;
            m_Held = Mathf.Max(0f, m_Held - deltaTime / k_ThroughSeconds);
            if (m_GoneFor > k_AgainSeconds)
                m_Done = false;
        }

        // Whether a hand's 21 joints are an O with a hole, seen from the camera, and whether that's plain. Public, for testing.
        public static bool Read(IReadOnlyList<Vector3> joints, Vector3 camera, bool isOn, out Vector3 center, out float radius,
            out bool isClear)
        {
            center = default;
            isClear = false;
            radius = 0f;
            var palm = Vector3.Distance(joints[0], joints[9]);
            if (palm < 0.03f)
                return false;
            var slack = isOn ? k_Slack : 1f;
            if (Vector3.Distance(joints[HandGeometry.ThumbTip], joints[HandGeometry.IndexTip]) > k_Closed * slack * palm)
                return false;
            for (var tip = 12; tip <= 20; tip += 4)
            {
                if (Vector3.Distance(joints[tip], joints[tip - 4]) > k_Together * slack * palm)
                    return false;
            }

            foreach (var i in k_Loop)
                center += joints[i] / k_Loop.Length;
            var ahead = (center - camera).normalized;
            var right = Vector3.Cross(Vector3.up, ahead);
            if (right.sqrMagnitude < 1e-6f)
                return false;
            right.Normalize();
            var up = Vector3.Cross(ahead, right);
            for (var i = 0; i < s_Seen.Length; i++)
            {
                var from = joints[i] - center;
                s_Seen[i] = new Vector2(Vector3.Dot(from, right), Vector3.Dot(from, up));
            }
            var area = 0f;
            var around = 0f;
            for (var i = 0; i < k_Loop.Length; i++)
            {
                Vector2 a = s_Seen[k_Loop[i]], b = s_Seen[k_Loop[(i + 1) % k_Loop.Length]];
                area += (a.x * b.y - a.y * b.x) / 2f;
                around += Vector2.Distance(a, b);
            }
            area = Mathf.Abs(area);
            if (around < 1e-4f)
                return false;
            // Of a circle that's exactly its radius, and of anything flatter, about the widest that fits.
            radius = 2f * area / around;
            var round = 4f * Mathf.PI * area / (around * around);
            isClear = radius >= k_ClearHole * palm && round >= k_ClearRound;
            return radius >= k_Hole / slack * palm && round >= k_Round / slack;
        }
    }
}
