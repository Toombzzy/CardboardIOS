using System;
using UnityEngine;
using Bone = CardboardXR.Demos.Pets.ThistleShape.Bone;
using Object = UnityEngine.Object;

namespace CardboardXR.Demos.Pets
{
    public enum BirdAct
    {
        Stand,
        // Draws feathers through its beak, one place after another.
        Preen,
        // Stands all its feathers up, shakes them, and wags its tail.
        Shake,
        // One wing and leg, and then both wings.
        Stretch,
        Nap,
        // Its head down and its neck feathers up, to be scratched.
        Bow,
        // It's glad to see someone.
        Nod,
        // Right before it takes off, and right after it's down.
        Crouch,
        Fly,
    }

    // Moves Thistle as a parrot moves. Nothing was recorded: what it does says where its body and head should be, and it eases there. A bird's head goes from one look to the next in one
    // quick turn and then holds still. Its feet stay where they stand until one is lifted for the next step, so neither slides. Its transform is on the ground between them.
    public sealed class ThistleBody : IDisposable
    {
        struct Pose
        {
            public Vector3 Body, Head;
            // In degrees: how far its back leans up from level, and how it tips and turns.
            public float Lean, Roll, Turn;
            // Of the head, in degrees: down, to its right, and over to a side; and how much of that is where it looks.
            public Vector3 Nod;
            public float Looks;
            // In degrees: how far its tail is up from the line of its back, to a side, and spread.
            public float Tail, Wag, Fan;
            public Wing.Pose Left, Right;
            public float Puff, Lids, Beak;
            // Where a foot is that isn't on the ground, and how much it's there.
            public Vector3 LeftFoot, RightFoot;
            public float LeftUp, RightUp;
            // In degrees: a lifted foot hangs back, and its toes close.
            public float Hang, Curl;

            public static Pose Lerp(in Pose a, in Pose b, float t) => new()
            {
                Body = Vector3.Lerp(a.Body, b.Body, t), Head = Vector3.Lerp(a.Head, b.Head, t), Lean = Mathf.Lerp(a.Lean, b.Lean, t), Roll = Mathf.Lerp(a.Roll, b.Roll, t), Turn = Mathf.Lerp(a.Turn, b.Turn, t),
                Nod = Vector3.Lerp(a.Nod, b.Nod, t), Looks = Mathf.Lerp(a.Looks, b.Looks, t), Tail = Mathf.Lerp(a.Tail, b.Tail, t), Wag = Mathf.Lerp(a.Wag, b.Wag, t), Fan = Mathf.Lerp(a.Fan, b.Fan, t),
                Left = Wing.Pose.Lerp(a.Left, b.Left, t), Right = Wing.Pose.Lerp(a.Right, b.Right, t), Puff = Mathf.Lerp(a.Puff, b.Puff, t), Lids = Mathf.Lerp(a.Lids, b.Lids, t), Beak = Mathf.Lerp(a.Beak, b.Beak, t),
                LeftFoot = Vector3.Lerp(a.LeftFoot, b.LeftFoot, t), RightFoot = Vector3.Lerp(a.RightFoot, b.RightFoot, t), LeftUp = Mathf.Lerp(a.LeftUp, b.LeftUp, t), RightUp = Mathf.Lerp(a.RightUp, b.RightUp, t),
                Hang = Mathf.Lerp(a.Hang, b.Hang, t), Curl = Mathf.Lerp(a.Curl, b.Curl, t),
            };
        }

        // A foot, in the world: where it stands or is going, and how far along its step it is, less than 0 on the ground.
        struct Step
        {
            public Vector3 At, From;
            public float Turn, FromTurn, Share, Seconds;
        }

        static readonly int k_PuffId = Shader.PropertyToID("_Puff");
        static readonly int k_RoughId = Shader.PropertyToID("_Rough");
        // Beyond this from where it belongs a foot isn't held: AR has put the room right.
        const float k_Low = 0.01f;
        // From the foot to the tips of its longest toes, in meters.
        const float k_Toes = 0.031f;
        const float k_MostOff = 0.09f;
        const float k_TailLength = 0.088f;
        // Its wings' tips don't come nearer to the ground, in meters: a feather bends down a little at its tip.
        const float k_WingOff = 0.013f;
        // Of a lid, in degrees: how far it reaches around the eye, and where its edge is, over the middle, open and shut. A bird shuts its eye mostly from below.
        const float k_LidReach = 100f;
        const float k_LidOpen = 55f;
        const float k_UpperShut = 16f;
        const float k_LowerShut = 19f;
        const int k_Pupils = ThistleShape.k_Pupils;

        readonly Transform m_Root;
        readonly Transform[] m_Bones = new Transform[ThistleShape.k_Bones];
        readonly SkinnedMeshRenderer m_Skin;
        readonly Mesh m_Mesh, m_Ball, m_LidBall;
        readonly Material m_Feathers, m_Lid;
        readonly Material m_Eye;
        readonly Texture2D[] m_Irises = new Texture2D[k_Pupils];
        readonly Transform[] m_Lids = new Transform[4];
        readonly System.Random m_Random = new(23);

