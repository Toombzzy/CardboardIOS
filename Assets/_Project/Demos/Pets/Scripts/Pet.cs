using System;
using System.Collections.Generic;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // An animal that lives in the real room, on the surfaces AR has found or the room the user scanned: what Bramble and Thistle have in common. It stands on the ground and stays there
    // when AR corrects itself, keeps out of walls, and has a shadow. It walks with RoomWalker. Nothing here needs it to be in view. Logs [Pets].
    public abstract class Pet : MonoBehaviour
    {
        protected const float k_LostSeconds = 1.5f;
        // How much higher than the floor something is that counts as up on it, in meters.
        protected const float k_High = 0.16f;
        // It stays about this near the user, so that it's in the same room.
        protected const float k_Range = 4f;
        const float k_BackSpeed = 0.14f;
        // To another animal, from where one comes down.
        const float k_Apart = 0.45f;

        // From its middle to its nose, its rump and its sides; how high up it measures that; and the room it needs to stand: around its feet, and over them. In meters.
        protected readonly struct Size
        {
            public readonly float Nose, Rump, Side, Middle, Foothold, Headroom;

            public Size(float nose, float rump, float side, float middle, float foothold, float headroom) =>
                (Nose, Rump, Side, Middle, Foothold, Headroom) = (nose, rump, side, middle, foothold, headroom);
        }

        protected RoomWalker m_Walker;
        protected Transform m_Eyes;
        protected RoomMeshView m_Room;
        protected Func<Vector3, float?> m_Ground;
        protected float m_Floor;
        // It's up against something and steps back from it.
        protected bool m_IsCrowded;
        Func<Vector3?> m_Hand;
        PetShadow m_Shadow;
        Light m_Light;
        float m_Lost;

        public abstract string Name { get; }
        public abstract bool IsHere { get; }
        public abstract bool IsInTheAir { get; }
        // What it's up to, in a few words.
        public abstract string Doing { get; }
        public bool IsHigh => IsHere && transform.position.y - m_Floor > k_High;
        // All that are in the room, itself too.
        public IReadOnlyList<Pet> Everyone { get; set; }

        // Where it's about to come down, if it's on its way through the air.
        protected virtual Vector3? LandsAt => null;
        protected abstract Size Takes { get; }
        // Whether it stays where it is, whatever is near.
        protected abstract bool StaysPut { get; }

        // It comes to the user.
        public abstract void Call();
        // It appears on the floor in front of the user, or where they look. False if there's no room.
        public abstract bool Bring();
        // Every frame, before and after everything else has moved. Public, for testing.
        public abstract void Live(float deltaTime, float time);
        public abstract void Move(float deltaTime, float time);
        // There's nothing under it any more, nor anywhere to go.
        protected abstract void Vanish();

        protected void Settle(Transform eyes, RoomMeshView room, Func<Vector3?> hand, Shader catcher, float radius, float length, Vector3 middle, float turnSpeed, Action arrived)
        {
            m_Eyes = eyes;
            m_Room = room;
            m_Hand = hand;
            m_Ground = GroundAt;
            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            gameObject.layer = RoomSurfaces.k_RoomLayer;
            var round = gameObject.AddComponent<CapsuleCollider>();
            round.direction = 2;
            round.radius = radius;
            round.height = length;
            round.center = middle;
            gameObject.AddComponent<RoomObject>();
            m_Walker = gameObject.AddComponent<RoomWalker>();
            m_Walker.Room = room;
            m_Walker.TurnSpeed = turnSpeed;
            m_Walker.enabled = false;
            m_Walker.Arrived += arrived;
            m_Shadow = new PetShadow(null, catcher);
        }

        protected virtual void OnDestroy() => m_Shadow?.Dispose();

        void OnEnable() => ShowPatch();
        void OnDisable() => ShowPatch();
        void ShowPatch() => m_Shadow?.Show(isActiveAndEnabled && IsHere);

        void Update() => Live(Time.deltaTime, Time.time);
        void LateUpdate() => Move(Time.deltaTime, Time.time);

        protected void Show(bool on)
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                renderer.enabled = on;
            GetComponent<RoomObject>().enabled = on;
            ShowPatch();
        }

        protected void Log(string what) => Debug.Log($"[Pets] {Name}: {what}");

        // The user's hand, and how far it is from a place.
        protected (Vector3? hand, float far) Hand(Vector3 from)
        {
            var hand = m_Hand?.Invoke();
            return (hand, hand is { } place ? Vector3.Distance(place, from) : float.MaxValue);
        }

        protected void CastShadow(float ground, float time)
        {
            if (m_Light == null)
                m_Light = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
            m_Shadow.Update(transform.position, ground, m_Light != null ? m_Light.transform.forward : Vector3.down, time, transform);
        }

        float? GroundAt(Vector3 at) => RoomSurfaces.TryHit(at + 0.07f * Vector3.up, Vector3.down, 0.14f, out var hit, transform) ? hit.point.y - transform.position.y : null;

        // ---- Where it stands

        // The place in front of the user, or where they look, with room for it, that's nearest the middle of what they see.
        protected bool TryAhead(out Vector3 place, out Vector3 way, out float far)
        {
            var ahead = PetParts.Flat(m_Eyes.forward);
            ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Vector3.forward;
            for (far = 1.1f; far < 2.3f; far += 0.3f)
                for (var turn = 0; turn < 7; turn++)
                {
                    way = Quaternion.Euler(0f, 14f * ((turn + 1) / 2) * (turn % 2 == 0 ? 1f : -1f), 0f) * ahead;
                    var over = new Vector3(m_Eyes.position.x, m_Eyes.position.y - 0.25f, m_Eyes.position.z) + far * way;
                    if (!RoomSurfaces.TryHit(over, Vector3.down, 2.2f, out var hit, transform) || !IsFoothold(hit.point) || IsTaken(hit.point))
                        continue;
                    place = hit.point;
                    return true;
                }
            place = way = Vector3.zero;
            return false;
        }

        // The lowest thing around is the floor: it may have been put on a table.
        protected float FloorUnder(Vector3 at)
        {
            var lowest = at.y;
            for (var i = 0; i < 16; i++)
            {
                var from = at + Quaternion.Euler(0f, 45f * i, 0f) * ((i < 8 ? 0.6f : 1.2f) * Vector3.forward) + 0.1f * Vector3.up;
                if (RoomSurfaces.TryHit(from, Vector3.down, 1.6f, out var hit, transform) && hit.normal.y > 0.9f)
                    lowest = Mathf.Min(lowest, hit.point.y);
            }
            return lowest;
        }

        protected void Place(Vector3 at, Quaternion turn)
        {
            transform.SetPositionAndRotation(at, turn);
            m_Walker.enabled = true;
            m_Walker.GoOnFromHere();
        }

        // AR corrected itself and the floor is a little higher or lower: it follows. If nothing is left under it, it goes to where there is something.
        protected void KeepOnTheGround(float deltaTime)
        {
            if (RoomSurfaces.TryHit(transform.position + 0.2f * Vector3.up, Vector3.down, 0.4f, out var hit, transform))
            {
                m_Lost = 0f;
                var off = hit.point.y - transform.position.y;
                if (!m_Walker.IsWalking && Mathf.Abs(off) > 0.006f)
                {
                    var high = IsHigh;
                    Place(transform.position + Mathf.Clamp(off, -0.3f * deltaTime, 0.3f * deltaTime) * Vector3.up, transform.rotation);
                    if (!high)
                        m_Floor = transform.position.y;
                }
                return;
            }
            m_Lost += deltaTime;
            if (m_Lost < k_LostSeconds)
                return;
            m_Lost = 0f;
            Log("nothing under it any more");
            if (Bring())
                return;
            m_Walker.enabled = false;
            Vanish();
            Show(false);
        }

        // Out of walls and furniture: its way leads only its middle around them. It steps back from what's nearer than its nose or its sides reach, if there's ground to step on.
        protected void KeepClear(float deltaTime)
        {
            m_IsCrowded = false;
            if (!IsHere || m_Walker.IsWalking || StaysPut)
                return;
            var away = Vector3.zero;
            for (var i = 0; i < 4; i++)
            {
                var way = Quaternion.Euler(0f, transform.eulerAngles.y + 90f * i, 0f) * Vector3.forward;
                var reach = i == 0 ? Takes.Nose : i == 2 ? Takes.Rump : Takes.Side;
                if (RoomSurfaces.TryHit(transform.position + Takes.Middle * Vector3.up, way, reach, out var hit, transform))
                    away -= (reach - hit.distance) * way;
            }
            if (away.magnitude < 0.01f)
                return;
            var next = transform.position + Vector3.ClampMagnitude(away, k_BackSpeed * deltaTime);
            var behind = next + 0.12f * away.normalized;
            if (!RoomSurfaces.TryHit(next + 0.1f * Vector3.up, Vector3.down, 0.2f, out var under, transform) || !RoomSurfaces.TryHit(behind + 0.1f * Vector3.up, Vector3.down, 0.2f, out _, transform) ||
                Mathf.Abs(under.point.y - transform.position.y) > 0.03f)
                return;
            m_IsCrowded = away.magnitude > 0.02f;
            Place(new Vector3(next.x, transform.position.y, next.z), transform.rotation);
        }

        // ---- Where to

        // Flat ground for all its feet, and nothing right over it.
        protected bool IsFoothold(Vector3 at)
        {
            for (var i = 0; i < 4; i++)
            {
                var corner = at + Quaternion.Euler(0f, 45f + 90f * i, 0f) * (Takes.Foothold * Vector3.forward) + 0.08f * Vector3.up;
                if (!RoomSurfaces.TryHit(corner, Vector3.down, 0.16f, out var hit, transform) || hit.normal.y < 0.85f || Mathf.Abs(hit.point.y - at.y) > 0.045f)
                    return false;
            }
            return !RoomSurfaces.TryHit(at + 0.05f * Vector3.up, Vector3.up, Takes.Headroom, out _, transform);
        }

        // Another one is there.
        protected bool IsTaken(Vector3 at)
        {
            if (Everyone != null)
                foreach (var other in Everyone)
                    if (other != null && other != this && other.IsHere && ((other.transform.position - at).magnitude < k_Apart || other.LandsAt is { } to && (to - at).magnitude < k_Apart))
                        return true;
            return false;
        }

        // The nearest of the others that's in the room, or null.
        protected Pet Other()
        {
            Pet nearest = null;
            if (Everyone != null)
                foreach (var other in Everyone)
                    if (other != null && other != this && other.IsHere && (nearest == null ||
                        (other.transform.position - transform.position).sqrMagnitude < (nearest.transform.position - transform.position).sqrMagnitude))
                        nearest = other;
            return nearest;
        }

        protected bool IsClear(Vector3 from, Vector3 to)
        {
            var way = to - from;
            return !RoomSurfaces.TryHit(from, way.normalized, way.magnitude, out _, transform);
        }

        protected bool IsNearUser(Vector3 at) => PetParts.Flat(at - m_Eyes.position).magnitude < Mathf.Max(k_Range, PetParts.Flat(transform.position - m_Eyes.position).magnitude);
    }
}
