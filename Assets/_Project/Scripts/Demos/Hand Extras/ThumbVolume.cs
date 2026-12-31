using System.Collections.Generic;
using CardboardXR.Hands;
using UnityEngine;

namespace CardboardXR.Demos
{
    // The volume by a thumbs up: the thumb upright is full, and turned a quarter to the left, as the user sees it, is silent.
    // Read says what a hand shows. Update makes that a steady volume: the hand is held so for a moment first, the volume moves there from where it was
    // instead of jumping, and the last moment, while the hand opens, doesn't count. Kept still for a moment the volume settles, and
    // then only a turn that's meant changes it again, so neither a tremble nor taking the thumb away does.
    //   It was fussy once: any one reading that didn't look the part began it over, turning the wrist counted as the hand leaving, a thumb that leaned
    // toward its fist, as it does a little left of upright, stopped being one, and the first volume held for a moment was final. So it's strict
    // about starting, when a wrong guess is heard, and lenient after, when the user watches the wheel.
    public sealed class ThumbVolume
    {
        // How long a thumbs up is held before it does anything, in seconds. A reading missing in between only sets it back a little.
        public const float k_HoldSeconds = 0.4f;
        const float k_SetBack = 1f;
        // Without one for this long it's over.
        public const float k_LostSeconds = 0.6f;
        // The volume before the hand opened: what it was this long before the thumbs up was last seen.
        public const float k_BackSeconds = 0.35f;
        // The thumb this still for this long has settled: in volume, and in seconds. It's off again once it's this far from there for this long.
        public const float k_Still = 0.05f;
        public const float k_ChosenSeconds = 0.8f;
        public const float k_Leave = 0.07f;
        public const float k_LeaveSeconds = 0.35f;
        // The volume's fastest, in whole ranges a second: nobody wants full volume at once in their ears.
        public const float k_MaxRate = 1.5f;
        // The middle one of the readings over this long is believed, so a wrong one now and then does nothing.
        const float k_MiddleSeconds = 0.12f;
        // How long it takes to get to a reading: long for a small difference, which is mostly tremble, and short for a large one, which is meant.
        const float k_SlowSeconds = 0.28f;
        const float k_QuickSeconds = 0.05f;
        const float k_Tremble = 0.03f;
        const float k_Meant = 0.15f;
        // Off either end by this much counts as the end, in degrees: a relaxed thumb isn't quite upright.
        const float k_Ends = 10f;

        // MediaPipe's joints: each finger's tip and the joint in its middle.
        static readonly (int tip, int middle)[] k_Fingers = { (8, 6), (12, 10), (16, 14), (20, 18) };

        // The thumb in the camera's image as the user sees it, x right and y up, which way up is there, and how large the palm is, in any one unit.
        // The angle is surest there: the hand's 3D shape is a guess where its parts hide each other.
        public readonly struct Seen
        {
            public readonly Vector2 Thumb;
            public readonly Vector2 Up;
            public readonly float Palm;

            public Seen(Vector2 thumb, Vector2 up, float palm) => (Thumb, Up, Palm) = (thumb, up, palm);

            // up: the world's, by a head turned this way. Looking straight down it's nowhere, and the view's own does.
            public static Vector2 UpFor(Quaternion head)
            {
                Vector2 up = Quaternion.Inverse(head) * Vector3.up;
                return up.magnitude < 0.2f ? Vector2.up : up.normalized;
            }
        }

        readonly Queue<(float time, float level)> m_Before = new();
        readonly Queue<(float time, float level)> m_Readings = new();
        readonly List<float> m_Sorted = new();
        float m_Time;
        float m_SeenAt;
        float m_HeldFor;
        float m_Target;
        float m_StillAt;
        float m_StillFor;
        float m_AwayFor;

        // Whether a thumbs up is setting the volume, and to what, from 0 to 1.
        public bool IsOn { get; private set; }
        // Whether the volume has settled.
        public bool IsChosen { get; private set; }
        public float Level { get; private set; }

        // The volume a hand's 21 joints show, seen from the eyes; null if it isn't a thumbs up. sure is when the whole hand plainly is one in the
        // image (HandPose): held out level, its fingers hide behind it, and where they are is a guess.
        public static float? Read(IReadOnlyList<Vector3> joints, Vector3 eyes, bool isOn, bool sure = false, Seen? seen = null)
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
            if (curled < (sure ? isOn ? 0 : 1 : isOn ? 2 : 4))
                return null;
            var thumb = joints[HandGeometry.ThumbTip] - joints[2];
            var length = thumb.magnitude;
            if (!(isOn && sure))
            {
                if (length < (isOn ? 0.75f : 0.85f) * (Vector3.Distance(joints[2], joints[3]) + Vector3.Distance(joints[3], joints[4])))
                    return null;
                // Away from the fingers: on them it's a fist, or a pinch. Leaning, it comes near the index finger.
                var apart = (isOn ? 0.25f : 0.5f) * palm;
                if (Vector3.Distance(joints[4], joints[6]) < apart || Vector3.Distance(joints[4], joints[HandGeometry.IndexTip]) < apart)
                    return null;
            }