        Pose m_Pose;
        BirdAct m_Act;
        float m_Time, m_ActFor, m_FlownFor;
        // 1 while it's in the air.
        float m_Flight;
        // Where in the beat of its wings it is, from 0 to 1, and how hard it beats them.
        float m_Beat, m_Effort = 1f;
        readonly Step[] m_Steps = { new() { Share = -1f }, new() { Share = -1f } };
        bool m_Stands;
        float m_Sway;
        Vector3 m_Velocity, m_LastAt;
        bool m_HasLast;
        // Of its head, in degrees: down, to its right, over to a side.
        Vector3 m_Look, m_LookTo;
        float m_NextLook, m_NextSide;
        int m_Side;
        float m_NextBlink = 2f, m_Blink;
        float m_Pleased, m_Pupil = 0.5f;
        int m_ShownPupil = -1;
        readonly float[] m_Rise = new float[2];

        // A hand strokes it.
        public bool IsPleased { get; set; }
        // In the air: how fast it goes up, in meters a second, how hard it brakes to land, from 0 to 1, and how far it leans into a turn, in degrees.
        public float Climb { get; set; }
        public float Brake { get; set; }
        public float Bank { get; set; }

        public Renderer Skin => m_Skin;
        public Transform BoneOf(Bone bone) => m_Bones[(int)bone];
        public Transform QuillOf(int side, int quill) => m_Bones[ThistleShape.QuillBone(side, quill)];
        // Of the last step, for a test: the middle of its toes, from its transform. 0 is the left one.
        public Vector3 FootAt(int side) => m_Bones[(int)(side == 0 ? Bone.LeftToes : Bone.RightToes)].localPosition;

        public BirdAct Act
        {
            get => m_Act;
            set
            {
                if (m_Act == value)
                    return;
                // It's down: both feet stand where they are.
                if (m_Act == BirdAct.Fly)
                    m_Stands = false;
                m_Act = value;
                m_ActFor = 0f;
                if (value == BirdAct.Fly)
                    m_FlownFor = m_Beat = 0f;
            }
        }

        // While the phone can't keep up, the outline of a hand in front of it is a coarser one.
        public bool IsRough
        {
            set => m_Feathers.SetFloat(k_RoughId, value ? 1f : 0f);
        }

        public ThistleBody(Transform root, ThistleShape shape, Shader feather, Shader solid)
        {
            m_Root = root;
            m_Pose = Of(BirdAct.Stand, 0f);
            for (var i = 0; i < m_Bones.Length; i++)
            {
                m_Bones[i] = new GameObject(i < (int)Bone.Quills ? ((Bone)i).ToString() : $"Quill {i - (int)Bone.Quills}").transform;
                m_Bones[i].SetParent(root, false);
                m_Bones[i].SetLocalPositionAndRotation(ThistleShape.Rest[i], ThistleShape.MadeTurn(i));
            }
            m_Mesh = shape.ToMesh();
            m_Feathers = new Material(feather) { name = "Thistle Feathers", renderQueue = 2012 };
            var skin = new GameObject("Skin");
            skin.transform.SetParent(root, false);
            m_Skin = skin.AddComponent<SkinnedMeshRenderer>();
            m_Skin.sharedMesh = m_Mesh;
            m_Skin.bones = m_Bones;
            m_Skin.rootBone = m_Bones[(int)Bone.Body];
            m_Skin.quality = SkinQuality.Bone4;
            m_Skin.sharedMaterial = m_Feathers;
            // Around it in any pose, its wings open, so it needs no measuring.
            m_Skin.localBounds = new Bounds(Vector3.zero, new Vector3(0.64f, 0.6f, 0.6f));

            m_Ball = PetParts.Ball(95f);
            m_LidBall = PetParts.Ball(k_LidReach);
            for (var i = 0; i < k_Pupils; i++)
                m_Irises[i] = PetParts.Picture("Thistle Iris", shape.Irises[i]);
            m_Eye = new Material(solid) { name = "Thistle Eye", renderQueue = 2011 };
            m_Eye.SetFloat("_Smoothness", 0.95f);
            m_Lid = new Material(solid) { name = "Thistle Lid", color = ThistleShape.Lid, renderQueue = 2011 };
            m_Lid.SetFloat("_Smoothness", 0.1f);
            for (var side = 0; side < 2; side++)
            {
                var out_ = side == 0 ? -1 : 1;
                var at = Vector3.Scale(ThistleShape.Eye, new Vector3(out_, 1f, 1f)) - ThistleShape.Rest[(int)Bone.Head];
                var head = m_Bones[(int)Bone.Head];
                var eye = PetParts.Hang($"Eye {side}", head, m_Ball, m_Eye, ThistleShape.k_EyeRadius);
                eye.SetLocalPositionAndRotation(at, ThistleShape.EyeTurn(out_));
                for (var lower = 0; lower < 2; lower++)
                {
                    var lid = m_Lids[2 * side + lower] = PetParts.Hang($"{(lower == 0 ? "Upper" : "Lower")} Lid {side}", head, m_LidBall, m_Lid, ThistleShape.k_EyeRadius + 0.00025f + 0.0001f * lower);
                    lid.localPosition = at;
                }
            }
            ShowPupil();
            Put(m_Pose, 0f);
        }

        // ---- What each act looks like

