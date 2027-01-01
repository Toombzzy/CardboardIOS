using UnityEngine;

namespace CardboardXR.Stereo
{
    // Where the scanned room is in AR's space, kept up to date by one comparison after another (RoomMatch). Each is a
    // centimeter or so off, so small differences are taken in slowly. A big one is AR having jumped, or a comparison gone
    // wrong; only several that agree are believed.
    public sealed class RoomFix
    {
        const float k_Share = 0.25f;
        // The same just after it's found, or while it's off: the first look at a room is the roughest.
        public const float k_QuickShare = 0.6f;
        const float k_Big = 0.12f;
        const float k_BigDegrees = 3f;
        const float k_Agree = 0.06f;
        const float k_AgreeDegrees = 1.5f;
        const int k_ToBelieve = 3;
        // Each time that happens again soon takes twice as many, up to this many times as many. Walking into a room that wasn't scanned looks like the scanned one having moved,
        // over and over: in a log it took the windows along seven times in half a minute (2027-01-01).
        const int k_MostTimes = 8;
        // How many comparisons without one it takes to be forgotten.
        const int k_Calm = 60;
        // Fewer of the points than this on the room's surfaces says nothing about where it is.
        public const float k_Fits = 0.55f;
        // To move everything by a big one at once, this much has to be: where little more than half fits, several places a good way apart do, and a log had the room jump between
        // them three times in four seconds.
        public const float k_FitsToJump = 0.7f;
        // This many comparisons in a row that don't fit, and it has to be looked for again.
        const int k_ToLose = 12;
        public const int k_ToLoseInDoubt = 4;

        Pose m_Other;
        int m_Agreed;
        int m_Unfit;
        int m_Times = 1;
        int m_SinceJump;

        // The room's axes in AR's session space.
        public Pose Room { get; private set; } = Pose.identity;
        public bool IsLost => m_Unfit >= k_ToLose;
        // How far the last comparison was from here, in meters.
        public float LastOff { get; private set; }

        public void Set(Pose room)
        {
            Room = room;
            m_Agreed = m_Unfit = 0;
            LastOff = 0f;
        }

        // AR may have come back somewhere else: a few comparisons that don't fit are enough now.
        public void Doubt()
        {
            m_Agreed = 0;
            m_Times = 1;
            m_Unfit = Mathf.Max(m_Unfit, k_ToLose - k_ToLoseInDoubt);
        }

        // spot is where the user is, in the session: what matters is how far off things are there. True if it jumped.
        public bool Add(Pose room, float share, Vector3 spot, bool quick = false)
        {
            if (++m_SinceJump > k_Calm)
                m_Times = 1;
            if (share < k_Fits)
            {
                m_Unfit++;
                m_Agreed = 0;
                return false;
            }
            var unfit = m_Unfit;
            m_Unfit = 0;
            var off = Off(Room, room, spot, out var turn);
            LastOff = off.magnitude;
            if (LastOff < k_Big && Mathf.Abs(turn) < k_BigDegrees)
            {
                m_Agreed = 0;
                var part = quick ? k_QuickShare : k_Share;
                Room = Moved(Room, spot, turn * part, off * part);
                return false;
            }
            if (share < k_FitsToJump)
            {
                // Neither here nor surely there: after a few of these it's looked for again.
                m_Unfit = unfit + 1;
                m_Agreed = 0;
                return false;
            }
            var agrees = m_Agreed > 0 && Off(m_Other, room, spot, out var otherTurn).magnitude < k_Agree && Mathf.Abs(otherTurn) < k_AgreeDegrees;
            m_Agreed = agrees ? m_Agreed + 1 : 1;
            m_Other = room;
            if (m_Agreed < k_ToBelieve * m_Times)
                return false;
            Set(room);
            m_Times = Mathf.Min(k_MostTimes, m_Times * 2);
            m_SinceJump = 0;
            return true;
        }

        // How one place for the room differs from another at a spot in the session: the turn, in degrees, then the way.
        public static Vector3 Off(Pose from, Pose to, Vector3 spot, out float turn)
        {
            turn = RoomMatch.Heading(to.rotation * Quaternion.Inverse(from.rotation));
            var inRoom = RoomMatch.Inverse(from);
            var there = inRoom.position + inRoom.rotation * spot;
            return to.position + to.rotation * there - spot;
        }

        static Pose Moved(Pose room, Vector3 spot, float turn, Vector3 way)
        {
            var spin = Quaternion.Euler(0f, turn, 0f);
            return new Pose(spot + way + spin * (room.position - spot), spin * room.rotation);
        }
    }
}
