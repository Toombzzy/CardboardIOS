using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Keeps gestures from starting by accident. An open hand with its back to the user, as they see their own when they just
    // hold it out or take it away, is no gesture: it stops the ones that are on, and none starts while it shows. Nor does one start
    // while the hand sweeps past, or in the first moment after it came into view, when its joints are still settling.
    public sealed class GestureGuard
    {
        // How long the open hand shows before it counts, and how long it's gone before it doesn't, in seconds.
        public const float k_OpenSeconds = 0.12f;
        public const float k_CloseSeconds = 0.08f;
        // How squarely its back faces the user (PalmGesture.Facing, where 1 is the palm).
        public const float k_Back = -0.35f;
        // Across the view, in meters a second: a hand on its way somewhere, for a pinch and for the volume.
        public const float k_Sweeping = 0.7f;
        public const float k_Moving = 0.3f;
        public const float k_SettleSeconds = 0.15f;
        // A palm that faces the user, as it comes up for the menu's button, clicks nothing else: from so soon on, and until so long after.
        public const float k_PalmSeconds = 0.08f;
        public const float k_PalmGoneSeconds = 0.25f;
        // So long after it came into view, moved faster than this (in meters a second) or showed its palm, a hand may only look pinched. Then the fingers have to stay together for
        // k_SureSeconds; otherwise a pinch counts at once.
        public const float k_SureSeconds = 0.12f;
        public const float k_Brisk = 0.4f;
        const float k_NewSeconds = 0.6f;
        const float k_MovedSeconds = 0.3f;
        const float k_PalmSinceSeconds = 0.8f;
        // A shorter loss is the same hand still.
        const float k_LostSeconds = 0.25f;
        const float k_SpeedSeconds = 0.07f;

        // MediaPipe's joints: each finger's tip and the joint in its middle.
        static readonly (int tip, int middle)[] k_Fingers = { (8, 6), (12, 10), (16, 14), (20, 18) };

        Vector3 m_Wrist;
        bool m_HasWrist;
        float m_SeenFor;
        float m_LostFor;
        float m_ChangingFor;
        float m_PalmFor;
        float m_SinceMoved = float.MaxValue;
        float m_SincePalm = float.MaxValue;

        // Whether two hands are making a frame (FrameGesture), which is no pinch, palm or thumbs up. Set by PhotoGestures.
        public static bool Framing { get; set; }

        // Whether the back of an open hand shows.
        public bool IsOpenBack { get; private set; }
        // How fast the hand moves across the view, in meters a second.
        public float Speed { get; private set; }
        public bool MayPinch => !Framing && !IsOpenBack && Speed < k_Sweeping && m_SeenFor >= k_SettleSeconds;
        public bool IsMoving => Speed > k_Moving;
        // Whether the palm faces the user, or did a moment ago.
        public bool IsPalmUp { get; private set; }
        // How long a pinch has to last before it counts, in seconds.
        public float HoldSeconds => IsPalmUp || m_SeenFor < k_NewSeconds || m_SinceMoved < k_MovedSeconds || m_SincePalm < k_PalmSinceSeconds ? k_SureSeconds : 0f;

        // Each frame, with the hand's 21 joints in the world, where the eyes are, and which way its palm faces.
        public void Update(bool seen, IReadOnlyList<Vector3> joints, Vector3 eyes, float facing, float deltaTime)
        {
            if (!seen)
            {
                m_HasWrist = false;
                m_LostFor += deltaTime;
                if (m_LostFor <= k_LostSeconds)
                    return;
                m_SeenFor = m_ChangingFor = Speed = 0f;
                IsOpenBack = IsPalmUp = false;
                m_PalmFor = 0f;
                m_SinceMoved = m_SincePalm = float.MaxValue;
                return;
            }
            m_LostFor = 0f;
            m_SeenFor += deltaTime;
            var wrist = joints[0] - eyes;
            if (m_HasWrist && deltaTime > 0f)
            {
                // How far away it is is the least certain part, and says little about where it's going.
                var across = Vector3.ProjectOnPlane(wrist - m_Wrist, wrist.normalized).magnitude / deltaTime;
                Speed = Mathf.Lerp(Speed, across, 1f - Mathf.Exp(-deltaTime / k_SpeedSeconds));
            }
            m_Wrist = wrist;
            m_HasWrist = true;

            m_SinceMoved = Speed > k_Brisk ? 0f : m_SinceMoved + deltaTime;
            m_SincePalm = IsPalmUp ? 0f : m_SincePalm + deltaTime;
            m_PalmFor = facing > PalmFacingState.k_Show == IsPalmUp ? 0f : m_PalmFor + deltaTime;
            if (m_PalmFor >= (IsPalmUp ? k_PalmGoneSeconds : k_PalmSeconds))
                (IsPalmUp, m_PalmFor) = (!IsPalmUp, 0f);

            var open = facing < k_Back && IsOpen(joints);
            m_ChangingFor = open == IsOpenBack ? 0f : m_ChangingFor + deltaTime;
            if (m_ChangingFor < (open ? k_OpenSeconds : k_CloseSeconds))
                return;
            IsOpenBack = open;
            m_ChangingFor = 0f;
        }

        // All fingers out, and the thumb away from the index finger's tip: with the two together it's a pinch.
        public static bool IsOpen(IReadOnlyList<Vector3> joints)
        {
            var wrist = joints[0];
            var palm = Vector3.Distance(wrist, joints[9]);
            if (palm < 0.03f)
                return false;
            foreach (var (tip, middle) in k_Fingers)
            {
                if (Vector3.Distance(joints[tip], wrist) < Vector3.Distance(joints[middle], wrist) * 1.2f)
                    return false;
            }
            return Vector3.Distance(joints[HandGeometry.ThumbTip], joints[HandGeometry.IndexTip]) > 0.55f * palm;
        }
    }
}