        static Pose Of(BirdAct act, float t)
        {
            var pose = new Pose
            {
                Body = new Vector3(0f, 0.098f, -0.004f), Lean = 41f, Head = new Vector3(0f, 0.2f, 0.0225f), Looks = 1f, Left = Wing.Folded, Right = Wing.Folded,
                LeftFoot = new Vector3(-ThistleShape.Foot.x, ThistleShape.Foot.y, 0f), RightFoot = ThistleShape.Foot,
            };
            switch (act)
            {
                case BirdAct.Preen:
                {
                    // Another place every few seconds: its breast, over a shoulder, far back under a wing.
                    const float each = 2.9f;
                    var which = (int)(t / each);
                    var side = which % 2 == 0 ? 1f : -1f;
                    var place = which % 3;
                    var nibbles = Mathf.Repeat(t, each) is > 0.35f and < 2.6f ? 1f : 0f;
                    // It nibbles along a feather, from its root to the tip, again and again.
                    var along = Mathf.Repeat(t, 0.72f) / 0.72f;
                    var nibble = nibbles * Mathf.Sin(t * 47f);
                    pose.Looks = 0f;
                    pose.Puff = 0.28f;
                    pose.Lids = 0.35f;
                    pose.Beak = nibbles * (7f + 5f * Mathf.Sin(t * 47f));
                    if (place == 0)
                    {
                        pose.Head = new Vector3(0.011f * side, 0.176f - 0.007f * along, 0.045f);
                        pose.Nod = new Vector3(80f + 2f * nibble, 16f * side, -14f * side);
                    }
                    else if (place == 1)
                    {
                        pose.Head = new Vector3(0.019f * side, 0.189f - 0.004f * along, 0.012f - 0.004f * along);
                        pose.Nod = new Vector3(36f + 2f * nibble, 126f * side, 12f * side);
                        pose.Turn = 6f * side;
                    }
                    else
                    {
                        // The wing comes out a little to let it in.
                        pose.Head = new Vector3(0.027f * side, 0.172f - 0.006f * along, 0.012f);
                        pose.Nod = new Vector3(58f + 2f * nibble, 118f * side, 24f * side);
                        pose.Roll = -6f * side;
                        pose.Lean = 35f;
                        var out_ = new Wing.Pose { Open = 0.1f, Down = 21f, Back = 4f };
                        if (side > 0f)
                            pose.Right = out_;
                        else
                            pose.Left = out_;
                    }
                    break;
                }
                case BirdAct.Shake:
                {
                    var shakes = t is > 0.55f and < 1.25f ? Mathf.Sin((t - 0.55f) / 0.7f * Mathf.PI) : 0f;
                    pose.Puff = t < 1.3f ? 1f : 0.12f;
                    pose.Looks = 0.4f;
                    pose.Roll = 9f * shakes * Mathf.Sin(t * 74f);
                    pose.Nod = new Vector3(6f, 0f, -24f * shakes * Mathf.Sin(t * 74f - 0.7f));
                    pose.Turn = 5f * shakes * Mathf.Cos(t * 74f);
                    pose.Wag = t is > 1.25f and < 1.95f ? 15f * Mathf.Sin(t * 52f) : 0f;
                    pose.Fan = t is > 0.4f and < 1.9f ? 7f : 0f;
                    pose.Left = pose.Right = new Wing.Pose { Open = t < 1.3f ? 0.07f : 0f, Down = 27f - 5f * shakes * Mathf.Sin(t * 74f + 0.5f) };
                    pose.Lids = shakes > 0f ? 0.8f : 0f;
                    break;
                }
                case BirdAct.Stretch:
                    if (t < 2.7f)
                    {
                        // The left wing and leg, down and back, and the tail open on that side.
                        pose.Left = new Wing.Pose { Open = 0.86f, Down = 12f, Back = 46f, Twist = -4f };
                        pose.LeftFoot = new Vector3(-0.033f, 0.038f, -0.056f);
                        pose.LeftUp = 1f;
                        pose.Hang = 50f;
                        pose.Curl = 30f;
                        pose.Body = new Vector3(0.011f, 0.097f, 0f);
                        pose.Roll = -5f;
                        pose.Lean = 19f;
                        pose.Head = new Vector3(0.012f, 0.187f, 0.042f);
                        pose.Fan = 15f;
                        pose.Lids = 0.2f;
                    }
                    else if (t is > 3.1f and < 5f)
                    {
                        // Both, folded, up over its back.
                        pose.Left = pose.Right = new Wing.Pose { Open = 0.2f, Down = -34f, Back = -4f, Twist = -10f };
                        pose.Lean = 20f;
                        pose.Body.y = 0.092f;
                        pose.Head = new Vector3(0f, 0.17f, 0.062f);
                        pose.Nod = new Vector3(10f, 0f, 0f);
                        pose.Fan = 11f;
                    }
                    break;
                case BirdAct.Nap:
                    pose.Body = new Vector3(-0.007f, 0.087f, -0.003f);
                    pose.Roll = 2.5f;
                    pose.Lean = 47f;
                    pose.Head = new Vector3(-0.002f, 0.174f, 0.0155f);
                    pose.Nod = new Vector3(9f, -16f, 5f);
                    pose.Looks = 0f;
                    pose.Puff = 0.62f;
                    // Now and then it has a look, without getting up for it.
                    pose.Lids = Mathf.Repeat(t, 11f) > 9.9f ? 0.25f : 1f;
                    // On one leg, the other up in its belly.
                    pose.RightFoot = new Vector3(0.015f, 0.051f, 0.008f);
                    pose.RightUp = 1f;
                    pose.Hang = 8f;
                    pose.Curl = 62f;
                    break;
                case BirdAct.Bow:
                    pose.Body = new Vector3(0f, 0.09f, -0.002f);
                    pose.Lean = 28f;
                    pose.Head = new Vector3(0f, 0.158f, 0.061f);
                    pose.Nod = new Vector3(58f, 0f, 13f * Mathf.Sin(0.9f * t));
                    pose.Looks = 0.15f;
                    pose.Puff = 0.5f;
                    pose.Lids = 0.72f;
                    break;
                case BirdAct.Nod:
                {
                    var nods = t < 2.4f ? 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI / 0.6f) : 0f;
                    pose.Body = new Vector3(0f, 0.097f - 0.008f * nods, -0.002f);
                    pose.Lean = 36f - 7f * nods;
                    pose.Head = new Vector3(0f, 0.198f - 0.03f * nods, 0.029f + 0.014f * nods);
                    pose.Nod = new Vector3(12f * nods, 0f, 0f);
                    pose.Puff = 0.12f;
                    pose.Beak = 4f * nods;
                    break;
                }
                case BirdAct.Crouch:
                    pose.Body = new Vector3(0f, 0.08f, 0.002f);
                    pose.Lean = 21f;
                    pose.Head = new Vector3(0f, 0.158f, 0.062f);
                    pose.Looks = 0.5f;
                    pose.Left = pose.Right = new Wing.Pose { Open = 0.07f, Down = 22f };
                    break;
                case BirdAct.Fly:
                    pose.Body = new Vector3(0f, 0.095f, -0.01f);
                    pose.Lean = 13f;
                    pose.Head = new Vector3(0f, 0.13f, 0.09f);
                    pose.Looks = 0.2f;
                    pose.Tail = 3f;
                    pose.Fan = 7f;
                    pose.LeftFoot = new Vector3(-0.017f, 0.052f, -0.05f);
                    pose.RightFoot = new Vector3(0.017f, 0.052f, -0.05f);
                    pose.LeftUp = pose.RightUp = 1f;
                    pose.Hang = 88f;
                    pose.Curl = 48f;
                    break;
            }
            // A parrot sits low on its legs, its knees up in its belly.
            if (act is not (BirdAct.Crouch or BirdAct.Fly))
            {
                pose.Body.y -= k_Low;
                pose.Head.y -= k_Low;
            }
            return pose;
        }

