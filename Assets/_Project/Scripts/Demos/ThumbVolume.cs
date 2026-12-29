using System.Collections.Generic;
using CardboardXR.Hands;
using UnityEngine;

namespace CardboardXR.Demos
{
    // The volume by a thumbs up: the thumb upright is full, and turned a quarter to the left, as the user sees it, is silent.
    // Read says what a hand shows. Update makes that a steady volume: the hand is held so for a moment first, the
    // volume moves there from where it was instead of jumping, and the last moment, while the hand opens, doesn't count.
    public sealed class ThumbVolume
    {
        // How long a thumbs up is held before it does anything, in seconds.
        public const float k_HoldSeconds = 0.4f;
        // Without one for this long it's over.
        public const float k_LostSeconds = 0.25f;
        // The volume before the hand opened: what it was this long before the thumbs up was last seen.
        public const float k_BackSeconds = 0.15f;
        // The volume's fastest, in whole ranges a second: nobody wants full volume at once in their ears.
        public const float k_MaxRate = 1.5f;
        const float k_SmoothSeconds = 0.08f;
        // A little off either end counts as the end, in degrees.
        const float k_Ends = 5f;

        // MediaPipe's joints: each finger's tip and the joint in its middle.
        static readonly (int tip, int middle)[] k_Fingers = { (8, 6), (12, 10), (16, 14), (20, 18) };

        readonly Queue<(float time, float level)> m_Before = new();
        float m_Time;
        float m_SeenAt;
        float m_HeldFor;
        float m_Target;

        // Whether a thumbs up is setting the volume, and to what, from 0 to 1.
        public bool IsOn { get; private set; }
        public float Level { get; private set; }

        // The volume a hand's 21 joints show, seen from the eyes; null if it isn't a thumbs up. Less strict once it's on, as
        // tracking wavers.
        public static float? Read(IReadOnlyList<Vector3> joints, Vector3 eyes, bool isOn)
        {
            var wrist = joints[0];
            var palm = Vector3.Distance(wrist, joints[9]);
            if (palm < 0.03f)
                return null;
            var curled = 0;
            foreach (var (tip, middle) in k_Fingers)
            {
                if (Vector3.Distance(joints[tip], wrist) < Vector3.Distance(joints[middle], wrist) * (isOn ? 1.15f : 1f))
                    curled++;
            }
            if (curled < (isOn ? 3 : 4))
                return null;
            var thumb = joints[HandGeometry.ThumbTip] - joints[2];
            var length = thumb.magnitude;
            if (length < 0.85f * (Vector3.Distance(joints[2], joints[3]) + Vector3.Distance(joints[3], joints[4])))
                return null;
            // Away from the fingers: on them it's a fist, or a pinch.
            var apart = (isOn ? 0.4f : 0.5f) * palm;
            if (Vector3.Distance(joints[4], joints[6]) < apart || Vector3.Distance(joints[4], joints[HandGeometry.IndexTip]) < apart)
                return null;

            var ahead = joints[9] - eyes;
            var right = Vector3.Cross(Vector3.up, ahead);
            if (right.sqrMagnitude < 1e-6f)
                return null;
            right.Normalize();
            var up = Vector3.Cross(ahead.normalized, right);
            var across = Vector3.Dot(thumb, right);
            var upward = Vector3.Dot(thumb, up);
            // Pointing at or away from the user it has no angle to speak of.
            if (across * across + upward * upward < length * length * (isOn ? 0.12f : 0.25f))
                return null;
            var angle = Mathf.Atan2(-across, upward) * Mathf.Rad2Deg;
            return angle < (isOn ? -60f : -35f) || angle > (isOn ? 140f : 110f) ? null : 1f - Mathf.InverseLerp(k_Ends, 90f - k_Ends, angle);
        }

        // Each frame, with what the hand shows and the phone's volume. True while it's on, and in the frame it ends.
        public bool Update(float? shown, float phone, float deltaTime)
        {
            m_Time += deltaTime;
            if (!IsOn)
            {
                m_HeldFor = shown.HasValue ? m_HeldFor + deltaTime : 0f;
                if (m_HeldFor < k_HoldSeconds)
                    return false;
                IsOn = true;
                Level = Mathf.Clamp01(phone);
                m_Target = shown.Value;
                m_Before.Clear();
            }
            if (shown is { } wanted)
            {
                m_SeenAt = m_Time;
                m_Target = Mathf.Lerp(m_Target, wanted, 1f - Mathf.Exp(-deltaTime / k_SmoothSeconds));
                Level = Mathf.MoveTowards(Level, m_Target, k_MaxRate * deltaTime);
                m_Before.Enqueue((m_Time, Level));
                while (m_Before.Count > 1 && m_Before.Peek().time < m_Time - k_BackSeconds)
                    m_Before.Dequeue();
            }
            else if (m_Time - m_SeenAt > k_LostSeconds)
            {
                if (m_Before.Count > 0)
                    Level = m_Before.Peek().level;
                Stop();
            }
            return true;
        }

        public void Stop()
        {
            IsOn = false;
            m_HeldFor = 0f;
        }
    }
}
