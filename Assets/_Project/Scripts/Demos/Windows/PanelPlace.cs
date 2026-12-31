using UnityEngine;

namespace CardboardXR.Demos
{
    // Where a panel is in the room. It stays there however the head turns or leans. It comes along only when
    // the user walks (Walk), ending up in front of them, or when they carry it with a pinch (Grab, Carry).
    //   Kept as the place the user stood, and the panel's heading, distance and height from there, so that it's
    // the same distance and height away after a walk.
    public sealed class PanelPlace
    {
        // The head has to go this far from where it was, in meters, before the panel comes along: farther than a
        // lean.
        public const float k_WalkMeters = 0.6f;
        // Slower than this, in m/s, for k_StopSeconds is standing still again. Turning on the spot swings the
        // head around the neck more slowly than this.
        const float k_WalkSpeed = 0.25f;
        const float k_StopSeconds = 0.5f;
        const float k_SpeedSmoothSeconds = 0.15f;
        const float k_PositionSmoothSeconds = 0.35f;
        const float k_TurnSmoothSeconds = 0.5f;
        // Close enough to have arrived, in meters and degrees.
        const float k_ArrivedMeters = 0.02f;
        const float k_ArrivedDegrees = 1f;
        // A pinch carries the panel only once the hand has moved this far, in meters, so one that was only meant
        // to click doesn't.
        public const float k_CarryMeters = 0.02f;
        const float k_CarrySmoothSeconds = 0.05f;
        // Limits of a carried panel's distance along the floor and its height from the eyes, in meters.
        const float k_MinDistance = 0.5f;
        const float k_MaxDistance = 4f;
        public const float k_MaxHeight = 1.5f;
        // How far out a raised or lowered hand goes by itself, for each meter up or down.
        const float k_Swing = 0.5f;

        Vector3 m_Stand;
        float m_Yaw;
        float m_Distance;
        float m_Height;

        float m_TargetYaw;
        Vector3 m_StandVelocity;
        float m_YawVelocity;
        float m_FacingVelocity;
        Vector3 m_LastHead;
        float m_Speed;
        float m_SlowFor;

        Vector3 m_HandFrom;
        float m_YawFrom;
        float m_FacingFrom;
        float m_DistanceFrom;
        float m_HeightFrom;

        public Vector3 Point => m_Stand + Quaternion.Euler(0f, m_Yaw, 0f) * Vector3.forward * m_Distance + Vector3.up * m_Height;

        // Which way the panel is turned around the vertical, in degrees.
        public float Facing { get; private set; }

        public bool IsWalking { get; private set; }

        // Whether a pinch holds it, and whether that has moved it.
        public bool IsHeld { get; private set; }
        public bool IsCarried { get; private set; }

        // Whether it stays exactly where it is: no pinch carries it, and it doesn't come along.
        public bool IsLocked { get; private set; }

        public void Lock(bool locked, Vector3 head)
        {
            IsLocked = locked;
            IsWalking = IsHeld = IsCarried = false;
            // From here on, however far they've walked since.
            StandAt(head, Point);
        }

        public void Put(Vector3 head, Vector3 point, float facing)
        {
            Facing = facing;
            IsWalking = IsHeld = IsCarried = false;
            StandAt(head, point);
        }

        // The view was moved in the world (HeadPoseFusion.Shifted): the panel goes along, to stay where the user sees it.
        public void Shift(Pose by)
        {
            var turn = by.rotation.eulerAngles.y;
            m_Stand = by.rotation * m_Stand + by.position;
            m_LastHead = by.rotation * m_LastHead + by.position;
            m_Yaw += turn;
            m_TargetYaw += turn;
            m_YawFrom += turn;
            m_FacingFrom += turn;
            Facing += turn;
        }

        // The same place, seen from where the head is now.
        void StandAt(Vector3 head, Vector3 point)
        {
            var to = point - head;
            m_Stand = head;
            m_Height = to.y;
            to.y = 0f;
            m_Distance = to.magnitude;
            m_Yaw = m_Distance > 1e-3f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : Facing;
            m_LastHead = head;
            m_Speed = 0f;
        }