        // ---- Every frame

        // speed: forward over the ground, in meters a second. lookAt: a place in the world to look at, or null. ground: how high the ground is under a place in the world, from its
        // transform, or null.
        public void Update(float deltaTime, float speed, Vector3? lookAt, Func<Vector3, float?> ground = null)
        {
            var moved = m_HasLast && deltaTime > 0f ? PetParts.Flat(m_Root.position - m_LastAt) / deltaTime : Vector3.zero;
            m_LastAt = m_Root.position;
            m_HasLast = true;
            // AR putting the room right isn't walking.
            m_Velocity = Vector3.Lerp(m_Velocity, Vector3.ClampMagnitude(moved, Mathf.Max(0.03f, 1.3f * speed)), PetParts.Share(14f, deltaTime));
            deltaTime = Mathf.Min(deltaTime, 0.1f);
            m_Time += deltaTime;
            m_ActFor += deltaTime;
            var flies = m_Act == BirdAct.Fly;
            m_Flight = Mathf.MoveTowards(m_Flight, flies ? 1f : 0f, deltaTime / (flies ? 0.12f : 0.3f));

            var quick = m_Act switch { BirdAct.Fly => 9f, BirdAct.Crouch => 15f, BirdAct.Shake => 22f, BirdAct.Nap => 2.2f, BirdAct.Stretch => 4f, BirdAct.Bow => 5f, BirdAct.Nod => 18f, _ => 8f };
            m_Pose = Pose.Lerp(m_Pose, Of(m_Act, m_ActFor), PetParts.Share(quick, deltaTime));
            var pose = m_Pose;
            // Its breath, slow when it sleeps.
            var breath = Mathf.Sin(m_Time * (m_Act == BirdAct.Nap ? 1.9f : 3.6f));
            pose.Body.y += 0.0007f * breath;
            pose.Head.y += 0.0006f * breath;
            Walk(ref pose, deltaTime, ground);
            Fly(ref pose, deltaTime);
            Look(ref pose, lookAt, deltaTime);
            Blink(ref pose, deltaTime);
            Put(pose, breath);
            m_Feathers.SetFloat(k_PuffId, Mathf.Clamp01(pose.Puff + 0.1f * m_Pleased));
        }

