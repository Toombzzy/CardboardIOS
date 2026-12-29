using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    // A hand rolled into an O, like holding a small tube and looking through it: all the fingers curl round together to meet the
    // thumb, and the hole they leave can be seen into. Held for a moment it recenters (RecenterGesture). A pinch also closes a loop, but a flat
    // one, or with the other fingers somewhere else. The hole is judged from the hand's joints as the eyes see them, so
    // it has to be turned toward the user, open and round.
    public sealed class RingHand
    {
        // How long it's held, in seconds, and how long it may be lost meanwhile.
        public const float k_HoldSeconds = 0.7f;
        public const float k_LostSeconds = 0.12f;
        // It has to be gone for this long before it does anything again.
        public const float k_AgainSeconds = 0.5f;
        // In lengths of the palm, wrist to middle knuckle. The hole's radius between the joints, of which the fingers' own thickness takes
        // about 0.1; how far apart the thumb's and index finger's tips are at most; and one fingertip from the next.
        const float k_Hole = 0.18f;
        const float k_Closed = 0.4f;
        const float k_Together = 0.36f;
        // How round it is: a circle is 1, and a square 0.79.
        const float k_Round = 0.66f;
        // Tracking wavers, so once it's there it may be this much further off.
        const float k_Slack = 1.2f;

        // Around the hole: the thumb from its second joint, then the index finger from its tip to its knuckle.
        static readonly int[] k_Loop = { 2, 3, 4, 8, 7, 6, 5 };
        // The other fingers' joints past the knuckles, which mustn't be in the hole.
        static readonly int[] k_Others = { 10, 11, 12, 14, 15, 16, 18, 19, 20 };
        static readonly Vector2[] s_Seen = new Vector2[HandGeometry.JointCount];

        float m_HeldFor;
        float m_GoneFor = float.PositiveInfinity;
        bool m_Done;

        // Whether a hand shows it now, or did a moment ago.
        public bool IsShown { get; private set; }
        // How much of the time it has been held for, from 0 to 1.
        public float Progress => m_Done ? 1f : Mathf.Clamp01(m_HeldFor / k_HoldSeconds);
        // The middle of the hole and its radius to the joints, in meters.
        public Vector3 Center { get; private set; }
        public float Radius { get; private set; }
        // Counts each time it has been held for long enough.
        public int Count { get; private set; }

        // Each frame, with the hand's joints, or null without a hand, and whether it may begin: not in the middle of a pinch, say.
        public void Update(IReadOnlyList<Vector3> joints, Vector3 eyes, bool mayBegin, float deltaTime)
        {
            if (joints != null && (IsShown || mayBegin) && Read(joints, eyes, IsShown, out var center, out var radius))
            {
                Center = center;
                Radius = radius;
                m_GoneFor = 0f;
                IsShown = true;
                if (m_Done)
                    return;
                m_HeldFor += deltaTime;
                if (m_HeldFor < k_HoldSeconds)
                    return;
                m_Done = true;
                Count++;
                return;
            }
            m_GoneFor += deltaTime;
            if (m_GoneFor > k_LostSeconds)
            {
                IsShown = false;
                m_HeldFor = 0f;
            }
            if (m_GoneFor > k_AgainSeconds)
                m_Done = false;
        }

        // Whether a hand's 21 joints are an O with a clear hole, seen from the eyes. Public, for testing.
        public static bool Read(IReadOnlyList<Vector3> joints, Vector3 eyes, bool isOn, out Vector3 center, out float radius)
        {
            center = default;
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
            var ahead = (center - eyes).normalized;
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
            if (radius < k_Hole / slack * palm || 4f * Mathf.PI * area / (around * around) < k_Round / slack)
                return false;
            foreach (var i in k_Others)
            {
                if (s_Seen[i].magnitude < 0.5f / slack * radius)
                    return false;
            }
            return true;
        }
    }
}
