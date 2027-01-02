using System;
using System.Collections.Generic;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // Thistle in the real room: does what it feels like (ThistleMind) where there's room for it. It walks a few steps with RoomWalker, and flies everywhere else: it picks a flat place,
    // works out a way through the air to it (FlightPath), and only goes if that's clear for its wings too.
    [DefaultExecutionOrder(50)]
    public class ThistleLife : Pet
    {
        public const float k_Walk = 0.15f;
        const float k_TurnSpeed = 300f;
        // How near something like a cat may come, and how long it then is before it minds again.
        const float k_TooNear = 0.75f;
        const float k_CalmSeconds = 7f;
        const float k_HandNear = 0.22f;
        // For a perch, one place in each frame: all at once it would hold up the picture. For so many it only takes one that's up on something.
        const int k_Looks = 60;
        const int k_HighLooks = 36;
        // From its middle to where its wings reach in the air, and how high it holds its body there, in meters.
        const float k_WingRoom = 0.17f;
        const float k_Middle = 0.1f;

        enum Step
        {
            // Nowhere yet: there's no floor.
            Nowhere,
            Looking,
            Going,
            Doing,
            Crouching,
            InTheAir,
            Landing,
        }

        ThistleBody m_Body;
        ThistleMind m_Mind;
        readonly FurBudget m_Budget = new(BrambleBody.k_Shells);
        Step m_Step;
        int m_Looks;
        float m_Since;
        bool m_Arrived;
        FlightPath m_Path;
        Vector3 m_To;
        float m_Far, m_Heading, m_Bank;
        float m_LookUntil, m_CalmUntil;
        Vector3? m_LookAt;
        bool m_LooksAtUser, m_LooksAtOther, m_IsStroked;

        public BirdGoal Goal => m_Mind?.Goal ?? BirdGoal.Watch;
        public override string Name => "Thistle";
        public override bool IsHere => m_Step != Step.Nowhere;
        public override bool IsInTheAir => m_Step == Step.InTheAir;
        protected override Vector3? LandsAt => m_Step is Step.Crouching or Step.InTheAir ? m_To : null;
        public override string Doing => IsInTheAir ? "Flying" : m_IsStroked ? "Enjoying a scratch" : IsWithUser ? "Here with you" : ThistleMind.Words(Goal, IsHigh);
        public bool IsWithUser => m_Mind is { Goal: BirdGoal.Visit } && m_Step == Step.Doing;
        public ThistleBody Body => m_Body;
        protected override Size Takes => new(0.1f, 0.15f, 0.06f, 0.1f, 0.045f, 0.28f);
        protected override bool StaysPut => m_Body.Act is BirdAct.Nap or BirdAct.Crouch or BirdAct.Stretch;

        // eyes: the user's. hand: where their hand is, or null.
        public void Initialize(ThistleShape shape, Shader feather, Shader solid, Shader catcher, Transform eyes, RoomMeshView room, Func<Vector3?> hand, int seed)
        {
            m_Mind = new ThistleMind(seed);
            Settle(eyes, room, hand, catcher, 0.04f, 0.2f, new Vector3(0f, 0.105f, 0f), k_TurnSpeed, () => m_Arrived = true);
            m_Walker.WalkSpeed = k_Walk;
            m_Body = new ThistleBody(transform, shape, feather, solid);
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
            if (m_Step is Step.Doing or Step.Going or Step.Looking)
                Begin(m_Mind.Next(IsHigh));
        }

        // It flies in from a side, if there's room for that.
        public override bool Bring()
        {
            if (!TryAhead(out var place, out var way, out var far))
                return false;
            m_Floor = FloorUnder(place);
            Log($"here, {far:0.0} m away{(m_Room != null && m_Room.Paths is { IsReady: true } ? ", with a scanned room to walk in" : "")}");
            for (var side = -1; side <= 1; side += 2)
            {
                var from = place + Quaternion.Euler(0f, 90f * side, 0f) * (1.25f * way) + 0.35f * way + 0.95f * Vector3.up;
                var path = new FlightPath(new[] { from, Vector3.Lerp(from, place, 0.5f) + 0.1f * Vector3.up, place + 0.14f * (from - place).normalized + 0.1f * Vector3.up, place });
                if (!IsClear(m_Eyes.position, from) || !CanFly(path, fromTheAir: true))
                    continue;
                transform.SetPositionAndRotation(from, Quaternion.LookRotation(PetParts.Flat(path.WayAt(0f))));
                Show(true);
                TakeOff(path, place);
                m_Far = 0.25f;
                return true;
            }
            Place(place, Quaternion.LookRotation(-way));
            Show(true);
            Begin(BirdGoal.Watch);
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
                    // A way that leads nowhere ends by itself.
                    if (m_Arrived || m_Since > m_Mind.Seconds || !m_Walker.IsWalking && m_Since > 0.6f)
                        Begin(m_Mind.Next(IsHigh));
                    break;
                case Step.Doing:
                    m_Body.Act = ActNow();
                    if (m_Since > m_Mind.Seconds && !m_IsStroked)
                        Begin(m_Mind.Next(IsHigh));
                    break;
                case Step.Crouching:
                    if (m_Since > 0.3f && (Vector3.Angle(PetParts.Flat(transform.forward), PetParts.Flat(m_Path.At(0.4f) - transform.position)) < 30f || m_Since > 1.4f))
                        TakeOff(m_Path, m_To);
                    break;
                case Step.InTheAir:
                    Fly(deltaTime);
                    break;
                case Step.Landing:
                    if (m_Since > 0.3f)
                        Begin(Goal == BirdGoal.Visit ? BirdGoal.Visit : m_Mind.Next(IsHigh), isThere: true);
                    break;
            }
            Look(time);
            if (m_Step is Step.InTheAir or Step.Nowhere)
                return;
            KeepOnTheGround(deltaTime);
            if (m_Step == Step.Doing)
                KeepClear(deltaTime);
            Mind(time);
        }

        BirdAct ActNow()
        {
            if (m_IsStroked)
                return BirdAct.Bow;
            // First a step back from a wall that its beak would be in.
            if (m_IsCrowded && m_Since < 2f)
                return BirdAct.Stand;
            return Goal switch
            {
                BirdGoal.Preen => BirdAct.Preen,
                BirdGoal.Shake => BirdAct.Shake,
                BirdGoal.Stretch => BirdAct.Stretch,
                BirdGoal.Nap => BirdAct.Nap,
                // Glad to see them, and then it just has a good look.
                BirdGoal.Visit when m_Since is > 0.5f and < 3.2f => BirdAct.Nod,
                _ => BirdAct.Stand,
            };
        }

        // A cat that comes near it on foot it doesn't wait for.
        void Mind(float time)
        {
            if (time < m_CalmUntil || m_Step is not (Step.Doing or Step.Going) || Other() is not { IsInTheAir: false } other)
                return;
            var far = other.transform.position - transform.position;
            if (far.magnitude > k_TooNear || other is BrambleLife { Body: { Act: Act.Sleep or Act.Lie } })
                return;
            m_CalmUntil = time + k_CalmSeconds;
            m_Mind.Startle();
            Begin(m_Mind.Next(IsHigh));
        }

        public override void Move(float deltaTime, float time)
        {
            if (!IsHere)
                return;
            var (hand, near) = Hand(transform.position + 0.18f * Vector3.up);
            m_IsStroked = near < (m_IsStroked ? 1.3f : 1f) * k_HandNear && m_Step == Step.Doing && Goal is not BirdGoal.Stretch;
            m_Body.IsPleased = m_IsStroked;
            m_Body.IsRough = m_Budget.Update(deltaTime, StereoRig.GraphicsMs) <= FurBudget.k_Fewest;
            var flies = m_Step == Step.InTheAir;
            var at = flies ? null : near < 0.8f ? hand : m_LooksAtOther && Other() is { } other ? other.transform.position + 0.15f * Vector3.up : m_LooksAtUser ? m_Eyes.position : m_LookAt;
            m_Body.Update(deltaTime, flies ? 0f : m_Walker.Speed, at, m_Ground);
            var ground = flies ? RoomSurfaces.TryHit(transform.position + 0.1f * Vector3.up, Vector3.down, 2.6f, out var under, transform) ? under.point.y : m_To.y : transform.position.y;
            CastShadow(ground, time);
        }

        // ---- What it does

        // isThere: it has just come down where it wanted to be.
        void Begin(BirdGoal goal, bool isThere = false)
        {
            m_Step = Step.Doing;
            m_Since = 0f;
            m_Arrived = false;
            m_Walker.Stop();
            m_Walker.Facing = null;
            m_Body.Act = BirdAct.Stand;
            switch (goal)
            {
                case BirdGoal.Visit when isThere || IsByUser(transform.position):
                    m_LooksAtUser = true;
                    m_Walker.Facing = m_Eyes.position;
                    break;
                case BirdGoal.Fly or BirdGoal.Lap or BirdGoal.Visit:
                    m_Step = Step.Looking;
                    m_Looks = 0;
                    break;
                case BirdGoal.Walk when TryWander(out var place):
                    m_Step = Step.Going;
                    m_Walker.WalkTo(place);
                    break;
                case BirdGoal.Watch or BirdGoal.Walk:
                    // It turns to something else now and then.
                    m_Walker.Facing = m_Mind.Between(0f, 1f) < 0.4f ? m_Eyes.position : transform.position + Quaternion.Euler(0f, m_Mind.Between(-80f, 80f), 0f) * transform.forward;
                    break;
            }
        }

        void Seek()
        {
            var high = m_Looks < k_HighLooks;
            if (TryPerch(high, out var place) && TryWay(place, out m_Path))
            {
                m_To = place;
                m_Step = Step.Crouching;
                m_Since = 0f;
                m_Body.Act = BirdAct.Crouch;
                m_Walker.Facing = m_Path.At(0.5f);
            }
            else if (++m_Looks >= k_Looks)
            {
                Begin(m_Mind.Next(IsHigh, did: false));
            }
        }

        void TakeOff(FlightPath path, Vector3 to)
        {
            m_Path = path;
            m_To = to;
            m_Step = Step.InTheAir;
            m_Since = m_Far = m_Bank = 0f;
            m_Heading = transform.eulerAngles.y;
            m_Walker.Facing = null;
            m_Walker.enabled = false;
            m_Body.Act = BirdAct.Fly;
        }

        void Fly(float deltaTime)
        {
            var speed = m_Path.SpeedAt(m_Far);
            m_Far += speed * deltaTime;
            var way = m_Path.WayAt(m_Far);
            var flat = PetParts.Flat(way);
            var turned = flat.sqrMagnitude > 0.003f ? Mathf.DeltaAngle(m_Heading, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg) * PetParts.Share(9f, deltaTime) : 0f;
            m_Heading += turned;
            // It leans into a turn.
            m_Bank = Mathf.Lerp(m_Bank, Mathf.Clamp(0.26f * turned / deltaTime, -38f, 38f), PetParts.Share(7f, deltaTime));
            m_Body.Climb = way.y * speed;
            m_Body.Brake = m_Path.BrakeAt(m_Far);
            m_Body.Bank = m_Bank;
            transform.SetPositionAndRotation(m_Path.At(m_Far), Quaternion.Euler(0f, m_Heading, 0f));
            if (m_Far < m_Path.Length - 0.004f)
                return;
            Place(m_To, Quaternion.Euler(0f, m_Heading, 0f));
            m_Step = Step.Landing;
            m_Since = 0f;
            m_Body.Act = BirdAct.Crouch;
            if (m_To.y < m_Floor)
                m_Floor = m_To.y;
        }

        void Look(float time)
        {
            if (time < m_LookUntil)
                return;
            m_LookUntil = time + m_Mind.Between(1f, 4f);
            m_LooksAtUser = IsWithUser || m_Mind.Between(0f, 1f) < 0.35f;
            // A cat in the room is worth keeping an eye on.
            m_LooksAtOther = !IsWithUser && m_Mind.Between(0f, 1f) < 0.45f;
            m_LookAt = m_Walker.IsWalking ? null
                : transform.position + Quaternion.Euler(m_Mind.Between(-25f, 25f), transform.eulerAngles.y + m_Mind.Between(-120f, 120f), 0f) * (2f * Vector3.forward) + 0.2f * Vector3.up;
        }

        // ---- Where to

        bool IsByUser(Vector3 at)
        {
            var way = PetParts.Flat(at - m_Eyes.position);
            return way.magnitude is > 0.35f and < 1.15f && Vector3.Angle(way, PetParts.Flat(m_Eyes.forward)) < 50f;
        }

        bool TryWander(out Vector3 place)
        {
            var here = transform.position;
            for (var i = 0; i < 12; i++)
            {
                var turn = transform.eulerAngles.y + m_Mind.Between(-1f, 1f) * (i < 6 ? 80f : 180f);
                place = here + Quaternion.Euler(0f, turn, 0f) * (m_Mind.Between(0.14f, IsHigh ? 0.55f : 1.1f) * Vector3.forward);
                if (!RoomSurfaces.TryHit(place + 0.15f * Vector3.up, Vector3.down, 0.25f, out var hit, transform) || !IsFoothold(hit.point) || IsTaken(hit.point) ||
                    !IsClear(here + 0.08f * Vector3.up, hit.point + 0.08f * Vector3.up))
                    continue;
                place = hit.point;
                return true;
            }
            place = here;
            return false;
        }

        // Somewhere to come down: near the user if it visits them, and otherwise anywhere around them, high up if there is such a place.
        bool TryPerch(bool high, out Vector3 place)
        {
            var visits = Goal == BirdGoal.Visit;
            var ahead = PetParts.Flat(m_Eyes.forward);
            var facing = ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ahead).eulerAngles.y : 0f;
            var way = Quaternion.Euler(0f, facing + (visits ? m_Mind.Between(-42f, 42f) : m_Mind.Between(-180f, 180f)), 0f) * Vector3.forward;
            place = m_Eyes.position + (visits ? m_Mind.Between(0.5f, 1.05f) : m_Mind.Between(0.5f, 3.4f)) * way;
            place.y = Mathf.Max(m_Eyes.position.y, m_Floor + 1.2f) + (visits ? -0.1f : 0.35f);
            if (!RoomSurfaces.TryHit(place, Vector3.down, 2.6f, out var hit, transform) || hit.normal.y < 0.9f)
                return false;
            place = hit.point;
            return (!high || place.y - m_Floor > k_High) && (place - transform.position).magnitude > 0.45f && IsFoothold(place) && !IsTaken(place);
        }

        bool TryWay(Vector3 to, out FlightPath path)
        {
            var from = transform.position;
            if (Goal == BirdGoal.Lap && m_Looks < k_HighLooks)
            {
                path = Around(from, to);
                return CanFly(path);
            }
            // Straight over, or else higher over what's in between.
            path = FlightPath.Over(from, to);
            if (CanFly(path))
                return true;
            path = FlightPath.Over(from, to, 0.4f);
            return CanFly(path);
        }

        // Once around the user, over their head height, and then down.
        FlightPath Around(Vector3 from, Vector3 to)
        {
            var middle = m_Eyes.position;
            var start = PetParts.Flat(from - middle);
            var end = PetParts.Flat(to - middle);
            var turns = m_Looks % 2 == 0 ? 1f : -1f;
            var first = Mathf.Atan2(start.x, start.z) * Mathf.Rad2Deg;
            var all = Mathf.Repeat(turns * (Mathf.Atan2(end.x, end.z) * Mathf.Rad2Deg - first), 360f);
            if (all < 170f)
                all += 360f;
            var far = Mathf.Lerp(0.95f, 1.5f, m_Looks % 4 / 3f);
            var high = Mathf.Max(middle.y + 0.08f, Mathf.Max(from.y, to.y) + 0.35f);
            var through = new List<Vector3> { from };
            var parts = Mathf.Max(3, Mathf.RoundToInt(all / 55f));
            for (var i = 1; i < parts; i++)
            {
                var at = middle + Quaternion.Euler(0f, first + turns * all * i / parts, 0f) * (far * Vector3.forward);
                at.y = high;
                through.Add(at);
            }
            through.Add(to + 0.15f * PetParts.Flat(through[^1] - to).normalized + 0.13f * Vector3.up);
            through.Add(to);
            return new FlightPath(through);
        }

        // Whether its body and its wings get through all along the way. Near either end its wings are over what it stands on.
        bool CanFly(FlightPath path, bool fromTheAir = false)
        {
            const float each = 0.14f;
            var parts = Mathf.Max(4, Mathf.CeilToInt(path.Length / each));
            var last = path.At(0f);
            for (var i = 1; i <= parts; i++)
            {
                var far = path.Length * i / parts;
                var at = path.At(far);
                var up = k_Middle * Vector3.up;
                if (!IsClear(last + up, at + up))
                    return false;
                if (path.Length - far > 0.24f && (fromTheAir || far > 0.3f))
                {
                    var side = Vector3.Cross(Vector3.up, PetParts.Flat(at - last)).normalized * k_WingRoom;
                    if (!IsClear(last + up + side, at + up + side) || !IsClear(last + up - side, at + up - side) || !IsClear(last + 0.22f * Vector3.up, at + 0.22f * Vector3.up) ||
                        !IsClear(last + 0.02f * Vector3.up, at + 0.02f * Vector3.up))
                        return false;
                }
                last = at;
            }
            return true;
        }
    }
}