            float angle;
            if (seen is { } image && image.Thumb.magnitude > (isOn ? 0.25f : 0.4f) * image.Palm)
            {
                angle = Vector2.SignedAngle(image.Up, image.Thumb);
            }
            else
            {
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
                angle = Mathf.Atan2(-across, upward) * Mathf.Rad2Deg;
            }
            return angle < (isOn ? -80f : -40f) || angle > (isOn ? 145f : 110f) ? null : 1f - Mathf.InverseLerp(k_Ends, 90f - k_Ends, angle);
        }

        // Each frame, with what the hand shows, the phone's volume, and whether the hand is on its way somewhere, when what it shows means nothing. True while
        // it's on, and in the frame it ends.
        public bool Update(float? shown, float phone, float deltaTime, bool moving = false)
        {
            m_Time += deltaTime;
            if (!IsOn)
            {
                m_HeldFor = moving ? 0f : shown.HasValue ? m_HeldFor + deltaTime : Mathf.Max(0f, m_HeldFor - k_SetBack * deltaTime);
                if (m_HeldFor < k_HoldSeconds || !shown.HasValue)
                    return false;
                IsOn = true;
                Level = Mathf.Clamp01(phone);
                m_Target = shown.Value;
                m_Before.Clear();
                m_Readings.Clear();
                IsChosen = false;
                m_StillAt = m_Target;
                m_StillFor = m_AwayFor = 0f;
            }
            if (shown is { } wanted)
            {
                m_SeenAt = m_Time;
                // It stays as it is, and goes on when the hand does.
                if (moving)
                {
                    m_Readings.Clear();
                    return true;
                }
                Follow(wanted, deltaTime);
            }
            else if (m_Time - m_SeenAt > k_LostSeconds)
            {
                Cancel();
            }
            return true;
        }

        void Follow(float wanted, float deltaTime)
        {
            wanted = Middle(wanted);
            var off = Mathf.Abs(wanted - m_Target);
            var seconds = Mathf.Lerp(k_SlowSeconds, k_QuickSeconds, Mathf.InverseLerp(k_Tremble, k_Meant, off));
            m_Target = Mathf.Lerp(m_Target, wanted, 1f - Mathf.Exp(-deltaTime / seconds));
            if (IsChosen)
            {
                m_AwayFor = Mathf.Abs(m_Target - Level) > k_Leave ? m_AwayFor + deltaTime : 0f;
                if (m_AwayFor < k_LeaveSeconds)
                    return;
                IsChosen = false;
                m_StillAt = m_Target;
                m_StillFor = m_AwayFor = 0f;
                m_Before.Clear();
            }
            Level = Mathf.MoveTowards(Level, m_Target, k_MaxRate * deltaTime);
            m_Before.Enqueue((m_Time, Level));
            while (m_Before.Count > 1 && m_Before.Peek().time < m_Time - k_BackSeconds)
                m_Before.Dequeue();
            m_StillFor = Mathf.Abs(m_Target - m_StillAt) < k_Still ? m_StillFor + deltaTime : 0f;
            if (m_StillFor == 0f)
                m_StillAt = m_Target;
            IsChosen = m_StillFor >= k_ChosenSeconds && Mathf.Abs(Level - m_Target) < 0.01f;
        }

        float Middle(float reading)
        {
            m_Readings.Enqueue((m_Time, reading));
            while (m_Readings.Peek().time < m_Time - k_MiddleSeconds)
                m_Readings.Dequeue();
            m_Sorted.Clear();
            foreach (var each in m_Readings)
                m_Sorted.Add(each.level);
            m_Sorted.Sort();
            return m_Sorted[m_Sorted.Count / 2];
        }

        // Ends it, at the volume from before the hand began to leave.
        public void Cancel()
        {
            if (IsOn && !IsChosen && m_Before.Count > 0)
                Level = m_Before.Peek().level;
            Stop();
        }

        public void Stop()
        {
            IsOn = false;
            m_HeldFor = 0f;
        }
    }
}
