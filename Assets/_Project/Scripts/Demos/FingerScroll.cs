using System.Collections.Generic;
using CardboardXR.Hands;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Scrolls a page with a pointing finger, as on a phone but in the air: point near the bottom of the page and
    // swipe up to go down it, or down to go up. The page follows the finger, then runs on a little.
    //   A finger in the air is never lifted, so the way back from a swipe would undo it. So a swipe goes one way, and
    // for a moment after it only another the same way counts. Feed it where the finger is on the page.
    public sealed class FingerScroll
    {
        // Where on the page a swipe starts, as a share of its height from the top: from the middle to just below it.
        const float k_StartTop = 0.45f;
        const float k_StartBottom = 1.15f;
        // It's a swipe after this much of the page, at this many pages a second: slower is only pointing.
        const float k_StartShare = 0.05f;
        const float k_StartSpeed = 0.35f;
        // How long the way back is ignored, in seconds.
        const float k_BackSeconds = 0.7f;
        const float k_SmoothSeconds = 0.035f;
        // How the page runs on: the time constant, in seconds, its fastest and when it stops, in pages a second.
        const float k_GlideSeconds = 0.35f;
        const float k_MaxSpeed = 3f;
        const float k_StopSpeed = 0.04f;
        // How far a finger's joints are from the wrist, over the middle joint's: pointing, and curled.
        const float k_Straight = 1.12f;
        const float k_Curled = 1.05f;

        bool m_HasFinger;
        float m_At;
        float m_Speed;
        float m_From;
        int m_Way;
        int m_LastWay;
        float m_SinceSwipe = float.PositiveInfinity;
        float m_Glide;

        // Whether a finger is swiping, or did a moment ago, so a pinch now is part of that and not a press.
        public bool IsBusy => m_Way != 0 || m_SinceSwipe < 0.3f;

        public void Reset()
        {
            m_HasFinger = false;
            m_Way = m_LastWay = 0;
            m_Glide = 0f;
            m_SinceSwipe = float.PositiveInfinity;
        }

        // Each frame: how far to scroll down the page, as a share of its height. at is the finger's share down the page,
        // or null while no finger points at it.
        public float Update(float? at, float deltaTime)
        {
            if (deltaTime <= 0f)
                return 0f;
            m_SinceSwipe += deltaTime;
            var moved = 0f;
            if (at is { } now)
            {
                if (!m_HasFinger)
                {
                    m_HasFinger = true;
                    m_At = m_From = now;
                    m_Speed = 0f;
                }
                var next = Mathf.Lerp(m_At, now, 1f - Mathf.Exp(-deltaTime / k_SmoothSeconds));
                moved = next - m_At;
                m_At = next;
                m_Speed = Mathf.Lerp(m_Speed, moved / deltaTime, 1f - Mathf.Exp(-deltaTime / 0.05f));
            }
            else
            {
                m_HasFinger = false;
            }

            if (m_Way != 0)
            {
                // Lost, stopped or turned back: it runs on from the speed it had.
                if (!m_HasFinger || m_Speed * m_Way <= k_StopSpeed)
                {
                    m_LastWay = m_Way;
                    m_Way = 0;
                    m_SinceSwipe = 0f;
                    m_From = m_At;
                }
                else
                {
                    m_Glide = Mathf.Clamp(-m_Speed, -k_MaxSpeed, k_MaxSpeed);
                    return Mathf.Clamp(-moved, -k_MaxSpeed * deltaTime, k_MaxSpeed * deltaTime);
                }
            }
            else if (m_HasFinger && StartsSwipe())
            {
                // What it took to tell, it catches up with.
                m_Way = m_Speed > 0f ? 1 : -1;
                m_Glide = 0f;
                return Mathf.Clamp(m_From - m_At, -2f * k_StartShare, 2f * k_StartShare);
            }

            if (Mathf.Abs(m_Glide) < k_StopSpeed)
            {
                m_Glide = 0f;
                return 0f;
            }
            var step = m_Glide * deltaTime;
            m_Glide *= Mathf.Exp(-deltaTime / k_GlideSeconds);
            return step;
        }

        bool StartsSwipe()
        {
            var way = m_Speed > 0f ? 1 : -1;
            var goingBack = m_SinceSwipe < k_BackSeconds && way != m_LastWay;
            // Counted from where the finger last rested or turned.
            if (Mathf.Abs(m_Speed) < k_StartSpeed || goingBack || (m_At - m_From) * way < 0f)
            {
                m_From = m_At;
                return false;
            }
            return m_From is >= k_StartTop and <= k_StartBottom && Mathf.Abs(m_At - m_From) >= k_StartShare;
        }

        // Whether a hand's 21 joints point with the index finger alone: it's straight, and at least two of the others are
        // curled.
        public static bool IsPointing(IReadOnlyList<Vector3> joints)
        {
            if (joints == null || joints.Count < HandGeometry.JointCount)
                return false;
            float Reach(int tip) => Vector3.Distance(joints[tip], joints[0]) / Mathf.Max(1e-4f, Vector3.Distance(joints[tip - 2], joints[0]));
            var curled = 0;
            for (var tip = 12; tip <= 20; tip += 4)
                curled += Reach(tip) < k_Curled ? 1 : 0;
            return Reach(HandGeometry.IndexTip) > k_Straight && curled >= 2;
        }
    }
}