        // One foot after the other, each only when the body has gone on from it. It waddles: the body comes over the foot that stands, and leans there.
        void Walk(ref Pose pose, float deltaTime, Func<Vector3, float?> ground)
        {
            var speed = m_Velocity.magnitude;
            var reach = Mathf.Lerp(0.016f, 0.062f, speed / 0.16f);
            var heading = m_Root.eulerAngles.y;
            var turn = Quaternion.Euler(0f, heading, 0f);
            var walks = Mathf.Clamp01(speed / 0.08f);
            for (var side = 0; side < 2; side++)
            {
                ref var step = ref m_Steps[side];
                var out_ = side == 0 ? -1f : 1f;
                // Walking, its feet are nearer to one line, and turned in.
                var rest = m_Root.position + turn * new Vector3(out_ * ThistleShape.Foot.x * Mathf.Lerp(1f, 0.72f, walks), 0f, ThistleShape.Foot.z);
                var restTurn = heading - 9f * out_;
                var off = PetParts.Flat(rest - step.At);
                if (!m_Stands || off.magnitude > k_MostOff)
                {
                    step = new Step { At = rest, Turn = restTurn, Share = -1f };
                    m_Stands |= side == 1;
                    continue;
                }
                var other = m_Steps[1 - side];
                if (step.Share < 0f)
                {
                    var turned = Mathf.Abs(Mathf.DeltaAngle(step.Turn, restTurn));
                    var otherOff = PetParts.Flat(m_Root.position - other.At).magnitude - ThistleShape.Foot.x;
                    if (m_Act == BirdAct.Fly || other.Share >= 0f || (off.magnitude < Mathf.Max(0.45f * reach, 0.009f) || off.magnitude < otherOff - 0.01f) && turned < 22f)
                        continue;
                    step.From = step.At;
                    step.FromTurn = step.Turn;
                    step.Share = 0f;
                    step.Seconds = speed > 0.02f ? Mathf.Clamp(0.46f * reach / speed, 0.13f, 0.24f) : 0.2f;
                }
                step.Share += deltaTime / step.Seconds;
                // Ahead by half a step, where the body will be over it halfway through its stand.
                var goal = rest + (0.5f * reach * walks + Mathf.Max(0f, 1f - step.Share) * step.Seconds * speed) * (speed > 0.01f ? m_Velocity / speed : Vector3.zero);
                var share = Mathf.SmoothStep(0f, 1f, step.Share);
                step.At = Vector3.Lerp(step.From, goal, share);
                step.Turn = Mathf.LerpAngle(step.FromTurn, restTurn, share);
                if (step.Share >= 1f)
                    step.Share = -1f;
            }
            var swings = m_Steps[0].Share >= 0f ? 1f : m_Steps[1].Share >= 0f ? -1f : 0f;
            m_Sway = Mathf.Lerp(m_Sway, m_Flight > 0.5f ? 0f : swings, PetParts.Share(11f, deltaTime));
            pose.Body += new Vector3(0.0085f * m_Sway, -0.004f * walks - 0.002f * Mathf.Abs(m_Sway), 0f);
            pose.Head += new Vector3(0.0075f * m_Sway, -0.016f * walks, 0.024f * walks);
            pose.Roll -= 5.5f * m_Sway;
            pose.Turn += 4f * m_Sway;
            pose.Lean -= 11f * walks;

            var mean = 0f;
            for (var side = 0; side < 2; side++)
            {
                var step = m_Steps[side];
                var at = Quaternion.Inverse(turn) * (step.At - m_Root.position);
                // On what's really under it, as on a cushion.
                var high = ground != null && m_Flight < 0.5f ? ground(step.At) ?? 0f : 0f;
                m_Rise[side] = Mathf.Lerp(m_Rise[side], Mathf.Clamp(high, -0.025f, 0.025f), PetParts.Share(16f, deltaTime));
                mean += m_Rise[side] / 2f;
                var lifted = step.Share >= 0f ? Mathf.Sin(step.Share * Mathf.PI) : 0f;
                at.y = ThistleShape.Foot.y + m_Rise[side] + 0.015f * lifted;
                var up = Mathf.SmoothStep(0f, 1f, side == 0 ? pose.LeftUp : pose.RightUp);
                at = Vector3.Lerp(at, side == 0 ? pose.LeftFoot : pose.RightFoot, up);
                float hang = Mathf.Lerp(10f * lifted, pose.Hang, up), curl = Mathf.Lerp(18f * lifted, pose.Curl, up);
                // Its toes hang lower than the foot, and never through what it stands on.
                if (m_Flight < 0.5f)
                    at.y = Mathf.Max(at.y, ThistleShape.Foot.y + m_Rise[side] + k_Toes * Mathf.Sin(Mathf.Min(90f, hang + curl) * Mathf.Deg2Rad));
                m_Feet[side] = (at, Quaternion.Euler(hang, Mathf.LerpAngle(Mathf.DeltaAngle(heading, step.Turn), 0f, up), 0f), curl);
            }
            pose.Body.y += mean;
            pose.Head.y += mean;
        }

        readonly (Vector3 at, Quaternion turn, float curl)[] m_Feet = new (Vector3, Quaternion, float)[2];

