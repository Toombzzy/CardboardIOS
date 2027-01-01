using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // Walks an animated figure through the real room: around the furniture if the room is scanned (RoomPaths), and otherwise straight ahead over the surfaces AR has
    // found, up to where they end. It starts, turns and stops as something with weight does, its feet stay on the surface, and its Animator's "Speed" follows how fast it goes, in
    // meters a second, so the legs keep pace. It keeps its place in the scanned room when AR corrects itself. Add it to the figure, whose pivot is at its feet.
    public class RoomWalker : MonoBehaviour
    {
        [Tooltip("In meters a second.")]
        [SerializeField] float m_WalkSpeed = 0.3f;
        [Tooltip("In degrees a second.")]
        [SerializeField] float m_TurnSpeed = 300f;
        [Tooltip("Optional: the scanned room.")]
        [SerializeField] RoomMeshView m_Room;

        // To its full speed, in seconds.
        const float k_StartSeconds = 0.35f;
        // At a place, in meters.
        const float k_There = 0.02f;
        // How far up and down it looks for the surface, in meters. A larger step down is an edge.
        const float k_Up = 0.15f;
        const float k_Down = 0.15f;
        const float k_FootSeconds = 0.06f;
        static readonly int k_SpeedId = Animator.StringToHash("Speed");

        readonly List<Vector3> m_Corners = new();
        Animator m_Animator;
        bool m_HasSpeed;
        int m_Next;
        // In the room's space while it's known where that is, or else the world's.
        Pose m_At;
        bool m_IsInRoom;

        public RoomMeshView Room
        {
            get => m_Room;
            set => m_Room = value;
        }

        public float Speed { get; private set; }
        // How fast it goes at most, in meters a second.
        public float WalkSpeed
        {
            get => m_WalkSpeed;
            set => m_WalkSpeed = value;
        }

        // How fast it turns at most, in degrees a second.
        public float TurnSpeed
        {
            get => m_TurnSpeed;
            set => m_TurnSpeed = value;
        }

        // A place in the world to turn to where it stands; null for none. Walking comes first.
        public Vector3? Facing { get; set; }
        public bool IsWalking => m_Next < m_Corners.Count;

        // It's where it was going, or as near as it can get.
        public event Action Arrived;

        void Awake()
        {
            m_Animator = GetComponentInChildren<Animator>();
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null)
                return;
            foreach (var parameter in m_Animator.parameters)
                m_HasSpeed |= parameter.nameHash == k_SpeedId && parameter.type == AnimatorControllerParameterType.Float;
        }

        void OnEnable() => GoOnFromHere();

        // Where it was put is where it goes on from. Call it after moving it.
        public void GoOnFromHere()
        {
            m_At = new Pose(transform.position, transform.rotation);
            m_IsInRoom = false;
            Stop();
            Speed = 0f;
        }

        Pose Place
        {
            get
            {
                var pose = Pose.identity;
                if (m_IsInRoom)
                    m_Room.TryGetPlace(out pose);
                return pose;
            }
        }

        // Into the space of the room once it's known, and back out when it no longer is.
        void Settle()
        {
            var known = m_Room != null && m_Room.TryGetPlace(out _);
            if (known == m_IsInRoom)
                return;
            // Out of it, it stands where it was last seen: the room's place is gone by then.
            var world = known ? m_At : new Pose(transform.position, transform.rotation);
            m_IsInRoom = known;
            var place = Place;
            m_At = SavedRoom.InRoom(world, place);
            Stop();
        }

        // Sets off to a place in the world. False if it can't get all the way there; it then goes as near as it can.
        public bool WalkTo(Vector3 world)
        {
            Settle();
            var place = Place;
            var to = Quaternion.Inverse(place.rotation) * (world - place.position);
            m_Next = 0;
            var paths = m_IsInRoom ? m_Room.Paths : null;
            if (paths is { IsReady: true })
                return paths.TryFind(m_At.position, to, m_Corners);
            m_Corners.Clear();
            m_Corners.Add(to);
            return true;
        }

        public void Stop()
        {
            m_Corners.Clear();
            m_Next = 0;
        }

        void Update()
        {
            Settle();
            Step(Time.deltaTime);
        }

        // Public, for testing.
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
                return;
            var place = Place;
            var wanted = 0f;
            var arrived = false;
            if (IsWalking)
            {
                var way = Flat(m_Corners[m_Next] - m_At.position);
                var isLast = m_Next == m_Corners.Count - 1;
                if (way.magnitude < k_There || !isLast && way.magnitude < Speed * deltaTime * 2f)
                {
                    m_Next++;
                    arrived = isLast;
                }
                else
                {
                    var facing = Quaternion.LookRotation(way);
                    m_At.rotation = Turned(m_At.rotation, facing, m_TurnSpeed, deltaTime);
                    // Slower while it still turns, and in time to stop where it's going.
                    var ahead = Mathf.Clamp01(Vector3.Dot(m_At.rotation * Vector3.forward, way.normalized));
                    wanted = m_WalkSpeed * ahead * ahead;
                    if (isLast)
                        wanted = Mathf.Min(wanted, Mathf.Max(0.03f, Mathf.Sqrt(2f * (m_WalkSpeed / k_StartSeconds) * way.magnitude * 0.8f)));
                    Speed = Mathf.MoveTowards(Speed, wanted, m_WalkSpeed / k_StartSeconds * deltaTime);
                    var next = m_At.position + way.normalized * Mathf.Min(way.magnitude, Speed * deltaTime);
                    if (Ground(place, ref next, deltaTime))
                    {
                        m_At.position = next;
                    }
                    else
                    {
                        // An edge, or nothing known there.
                        Stop();
                        arrived = true;
                    }
                }
            }
            if (!IsWalking && Facing is { } target)
            {
                var way = Flat(Quaternion.Inverse(place.rotation) * (target - place.position) - m_At.position);
                if (way.sqrMagnitude > 0.01f)
                    m_At.rotation = Turned(m_At.rotation, Quaternion.LookRotation(way), 0.4f * m_TurnSpeed, deltaTime);
            }
            if (!IsWalking)
                Speed = Mathf.MoveTowards(Speed, 0f, 2f * m_WalkSpeed / k_StartSeconds * deltaTime);
            var world = m_At.GetTransformedBy(place);
            transform.SetPositionAndRotation(world.position, world.rotation);
            if (m_HasSpeed)
                m_Animator.SetFloat(k_SpeedId, Speed);
            if (arrived)
                Arrived?.Invoke();
        }

        // Puts a place on the surface there. Without any it's no place to go.
        bool Ground(Pose place, ref Vector3 at, float deltaTime)
        {
            var world = place.position + place.rotation * at;
            if (!RoomSurfaces.TryHit(world + Vector3.up * k_Up, Vector3.down, k_Up + k_Down, out var under, transform))
                return false;
            var height = (Quaternion.Inverse(place.rotation) * (under.point - place.position)).y;
            at.y = Mathf.Lerp(at.y, height, 1f - Mathf.Exp(-deltaTime / k_FootSeconds));
            return true;
        }

        // Slower toward the end, so that it doesn't stop dead.
        static Quaternion Turned(Quaternion from, Quaternion to, float speed, float deltaTime) =>
            Quaternion.RotateTowards(from, to, Mathf.Min(speed, 6f * Quaternion.Angle(from, to) + 15f) * deltaTime);

        static Vector3 Flat(Vector3 way) => new(way.x, 0f, way.z);
    }
}