        // Each frame, for a panel that comes along: true if it moved.
        public bool Walk(Vector3 head, float headYaw, float deltaTime)
        {
            if (deltaTime <= 0f)
                return false;
            var step = Flat(head - m_LastHead).magnitude / deltaTime;
            m_LastHead = head;
            m_Speed = Mathf.Lerp(m_Speed, step, 1f - Mathf.Exp(-deltaTime / k_SpeedSmoothSeconds));
            if (IsHeld || IsLocked)
                return false;
            if (!IsWalking)
            {
                if (Flat(head - m_Stand).magnitude < k_WalkMeters)
                    return false;
                IsWalking = true;
                m_SlowFor = 0f;
                m_TargetYaw = headYaw;
                m_StandVelocity = Vector3.zero;
                m_YawVelocity = m_FacingVelocity = 0f;
            }

            // The way the user faces counts only while they walk: once they've stopped they can look around.
            if (m_Speed > k_WalkSpeed)
            {
                m_SlowFor = 0f;
                m_TargetYaw = headYaw;
            }
            else
            {
                m_SlowFor += deltaTime;
            }
            m_Stand = Vector3.SmoothDamp(m_Stand, head, ref m_StandVelocity, k_PositionSmoothSeconds, Mathf.Infinity, deltaTime);
            m_Yaw = Mathf.SmoothDampAngle(m_Yaw, m_TargetYaw, ref m_YawVelocity, k_TurnSmoothSeconds, Mathf.Infinity, deltaTime);
            Facing = Mathf.SmoothDampAngle(Facing, m_TargetYaw, ref m_FacingVelocity, k_TurnSmoothSeconds, Mathf.Infinity, deltaTime);
            if (m_SlowFor >= k_StopSeconds && Flat(head - m_Stand).magnitude < k_ArrivedMeters &&
                Mathf.Abs(Mathf.DeltaAngle(m_Yaw, m_TargetYaw)) < k_ArrivedDegrees)
                IsWalking = false;
            return true;
        }

        // A pinch takes hold of it. hand is where it is from the head.
        public void Grab(Vector3 head, Vector3 hand)
        {
            if (IsLocked)
                return;
            StandAt(head, Point);
            IsWalking = IsCarried = false;
            IsHeld = true;
            HoldFrom(hand);
        }

        void HoldFrom(Vector3 hand)
        {
            m_HandFrom = hand;
            m_YawFrom = m_Yaw;
            m_FacingFrom = Facing;
            m_DistanceFrom = m_Distance;
            m_HeightFrom = m_Height;
        }

        // Moves it as the hand moves, by the same angle around the head and in proportion to its reach, so it
        // stays behind the fingers. It goes with the head too.
        public void Carry(Vector3 head, Vector3 hand, float deltaTime)
        {
            if (!IsHeld)
                return;
            if (!IsCarried)
            {
                if ((hand - m_HandFrom).magnitude < k_CarryMeters)
                    return;
                // From here, so that it doesn't jump by what it took to start; and from where the head has got to.
                StandAt(head, Point);
                HoldFrom(hand);
                IsCarried = true;
            }
            var blend = 1f - Mathf.Exp(-deltaTime / k_CarrySmoothSeconds);
            m_Stand = head;
            var reach = Reach(m_HandFrom, hand);
            var turn = Mathf.DeltaAngle(Heading(m_HandFrom), Heading(hand));
            var distance = Mathf.Clamp(m_DistanceFrom * reach, k_MinDistance, k_MaxDistance);
            var rise = Slope(hand) - Slope(m_HandFrom);
            var height = Mathf.Clamp((m_HeightFrom / Mathf.Max(0.05f, m_DistanceFrom) + rise) * distance, -k_MaxHeight, k_MaxHeight);
            m_Yaw = Mathf.LerpAngle(m_Yaw, m_YawFrom + turn, blend);
            Facing = Mathf.LerpAngle(Facing, m_FacingFrom + turn, blend);
            m_Distance = Mathf.Lerp(m_Distance, distance, blend);
            m_Height = Mathf.Lerp(m_Height, height, blend);
        }

        // How much farther out the hand is than it was. A raised arm swings around the shoulder and so out from the head too, which pushed the window away each
        // time it was moved up: that much of it doesn't count. Public, for testing.
        public static float Reach(Vector3 from, Vector3 to)
        {
            var before = Mathf.Max(0.05f, from.magnitude);
            var farther = to.magnitude - before;
            var bySwing = k_Swing * Mathf.Abs(to.y - from.y);
            farther = Mathf.Sign(farther) * Mathf.Max(0f, Mathf.Abs(farther) - bySwing);
            return Mathf.Max(0.05f, before + farther) / before;
        }

        public void LetGo(Vector3 head)
        {
            if (!IsHeld)
                return;
            IsHeld = IsCarried = false;
            StandAt(head, Point);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static float Heading(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        static float Slope(Vector3 v) => v.y / Mathf.Max(0.05f, Flat(v).magnitude);

        // Which way a head faces around the vertical, in degrees, or otherwise when it looks straight up or down.
        public static float HeadYaw(Transform head, float otherwise)
        {
            var flat = Flat(head.forward);
            return flat.sqrMagnitude > 1e-4f ? Heading(flat) : otherwise;
        }
    }
}