        // Its wings beat some six times a second: down with every feather closed and the front edge turned down, up half folded. To take off and to land it beats them harder.
        void Fly(ref Pose pose, float deltaTime)
        {
            if (m_Flight <= 0f)
                return;
            m_FlownFor += deltaTime;
            var hard = Mathf.Max(Mathf.Clamp01(1f - m_FlownFor / 0.5f), Brake);
            // Going down it hardly has to.
            var effort = Mathf.Max(hard, Mathf.Clamp01(0.86f + 0.5f * Climb));
            m_Effort = Mathf.Lerp(m_Effort, effort, PetParts.Share(5f, deltaTime));
            m_Beat = Mathf.Repeat(m_Beat + deltaTime * Mathf.Lerp(5f, 7.6f, Mathf.Max(hard, 0.55f * m_Effort)), 1f);
            var turn = 2f * Mathf.PI * m_Beat;
            float up = Mathf.Cos(turn), down = Mathf.Sin(turn);
            var wide = Mathf.Lerp(Mathf.Lerp(12f, 40f, m_Effort), 57f, hard);
            var wing = new Wing.Pose
            {
                Open = Mathf.Lerp(0.97f, 0.6f, Mathf.Max(0f, -down) * m_Effort),
                Down = -(Mathf.Lerp(9f, 6f, m_Effort) + wide * up),
                Twist = (down > 0f ? 13f : 19f) * down * m_Effort - 24f * Brake,
                Back = -5f * up - 6f * Brake,
                Flex = (down > 0f ? 20f : 13f) * down * m_Effort + 5f,
            };
            pose.Left = Wing.Pose.Lerp(pose.Left, wing, m_Flight);
            pose.Right = Wing.Pose.Lerp(pose.Right, wing, m_Flight);
            // The body hangs from the wings: it sinks while they go up.
            pose.Body.y -= m_Flight * 0.0055f * m_Effort * Mathf.Cos(turn + 0.6f);
            pose.Head.y -= m_Flight * 0.002f * m_Effort * Mathf.Cos(turn + 0.6f);
            // Braking it stands up in the air, its tail wide and its feet ahead.
            var brakes = m_Flight * Brake;
            pose.Lean += 40f * brakes + Mathf.Clamp(14f * Climb, -12f, 22f) * (1f - Brake) * m_Flight;
            pose.Head += brakes * new Vector3(0f, 0.052f, -0.05f);
            pose.Fan += 19f * brakes;
            pose.Tail -= 12f * brakes;
            pose.Roll -= m_Flight * Bank;
            for (var side = 0; side < 2; side++)
            {
                var (at, footTurn, curl) = m_Feet[side];
                m_Feet[side] = (Vector3.Lerp(at, new Vector3((side == 0 ? -1f : 1f) * ThistleShape.Foot.x, 0.017f, 0.026f), brakes), Quaternion.Slerp(footTurn, Quaternion.Euler(-24f, 0f, 0f), brakes), Mathf.Lerp(curl, -6f, brakes));
            }
        }

        // Birds don't let their eyes wander: the head jumps to the next place and is still there. What it wants to see well it looks at with one eye, its head to a side.
        void Look(ref Pose pose, Vector3? lookAt, float deltaTime)
        {
            m_NextLook -= deltaTime;
            m_NextSide -= deltaTime;
            if (m_NextSide <= 0f)
            {
                m_NextSide = 1.2f + 3.2f * (float)m_Random.NextDouble();
                m_Side = m_Random.Next(5) switch { 0 or 1 => -1, 2 or 3 => 1, _ => 0 };
            }
            if (m_NextLook <= 0f)
            {
                m_NextLook = 0.22f + 0.5f * (float)m_Random.NextDouble();
                var to = new Vector3(4f, 0f, 0f);
                if (lookAt is { } place)
                {
                    var way = m_Root.InverseTransformPoint(place) - pose.Head;
                    var yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                    var down = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
                    // Not past where a neck goes; what's behind it is seen with the eye on that side.
                    if (Mathf.Abs(yaw) > 105f)
                        yaw -= Mathf.Sign(yaw) * ThistleShape.k_EyesOut;
                    else if (m_Side != 0)
                        yaw -= m_Side * 0.72f * ThistleShape.k_EyesOut;
                    to = new Vector3(Mathf.Clamp(0.6f * down, -24f, 40f), Mathf.Clamp(yaw, -125f, 125f), m_Side * Mathf.Clamp(0.55f * down, -26f, 26f));
                }
                // A little off every time: it's alive.
                to += new Vector3(Mathf.Lerp(-3f, 3f, (float)m_Random.NextDouble()), Mathf.Lerp(-5f, 5f, (float)m_Random.NextDouble()), Mathf.Lerp(-4f, 4f, (float)m_Random.NextDouble()));
                if ((to - m_LookTo).magnitude > 6f)
                    m_LookTo = to;
            }
            m_Look = Vector3.MoveTowards(Vector3.Lerp(m_Look, m_LookTo, PetParts.Share(17f, deltaTime)), m_LookTo, 20f * deltaTime);
            pose.Nod += pose.Looks * m_Look;
            // The head comes along.
            pose.Head += pose.Looks * new Vector3(0.00006f * m_Look.y, -0.00007f * Mathf.Abs(m_Look.y) - 0.0001f * m_Look.x, -0.00004f * Mathf.Abs(m_Look.y));
        }

