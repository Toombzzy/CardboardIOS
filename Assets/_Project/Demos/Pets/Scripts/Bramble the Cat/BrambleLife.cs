using System;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // Bramble in the real room: does what it feels like (BrambleMind) where there's room for it, on the surfaces AR has found or the room the user scanned. It walks with
    // RoomWalker, and leaps onto and off furniture: it looks for something flat with nothing over it, and only goes if the way through the air is clear.
    [DefaultExecutionOrder(50)]
    public class BrambleLife : Pet
    {
        public const float k_Walk = 0.42f;
        public const float k_Run = 0.95f;
        // How much higher or lower something may be to jump to, in meters.
        public const float k_HighestJump = 1.15f;
        const float k_LowestJump = k_High;
        const float k_FarthestJump = 1.5f;
        const float k_VisitDistance = 0.85f;
        const int k_LooksUp = 30;
        const float k_TurnSpeed = 170f;
        // From its middle to its rump, and the room its tail wants, in meters.
        const float k_ToRump = 0.2f;
        const float k_Tail = 0.3f;
        // All around.
        const int k_Ways = 12;

        enum Step
        {
            // Nowhere yet: there's no floor.
            Nowhere,
            // For a place to leap to, a few in each frame: all at once it would hold up the picture.
            Looking,
            Going,
            Doing,
            Crouching,
            InTheAir,
            Landing,
        }

        BrambleBody m_Body;
        readonly FurBudget m_Budget = new(BrambleBody.k_Shells);
        int m_Logged;
        float m_NextLog;
        BrambleMind m_Mind;
        Step m_Step;
        int m_Looks;
        float m_Since;
        bool m_Arrived;
        Vector3 m_From, m_To;
        float m_LeapSeconds, m_LeapHeight;
        float m_LookUntil;
        Vector3? m_LookAt;
        bool m_LooksAtUser, m_LooksAtOther;
        // What it's about to do here, once it isn't up against something.
        Act m_Wants;

        public Goal Goal => m_Mind?.Goal ?? Goal.Sit;
        public override string Name => "Bramble";
        public override bool IsHere => m_Step != Step.Nowhere;
        public override bool IsInTheAir => m_Step == Step.InTheAir;
        protected override Vector3? LandsAt => m_Step is Step.Crouching or Step.InTheAir ? m_To : null;
        public override string Doing => IsWithUser ? "Here with you" : BrambleMind.Words(Goal, IsHigh);
        public bool IsWithUser => m_Mind is { Goal: Goal.Visit } && m_Step == Step.Doing;
        public BrambleBody Body => m_Body;
        protected override Size Takes => new(0.28f, k_ToRump, 0.1f, 0.16f, 0.11f, 0.36f);
        protected override bool StaysPut => m_Body.Act is Act.Lie or Act.Sleep or Act.Crouch;

        // eyes: the user's. hand: where their hand is, or null.
        public void Initialize(BrambleShape shape, Shader fur, Shader solid, Shader catcher, Transform eyes, RoomMeshView room, Func<Vector3?> hand, int seed)
        {
            m_Mind = new BrambleMind(seed);
            Settle(eyes, room, hand, catcher, 0.075f, 0.42f, new Vector3(0f, 0.16f, 0.01f), k_TurnSpeed, () => m_Arrived = true);
            m_Body = new BrambleBody(transform, shape, fur, solid);
            Show(false);
        }

        protected override void OnDestroy()
        {
            m_Body?.Dispose();
            base.OnDestroy();
        }

        protected override void Vanish()
        {
            m_Step = Step.Nowhere;
            m_Since = 0f;
        }

        public override void Call()
        {
            if (!IsHere)
                return;
            m_Mind.Call();
            // It gets up for it, unless it's in the middle of a leap.
            if (m_Step is Step.Doing or Step.Going or Step.Looking)
                Begin(m_Mind.Next(IsHigh));
        }

        public override bool Bring()
        {
            if (!TryAhead(out var place, out var way, out var far))
                return false;
            m_Floor = FloorUnder(place);
            Place(place, Quaternion.LookRotation(-way));
            Log($"here, {far:0.0} m away{(m_Room != null && m_Room.Paths is { IsReady: true } ? ", with a scanned room to walk in" : "")}");
            Show(true);
            Begin(Goal.Sit);
            return true;
        }

        public override void Live(float deltaTime, float time)
        {
            if (m_Mind == null || deltaTime <= 0f)
                return;
            m_Since += deltaTime;
            if (m_Step == Step.Nowhere)
            {
                // A floor may have been found by now.
                if (m_Since > 0.5f)
                {
                    m_Since = 0f;
                    Bring();
                }
                return;
            }
            m_Mind.Pass(deltaTime);
            switch (m_Step)
            {
                case Step.Looking:
                    Seek();
                    break;
                case Step.Going:
                    Go();
                    break;
                case Step.Doing:
                    // First a step back from a wall that its nose would be in.
                    m_Body.Act = m_IsCrowded && m_Since < 2f ? Act.Stand : m_Wants;
                    if (m_Since > m_Mind.Seconds)
                        Begin(m_Mind.Next(IsHigh));
                    break;
                case Step.Crouching:
                    if (m_Since > 0.65f && IsFacing(m_To))
                        Leap();
                    else if (m_Since > 2.5f)
                        Fail();
                    break;
                case Step.InTheAir:
                    Fly(deltaTime);
                    break;
                case Step.Landing:
                    if (m_Since > 0.28f)
                        Done();
                    break;
            }
            Look(time);
            if (m_Step != Step.InTheAir)
            {
                KeepOnTheGround(deltaTime);
                KeepClear(deltaTime);
            }
        }

        public override void Move(float deltaTime, float time)
        {
            if (!IsHere)
                return;
            var (hand, near) = Hand(transform.position + 0.2f * Vector3.up);
            m_Body.IsPleased = near < 0.24f;
            var layers = m_Budget.Update(deltaTime, StereoRig.GraphicsMs);
            if (layers != m_Logged && time > m_NextLog)
            {
                m_Logged = layers;
                m_NextLog = time + 5f;
                Log($"room for {layers} layers of fur, {Vector3.Distance(m_Eyes.position, transform.position):F1} m away, graphics {StereoRig.GraphicsMs:F0} ms");
            }
            m_Body.IsRough = layers <= FurBudget.k_Fewest;
            m_Body.ShowFur(Mathf.Min(layers, BrambleBody.ShellsAt(Vector3.Distance(m_Eyes.position, transform.position))));
            m_Body.Update(deltaTime, m_Step == Step.InTheAir ? 0f : m_Walker.Speed, near < 0.9f ? hand : m_LooksAtOther && Other() is { } other ? other.transform.position + 0.15f * Vector3.up : m_LooksAtUser ? m_Eyes.position : m_LookAt, m_Ground);
            var back = Flat(-transform.forward).normalized;
            m_Body.TailRoom = RoomSurfaces.TryHit(transform.position + 0.17f * Vector3.up, back, k_ToRump + k_Tail, out var behind, transform) ? behind.distance - k_ToRump : k_Tail;
            var ground = m_Step == Step.InTheAir ? RoomSurfaces.TryHit(transform.position + 0.1f * Vector3.up, Vector3.down, 2f, out var under, transform) ? under.point.y : m_To.y : transform.position.y;
            CastShadow(ground, time);
        }

        // ---- What it does

        void Begin(Goal goal)
        {
            m_Step = Step.Doing;
            m_Since = 0f;
            m_Arrived = false;
            m_Walker.Stop();
            m_Walker.Facing = null;
            m_Walker.WalkSpeed = m_Mind.Runs ? k_Run : k_Walk;
            m_Body.Act = m_Wants = goal switch
            {
                Goal.Sit => Act.Sit,
                Goal.Groom => Act.Groom,
                Goal.Lie => Act.Lie,
                Goal.Sleep => Act.Sleep,
                Goal.Stretch => Act.Stretch,
                _ => Act.Stand,
            };
            switch (goal)
            {
                case Goal.Wander when TryWander(out var place):
                case Goal.Visit when TryVisit(out place):
                    m_Step = Step.Going;
                    m_Walker.WalkTo(place);
                    break;
                case Goal.JumpUp or Goal.JumpDown:
                    m_Step = Step.Looking;
                    m_Looks = 0;
                    break;
                case Goal.Wander:
                    Fail();
                    break;
                case Goal.Visit:
                    SitByUser();
                    break;
            }
        }

        void Seek()
        {
            var up = m_Mind.Goal == Goal.JumpUp;
            if (up ? TryHigher(out var place) : TryEdge(m_Looks, out place))
            {
                m_Step = Step.Going;
                m_Since = 0f;
                m_Walker.WalkTo(place);
            }
            else if (++m_Looks >= (up ? k_LooksUp : k_Ways))
            {
                Fail();
            }
        }

        // It didn't work out: for a moment it just stands there, as if it never meant to.
        void Fail()
        {
            m_Mind.Next(IsHigh, did: false);
            m_Step = Step.Going;
            m_Since = 0f;
            m_Arrived = false;
            m_Body.Act = Act.Stand;
            m_Walker.Facing = null;
            m_Walker.WalkSpeed = k_Walk;
            if (TryWander(out var place))
                m_Walker.WalkTo(place);
        }

        void Done() => Begin(m_Mind.Next(IsHigh));

        void Go()
        {
            // Where it stood up from, it may still be getting up. A way that leads nowhere ends by itself.
            if (!m_Arrived && m_Since < m_Mind.Seconds && (m_Walker.IsWalking || m_Since < 0.8f))
                return;
            m_Walker.Stop();
            switch (m_Mind.Goal)
            {
                case Goal.Visit:
                    SitByUser();
                    break;
                case Goal.JumpUp when CanLeap(transform.position, m_To):
                    Crouch();
                    break;
                case Goal.JumpDown when TryLower(out m_To):
                    Crouch();
                    break;
                case Goal.JumpUp or Goal.JumpDown:
                    Fail();
                    break;
                default:
                    Done();
                    break;
            }
        }

        void SitByUser()
        {
            m_Step = Step.Doing;
            m_Since = 0f;
            m_Body.Act = m_Wants = Act.Sit;
            m_LooksAtUser = true;
            m_Walker.Facing = m_Eyes.position;
        }

        void Crouch()
        {
            m_Step = Step.Crouching;
            m_Since = 0f;
            m_Body.Act = Act.Crouch;
            m_Walker.Facing = m_To;
        }

        bool IsFacing(Vector3 place) => Vector3.Angle(Flat(transform.forward), Flat(place - transform.position)) < 12f;

        void Leap()
        {
            m_Step = Step.InTheAir;
            m_Since = 0f;
            m_From = transform.position;
            m_LeapHeight = Height(m_From, m_To);
            m_LeapSeconds = Mathf.Sqrt(2f * (m_LeapHeight + Mathf.Max(0f, m_To.y - m_From.y)) / 9.8f) + Mathf.Sqrt(2f * (m_LeapHeight + Mathf.Max(0f, m_From.y - m_To.y)) / 9.8f);
            m_Walker.Facing = null;
            m_Walker.enabled = false;
            m_Body.Act = Act.Leap;
        }

        // How far over the higher of the two it goes.
        static float Height(Vector3 from, Vector3 to) => 0.1f + 0.08f * Flat(to - from).magnitude;

        // Where it is on the way, from 0 to 1: as something thrown, under its own weight.
        public static Vector3 InTheAir(Vector3 from, Vector3 to, float share)
        {
            var top = Mathf.Max(from.y, to.y) + Height(from, to);
            float up = Mathf.Sqrt(top - from.y), down = Mathf.Sqrt(top - to.y);
            var at = share * (up + down) - up;
            var place = Vector3.Lerp(from, to, share);
            place.y = top - at * at;
            return place;
        }

        void Fly(float deltaTime)
        {
            var share = Mathf.Clamp01(m_Since / m_LeapSeconds);
            var at = InTheAir(m_From, m_To, share);
            var way = InTheAir(m_From, m_To, Mathf.Min(1f, share + 0.05f)) - InTheAir(m_From, m_To, Mathf.Max(0f, share - 0.05f));
            var flat = Flat(m_To - m_From);
            // Its nose goes along with the way, though not all of it, and it comes down level.
            var pitch = -0.55f * Mathf.Atan2(way.y, Flat(way).magnitude) * Mathf.Rad2Deg * Mathf.Sin(share * Mathf.PI);
            transform.SetPositionAndRotation(at, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat) * Quaternion.Euler(Mathf.Clamp(pitch, -38f, 38f), 0f, 0f),
                1f - Mathf.Exp(-18f * deltaTime)));
            if (share < 1f)
                return;
            Place(m_To, Quaternion.LookRotation(flat));
            m_Step = Step.Landing;
            m_Since = 0f;
            m_Body.Act = Act.Crouch;
            if (m_To.y < m_Floor)
                m_Floor = m_To.y;
        }

        void Look(float time)
        {
            if (time < m_LookUntil)
                return;
            m_LookUntil = time + m_Mind.Between(1.5f, 5f);
            // At the user often, and at whatever else is there.
            m_LooksAtUser = IsWithUser || m_Mind.Between(0f, 1f) < 0.35f;
            // And at a bird, as cats do.
            m_LooksAtOther = !IsWithUser && Other() is { } other && (other.IsInTheAir || m_Mind.Between(0f, 1f) < 0.4f);
            m_LookAt = m_Walker.IsWalking ? null : transform.position + Quaternion.Euler(m_Mind.Between(-18f, 20f), transform.eulerAngles.y + m_Mind.Between(-65f, 65f), 0f) * (2f * Vector3.forward) + 0.28f * Vector3.up;
        }

        // ---- Where to

        static Vector3 Flat(Vector3 way) => PetParts.Flat(way);

        bool TryWander(out Vector3 place)
        {
            var here = transform.position;
            var paths = m_Room != null && m_Room.Paths is { IsReady: true };
            for (var i = 0; i < 14; i++)
            {
                // Mostly on ahead: an animal doesn't turn around at every step.
                var turn = transform.eulerAngles.y + m_Mind.Between(-1f, 1f) * (i < 7 ? 75f : 180f);
                var far = IsHigh ? m_Mind.Between(0.15f, 0.7f) : m_Mind.Between(0.5f, 2.4f);
                place = here + Quaternion.Euler(0f, turn, 0f) * (far * Vector3.forward);
                if (!RoomSurfaces.TryHit(place + 0.2f * Vector3.up, Vector3.down, 0.35f, out var hit, transform) || !IsFoothold(hit.point) || IsTaken(hit.point) || !IsNearUser(hit.point))
                    continue;
                place = hit.point;
                // A scanned room is walked around in; without one it goes straight.
                if (paths && !IsHigh || IsClear(here + 0.12f * Vector3.up, place + 0.12f * Vector3.up))
                    return true;
            }
            place = here;
            return false;
        }

        bool TryVisit(out Vector3 place)
        {
            var ahead = Flat(m_Eyes.forward);
            ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Flat(transform.position - m_Eyes.position).normalized;
            for (var turn = 0; turn < 9; turn++)
            {
                place = Flat(m_Eyes.position) + Quaternion.Euler(0f, 20f * ((turn + 1) / 2) * (turn % 2 == 0 ? 1f : -1f), 0f) * (k_VisitDistance * ahead) + (transform.position.y + 0.2f) * Vector3.up;
                if (!RoomSurfaces.TryHit(place, Vector3.down, 0.35f, out var hit, transform) || !IsFoothold(hit.point))
                    continue;
                place = hit.point;
                return Flat(place - transform.position).magnitude > 0.15f;
            }
            place = transform.position;
            return false;
        }

        // Something to jump onto; gives the place on the floor to jump from, and keeps the one to land on.
        bool TryHigher(out Vector3 from)
        {
            var here = transform.position;
            from = here;
            for (var i = 0; i < 2; i++)
            {
                var over = here + Quaternion.Euler(0f, m_Mind.Between(0f, 360f), 0f) * (m_Mind.Between(0.35f, 2.8f) * Vector3.forward);
                // From the highest it can reach down, and then lower, as under a shelf.
                if (!RoomSurfaces.TryHit(over + (k_HighestJump + 0.05f) * Vector3.up, Vector3.down, k_HighestJump + 0.05f - k_LowestJump, out var hit, transform) || hit.normal.y < 0.9f ||
                    !IsFoothold(hit.point) || IsTaken(hit.point) || !IsNearUser(hit.point))
                    continue;
                // Out from it, toward the animal first, to where the floor is clear.
                var back = Flat(here - hit.point);
                back = back.sqrMagnitude > 0.001f ? back.normalized : Vector3.forward;
                for (var turn = 0; turn < 8; turn++)
                    for (var far = 0.35f; far <= 1.1f; far += 0.25f)
                    {
                        var at = hit.point + Quaternion.Euler(0f, 45f * ((turn + 1) / 2) * (turn % 2 == 0 ? 1f : -1f), 0f) * (far * back);
                        at.y = here.y + 0.15f;
                        if (!RoomSurfaces.TryHit(at, Vector3.down, 0.3f, out var ground, transform) || !IsFoothold(ground.point) || !CanLeap(ground.point, hit.point))
                            continue;
                        m_To = hit.point;
                        from = ground.point;
                        return true;
                    }
            }
            return false;
        }

        // Toward an edge that there's a way down from.
        bool TryEdge(int which, out Vector3 place)
        {
            var here = transform.position;
            var way = Way(which);
            place = here;
            for (var far = 0.08f; far < 1.6f; far += 0.08f)
            {
                if (!RoomSurfaces.TryHit(here + far * way + 0.15f * Vector3.up, Vector3.down, 0.25f, out var hit, transform))
                    return TryLowerFrom(place, way, out _);
                place = hit.point;
            }
            return false;
        }

        // The ways around it, those ahead first.
        Vector3 Way(int which) => Quaternion.Euler(0f, transform.eulerAngles.y + 360f / k_Ways * ((which + 1) / 2) * (which % 2 == 0 ? 1f : -1f), 0f) * Vector3.forward;

        bool TryLower(out Vector3 to)
        {
            for (var i = 0; i < k_Ways; i++)
            {
                if (TryLowerFrom(transform.position, Way(i), out to))
                    return true;
            }
            to = transform.position;
            return false;
        }

        bool TryLowerFrom(Vector3 from, Vector3 way, out Vector3 to)
        {
            for (var far = 0.35f; far <= 1.2f; far += 0.12f)
            {
                if (!RoomSurfaces.TryHit(from + far * way + 0.1f * Vector3.up, Vector3.down, k_HighestJump + 0.1f, out var hit, transform) || hit.point.y > from.y - k_LowestJump || !IsFoothold(hit.point) ||
                    !CanLeap(from, hit.point))
                    continue;
                to = hit.point;
                return true;
            }
            to = from;
            return false;
        }

        // Whether its middle and its feet get through all along the way.
        bool CanLeap(Vector3 from, Vector3 to)
        {
            if (Flat(to - from).magnitude is < 0.15f or > k_FarthestJump || Mathf.Abs(to.y - from.y) > k_HighestJump)
                return false;
            const int parts = 8;
            var last = from;
            for (var i = 1; i <= parts; i++)
            {
                var at = InTheAir(from, to, (float)i / parts);
                // At either end its feet are on the surface, and its front legs reach over the edge.
                if (!IsClear(last + 0.17f * Vector3.up, at + 0.17f * Vector3.up) || i is > 1 and < parts && !IsClear(last + 0.04f * Vector3.up, at + 0.04f * Vector3.up))
                    return false;
                last = at;
            }
            return true;
        }
    }
}
