using UnityEngine;

namespace CardboardXR.Stereo
{
    // Keeps something the user left at its place in the scanned room. AR's own anchors move whenever AR corrects its map;
    // the scan doesn't. Once the room is known and the thing has been at rest for a moment, where it is in the room is
    // noted, and it's put there from then on. Carrying it, or knocking it hard, lets go until it's at rest again.
    // While the room isn't known nothing is moved, and it goes back once the room is known again.
    public class RoomHold
    {
        // Longer than CubePhysics takes to call a cube at rest and anchor it again, in seconds.
        public const float k_RestSeconds = 0.6f;
        // In meters per second. A held thing gathers a little speed from gravity between two frames, which isn't a knock.
        public const float k_RestSpeed = 0.03f;
        public const float k_KnockSpeed = 0.25f;

        string m_Room;
        Pose m_InRoom;
        float m_RestFor;

        public bool IsHeld { get; private set; }

        public void Release()
        {
            IsHeld = false;
            m_RestFor = 0f;
        }

        // Each frame, with where the thing and the room are in the world. True if it's held, and then where it belongs.
        public bool Update(Pose at, bool known, string room, Pose roomInWorld, bool carried, float speed, float deltaTime, out Pose place)
        {
            place = at;
            if (carried || speed > k_KnockSpeed)
            {
                Release();
                return false;
            }
            if (!known)
            {
                m_RestFor = 0f;
                return false;
            }
            if (IsHeld && m_Room != room)
                Release();
            if (!IsHeld)
            {
                m_RestFor = speed < k_RestSpeed ? m_RestFor + deltaTime : 0f;
                if (m_RestFor < k_RestSeconds)
                    return false;
                m_Room = room;
                m_InRoom = SavedRoom.InRoom(at, roomInWorld);
                IsHeld = true;
            }
            place = m_InRoom.GetTransformedBy(roomInWorld);
            return true;
        }

        // For something without physics, such as what was painted.
        public void Update(Transform thing, SavedRoom room, float deltaTime)
        {
            if (room == null)
                return;
            var at = new Pose(thing.position, thing.rotation);
            if (Update(at, room.IsKnown, room.Id, room.InWorld, false, 0f, deltaTime, out var place) && IsOff(at, place))
                thing.SetPositionAndRotation(place.position, place.rotation);
        }

        // Too little to see isn't worth waking physics for.
        public static bool IsOff(Pose at, Pose place) =>
            (at.position - place.position).sqrMagnitude > 2.5e-7f || HeadPoseFusion.AngleBetween(at.rotation, place.rotation) > 0.002f;
    }
}