        void Blink(ref Pose pose, float deltaTime)
        {
            m_NextBlink -= deltaTime;
            if (m_NextBlink <= 0f)
            {
                m_NextBlink = 1.5f + 5f * (float)m_Random.NextDouble();
                m_Blink = 1f;
            }
            m_Blink = Mathf.Max(0f, m_Blink - deltaTime / 0.15f);
            m_Pleased = Mathf.MoveTowards(m_Pleased, IsPleased ? 1f : 0f, deltaTime / 0.5f);
            pose.Lids = Mathf.Max(pose.Lids, 0.6f * m_Pleased, Mathf.Sin(m_Blink * Mathf.PI));
            // A parrot's pupils go small and large again when something excites it.
            var excited = m_Act == BirdAct.Nod || m_Pleased > 0.5f;
            var wants = excited ? 0.5f + 0.5f * Mathf.Sin(m_Time * 5.2f) : 0.62f + 0.12f * Mathf.Sin(m_Time * 0.7f);
            m_Pupil = Mathf.Lerp(m_Pupil, wants, PetParts.Share(9f, deltaTime));
            ShowPupil();
        }

        void ShowPupil()
        {
            var which = Mathf.Clamp(Mathf.RoundToInt(m_Pupil * (k_Pupils - 1)), 0, k_Pupils - 1);
            if (which == m_ShownPupil)
                return;
            m_ShownPupil = which;
            m_Eye.mainTexture = m_Irises[which];
        }

        // ---- The bones

        static Vector3 Rest(Bone bone) => ThistleShape.Rest[(int)bone];

        void Bone_(int bone, Vector3 at, Quaternion turn) => m_Bones[bone].SetLocalPositionAndRotation(at, turn);

        void Put(in Pose pose, float breath)
        {
            // How it's turned from how it was made.
            var body = Quaternion.Euler(0f, pose.Turn, pose.Roll) * Quaternion.Euler(ThistleShape.k_Lean - pose.Lean, 0f, 0f);
            Bone_((int)Bone.Body, pose.Body, body);
            m_Bones[(int)Bone.Body].localScale = new Vector3(1f + 0.011f * breath, 1f + 0.008f * breath, 1f + 0.008f * breath);
            Neck(pose, body);
            Tail(pose, body);
            Wings(pose, body);
            for (var side = 0; side < 2; side++)
                Leg(side, pose, body);
            for (var side = 0; side < 2; side++)
            {
                var turn = ThistleShape.EyeTurn(side == 0 ? -1 : 1);
                m_Lids[2 * side].localRotation = turn * Quaternion.Euler(-(k_LidReach + Mathf.Lerp(k_LidOpen, k_UpperShut, pose.Lids)), 0f, 0f);
                m_Lids[2 * side + 1].localRotation = turn * Quaternion.Euler(k_LidReach - Mathf.Lerp(-k_LidOpen, k_LowerShut, pose.Lids), 0f, 0f);
            }
        }

