using UnityEngine;

namespace CardboardXR.Stereo
{
    // How far the view has been left from its right place in the room, and when it's safe to go back. An
    // anchor stays at one real spot, whatever AR does to its own space, so where that spot was in the world at
    // the start is where it belongs.
    //   When AR's position slides off, the anchor's pose doesn't change, so there's nothing to go back to and
    // the slide isn't followed. When AR snaps back and the view carries on from where it was, the spot is
    // seen to be off by the slide, and that's what is put right.
    public sealed class RoomReturn
    {
        // AR has to have been steady this long, in seconds.
        public const float k_SettleSeconds = 4f;
        // An anchor AR moves by more than this, in meters or degrees, is one it hasn't made up its mind about.
        const float k_AnchorMoved = 0.02f;
        const float k_AnchorTurned = 1f;
        // Too little to be worth putting right, in meters and degrees: AR adjusts its anchors by about this all the
        // time. Once started, it goes on to a third of that.
        public const float k_Near = 0.015f;
        public const float k_NearDegrees = 0.4f;
        readonly float m_Near;
        readonly float m_NearDegrees;

        // For an anchor that's measured all the time, just after AR found its place again, it needn't be as long.
        public const float k_QuickSettleSeconds = 1.2f;
        public float SettleSeconds { get; set; } = k_SettleSeconds;

        bool m_HasReference;
        Pose m_World;
        Pose m_Anchor;
        Pose m_SteadyAnchor;
        float m_SteadyFor;

        public bool IsSettled => m_HasReference && m_SteadyFor >= SettleSeconds;
        public bool IsReturning { get; private set; }

        // What's left, in the world: the turn around the vertical, in degrees, and the way.
        public float Turn { get; private set; }
        public Vector3 Way { get; private set; }

        // Where the spot belongs in the world.
        public bool HasPlace => m_HasReference;
        public Pose Place => m_World;

        public RoomReturn(float near = k_Near, float nearDegrees = k_NearDegrees)
        {
            m_Near = near;
            m_NearDegrees = nearDegrees;
        }

        public void Forget()
        {
            m_HasReference = IsReturning = false;
            m_SteadyFor = 0f;
            Turn = 0f;
            Way = Vector3.zero;
        }

        // The world as it is now is right, as after recentering.
        public void Accept(Pose sessionToWorld)
        {
            if (m_HasReference)
                m_World = m_Anchor.GetTransformedBy(sessionToWorld);
            IsReturning = false;
        }

        // The floor looks after the height, so the spot's own is right as it is.
        public void AcceptHeight(Pose sessionToWorld)
        {
            if (m_HasReference)
                m_World.position.y = m_Anchor.GetTransformedBy(sessionToWorld).position.y;
        }

        // Each frame. anchor is in AR's session space, and so are the eyes. trusted: AR is tracking, and nothing
        // says its position is wrong.
        public void Update(Pose sessionToWorld, Pose anchor, Vector3 eyes, bool trusted, float deltaTime)
        {
            if (!m_HasReference)
            {
                m_HasReference = true;
                m_SteadyAnchor = anchor;
                m_World = anchor.GetTransformedBy(sessionToWorld);
            }
            m_Anchor = anchor;
            var moved = Vector3.Distance(anchor.position, m_SteadyAnchor.position) > k_AnchorMoved ||
                        Quaternion.Angle(anchor.rotation, m_SteadyAnchor.rotation) > k_AnchorTurned;
            if (!trusted || moved)
            {
                m_SteadyFor = 0f;
                m_SteadyAnchor = anchor;
            }
            else
            {
                m_SteadyFor += deltaTime;
            }

            var now = anchor.GetTransformedBy(sessionToWorld);
            Turn = Heading(m_World.rotation * Quaternion.Inverse(now.rotation));
            // The eyes, from the spot, as they are and as they would be with the spot in its place.
            var fromSpot = sessionToWorld.rotation * (eyes - anchor.position);
            Way = m_World.position + Quaternion.Euler(0f, Turn, 0f) * fromSpot - (now.position + fromSpot);

            var near = IsReturning ? 1f / 3f : 1f;
            IsReturning = IsSettled && (Way.magnitude > m_Near * near || Mathf.Abs(Turn) > m_NearDegrees * near);
        }

        // The turn around the vertical in a rotation, in degrees, leaving out any tilt.
        static float Heading(Quaternion q) => Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.y, q.w) * Mathf.Rad2Deg);
    }
}