        // From the shoulders to the head in a smooth bend, and turned a part of the way in each of its bones.
        void Neck(in Pose pose, Quaternion body)
        {
            var head = Quaternion.Euler(0f, pose.Nod.y, 0f) * Quaternion.Euler(pose.Nod.x, 0f, 0f) * Quaternion.Euler(0f, 0f, pose.Nod.z);
            var from = pose.Body + body * (Rest(Bone.Neck0) - Rest(Bone.Body));
            var far = (pose.Head - from).magnitude;
            Vector3 out_ = far * (body * (Rest(Bone.Neck1) - Rest(Bone.Neck0)).normalized);
            // Into the head from below and behind, however it's turned.
            var into = far * (Quaternion.Slerp(body, head, 0.45f) * Vector3.up);
            for (var i = 0; i < 3; i++)
            {
                var bone = Bone.Neck0 + i;
                var t = i switch { 0 => 0f, 1 => 0.35f, _ => 0.68f };
                float t2 = t * t, t3 = t2 * t;
                var at = (2f * t3 - 3f * t2 + 1f) * from + (t3 - 2f * t2 + t) * out_ + (-2f * t3 + 3f * t2) * pose.Head + (t3 - t2) * into;
                var way = (6f * t2 - 6f * t) * from + (3f * t2 - 4f * t + 1f) * out_ + (-6f * t2 + 6f * t) * pose.Head + (3f * t2 - 2f * t) * into;
                var turn = Quaternion.Slerp(body, head, i switch { 0 => 0.12f, 1 => 0.42f, _ => 0.76f });
                var rests = Rest(bone + 1) - Rest(bone);
                Bone_((int)bone, at, Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(turn * rests, way), 0.7f) * turn);
            }
            Bone_((int)Bone.Head, pose.Head, head);
            Bone_((int)Bone.Jaw, pose.Head + head * (Rest(Bone.Jaw) - Rest(Bone.Head)), head * Quaternion.Euler(pose.Beak, 0f, 0f));
        }

        void Tail(in Pose pose, Quaternion body)
        {
            var at = pose.Body + body * (Rest(Bone.Tail) - Rest(Bone.Body));
            var up = pose.Tail;
            // Its tip stays off the ground.
            if (m_Flight < 0.5f)
                up = Mathf.Max(up, pose.Lean - Mathf.Asin(Mathf.Clamp((at.y - 0.012f) / k_TailLength, -1f, 1f)) * Mathf.Rad2Deg);
            // In the space it was made in, where its back leans.
            var lean = Quaternion.Euler(-ThistleShape.k_Lean, 0f, 0f);
            Quaternion Turned(float aside) => body * lean * Quaternion.Euler(up, aside, 0f) * Quaternion.Inverse(lean);
            Bone_((int)Bone.Tail, at, Turned(pose.Wag));
            Bone_((int)Bone.TailLeft, at, Turned(pose.Wag + pose.Fan));
            Bone_((int)Bone.TailRight, at, Turned(pose.Wag - pose.Fan));
        }

        // Where the shoulder is from the middle of the body: out, up over the back, and toward the head; folded and open.
        static readonly Vector3 k_ShoulderFolded = new(0.0225f, 0.0375f, 0.0125f);
        static readonly Vector3 k_ShoulderOpen = new(0.0215f, 0.0275f, 0.026f);

        void Wings(in Pose pose, Quaternion body)
        {
            var frame = body * Quaternion.Euler(-ThistleShape.k_Lean, 0f, 0f);
            for (var side = 0; side < 2; side++)
            {
                var wing = side == 0 ? pose.Left : pose.Right;
                var shoulder = Vector3.Lerp(k_ShoulderFolded, k_ShoulderOpen, wing.Open);
                // Over the feathers that stand up under it.
                shoulder += pose.Puff * (1f - wing.Open) * 0.0035f * new Vector3(0.8f, 0.6f, 0f);
                if (side == 0)
                    shoulder.x = -shoulder.x;
                shoulder = pose.Body + frame * shoulder;
                for (var quill = 0; quill < Wing.k_Quills; quill++)
                {
                    var (at, turn) = Wing.Quill(wing, quill);
                    if (side == 0)
                        (at, turn) = Wing.Mirrored((at, turn));
                    m_Quills[quill] = (frame * at, frame * turn);
                }
                // Lifted as far as its lowest tip needs to stay off the ground.
                var lift = m_Flight < 0.5f ? Lift(shoulder.y - k_WingOff) : Quaternion.identity;
                for (var quill = 0; quill < Wing.k_Quills; quill++)
                    Bone_(ThistleShape.QuillBone(side, quill), shoulder + lift * m_Quills[quill].at, lift * m_Quills[quill].turn);
            }
        }

        readonly (Vector3 at, Quaternion turn)[] m_Quills = new (Vector3, Quaternion)[Wing.k_Quills];

        // high: how far the wing may hang down from its shoulder.
        Quaternion Lift(float high)
        {
            var lift = Quaternion.identity;
            // Once more, as another tip may be the lowest then.
            for (var i = 0; i < 2; i++)
            {
                var lowest = Vector3.zero;
                for (var quill = 0; quill < Wing.k_Quills; quill++)
                {
                    var tip = lift * (m_Quills[quill].at + m_Quills[quill].turn * (Wing.Length(quill) * Vector3.forward));
                    if (tip.y < lowest.y)
                        lowest = tip;
                }
                if (lowest.y >= -high)
                    break;
                var far = lowest.magnitude;
                var wants = Mathf.Asin(Mathf.Clamp(-high / far, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(lowest.y / far, -1f, 1f));
                lift = Quaternion.AngleAxis(wants * Mathf.Rad2Deg, Vector3.Cross(PetParts.Flat(lowest), Vector3.up)) * lift;
            }
            return lift;
        }

        void Leg(int side, in Pose pose, Quaternion body)
        {
            var thigh = side == 0 ? Bone.LeftThigh : Bone.RightThigh;
            var out_ = side == 0 ? -1f : 1f;
            var (foot, footTurn, curl) = m_Feet[side];
            Vector3 restHip = Rest(thigh), restKnee = Rest(thigh + 1), restAnkle = Rest(thigh + 2);
            var restFoot = new Vector3(out_ * ThistleShape.Foot.x, ThistleShape.Foot.y, ThistleShape.Foot.z);
            float one = (restKnee - restHip).magnitude, two = (restAnkle - restKnee).magnitude;
            var hip = pose.Body + body * (restHip - Rest(Bone.Body));
            // The lower leg stands up as far as the rest has to reach, and lies down when there's little room.
            var ankle = Vector3.zero;
            var turn = footTurn;
            for (var i = 0; i < 9; i++)
            {
                turn = footTurn * Quaternion.Euler(-12f + 7f * i, 0f, 0f);
                ankle = foot + turn * (restAnkle - restFoot);
                if ((ankle - hip).magnitude < one + two - 0.0015f)
                    break;
            }
            var knee = PetParts.Reach(hip, ref ankle, one, two, body * new Vector3(0.25f * out_, 0.1f, 1f));
            Bone_((int)thigh, hip, Quaternion.FromToRotation(restKnee - restHip, knee - hip));
            Bone_((int)thigh + 1, knee, Quaternion.FromToRotation(restAnkle - restKnee, ankle - knee));
            Bone_((int)thigh + 2, ankle, Quaternion.FromToRotation(turn * (restFoot - restAnkle), foot - ankle) * turn);
            Bone_((int)thigh + 3, foot, footTurn * Quaternion.Euler(curl, 0f, 0f));
            Bone_((int)thigh + 4, foot, footTurn * Quaternion.Euler(-curl, 0f, 0f));
        }

        public void Dispose()
        {
            foreach (var iris in m_Irises)
                PetParts.Free(iris);
            foreach (var made in new Object[] { m_Mesh, m_Ball, m_LidBall, m_Feathers, m_Lid, m_Eye })
                PetParts.Free(made);
        }
    }
}
