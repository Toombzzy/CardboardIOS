using System;
using UnityEngine;
using Bone = CardboardXR.Demos.Bramble.BrambleShape.Bone;
using Object = UnityEngine.Object;

namespace CardboardXR.Demos.Bramble
{
    public enum Act
    {
        Stand,
        Sit,
        // Licks a front paw and wipes its face, sitting.
        Groom,
        Lie,
        Sleep,
        Stretch,
        Crouch,
        Leap,
    }

    // Moves Bramble as a cat moves. Nothing was recorded: what it does says where its hips, chest, head and paws should be, it eases there, and the legs bend to reach
    // (Reach). Walking, each paw on the ground goes back exactly as fast as the animal goes forward, so none slides. Its transform is on the ground between its paws.
    public sealed class BrambleBody : IDisposable
    {
        public struct Pose
        {
            public Vector3 Hips, Chest, Head;
            // In degrees, nose up.
            public float HipsPitch, ChestPitch, HeadPitch;
            // Front left, front right, hind left, hind right.
            public Vector3 Paw0, Paw1, Paw2, Paw3;
            // Whether the hind feet lie flat, from toe to heel.
            public float Flat;
            // In degrees: how far up the tail starts, and how much each of its bones goes on up and to the side.
            public float TailUp, TailBend, TailCurl;
            public float Lids;
            public float Roll;

            public static Pose Lerp(in Pose a, in Pose b, float t) => new()
            {
                Hips = Vector3.Lerp(a.Hips, b.Hips, t), Chest = Vector3.Lerp(a.Chest, b.Chest, t), Head = Vector3.Lerp(a.Head, b.Head, t),
                HipsPitch = Mathf.Lerp(a.HipsPitch, b.HipsPitch, t), ChestPitch = Mathf.Lerp(a.ChestPitch, b.ChestPitch, t), HeadPitch = Mathf.Lerp(a.HeadPitch, b.HeadPitch, t),
                Paw0 = Vector3.Lerp(a.Paw0, b.Paw0, t), Paw1 = Vector3.Lerp(a.Paw1, b.Paw1, t), Paw2 = Vector3.Lerp(a.Paw2, b.Paw2, t), Paw3 = Vector3.Lerp(a.Paw3, b.Paw3, t),
                Flat = Mathf.Lerp(a.Flat, b.Flat, t), TailUp = Mathf.Lerp(a.TailUp, b.TailUp, t), TailBend = Mathf.Lerp(a.TailBend, b.TailBend, t),
                TailCurl = Mathf.Lerp(a.TailCurl, b.TailCurl, t), Lids = Mathf.Lerp(a.Lids, b.Lids, t), Roll = Mathf.Lerp(a.Roll, b.Roll, t),
            };
        }

        const float k_Ground = 0.0155f;
        static readonly Vector3 k_Front = new(0.044f, k_Ground, 0.13f);
        static readonly Vector3 k_Hind = new(0.048f, k_Ground, -0.136f);
        // From a paw's middle to its wrist, and to its heel, standing and flat.
        static readonly Vector3 k_Wrist = new(0f, 0.0145f, -0.018f);
        static readonly Vector3 k_Heel = new(0f, 0.0465f, -0.029f);
        static readonly Vector3 k_HeelFlat = new(0f, 0.008f, -0.054f);
        const float k_TailLength = 0.045f;
        // When in a stride each paw is set down: hind left, front left, hind right, front right; and at a run, those across from each other together.
        static readonly float[] k_Walk = { 0.25f, 0.75f, 0f, 0.5f };
        static readonly float[] k_Run = { 0.5f, 1f, 0f, 0.5f };
        // Of a stride, the share a paw is on the ground, walking and at a run.
        const float k_OnGround = 0.66f;
        const float k_OnGroundRunning = 0.5f;
        // A cat sets its paws down nearly in one line, so much nearer to it than it stands.
        const float k_Narrow = 0.66f;
        // How far from where it should be a paw may stay on the ground, in meters, as in a sharp turn.
        const float k_MostOff = 0.07f;
        static readonly int k_ShellId = Shader.PropertyToID("_Shell");
        public const int k_Shells = 8;

        readonly Transform m_Root;
        readonly Transform[] m_Bones = new Transform[(int)Bone.Count];
        readonly Material[] m_Fur = new Material[k_Shells + 1];
        readonly Mesh m_Mesh;
        readonly Mesh m_Ball, m_LidBall, m_Whiskers, m_NoseMesh, m_MouthMesh;
        readonly Texture2D m_Iris;
        readonly Material m_Eye, m_Lid, m_Whisker, m_NoseMaterial, m_Line, m_Mouth;
        // Of each eye: the upper lid and the dark rim along it, which move together.
        readonly Transform[] m_Lids = new Transform[4];
        readonly SkinnedMeshRenderer m_Skin;
        readonly System.Random m_Random = new(11);
        int m_Showing = -1;

        Pose m_Pose = Of(Act.Stand, 0f);
        float m_Stride;
        float m_Walking;
        float m_Time;
        float m_ActFor;
        Act m_Act;
        Vector2 m_Look;
        float m_NextBlink = 2f;
        float m_Blink;
        float m_Heading;
        bool m_HasHeading;
        float m_Turning;
        readonly float[] m_Step = new float[4];
        // Of each leg while it walks: where its paw was last, how far that was from where it belongs when it was lifted and when in its swing, how far its wrist or heel is bent over its
        // toes, in degrees, and where its shoulder or hip has moved to.
        readonly Vector3[] m_Place = new Vector3[4];
        readonly Vector3[] m_Off = new Vector3[4];
        readonly float[] m_Lifted = { -1f, -1f, -1f, -1f };
        readonly float[] m_Bend = new float[4];
        readonly Vector3[] m_Shoulder = new Vector3[4];
        readonly float[] m_Along = new float[4];
        readonly float[] m_Load = new float[4];
        // How the hips and the chest turn aside and tip to a side with the steps, in degrees.
        Vector2 m_HipsSway, m_ChestSway;
        // How it really moves over the ground, from its own side, in meters a second.
        Vector3 m_Velocity;
        Vector3 m_LastAt;
        Quaternion m_LastTurn = Quaternion.identity;
        float m_TailRaised;

        // Something nice is happening to it, such as a hand that strokes it: it half closes its eyes.
        public bool IsPleased { get; set; }
        float m_Pleased;
        // How much room there is behind it for its tail, in meters: near a wall it goes up.
        public float TailRoom { get; set; } = 1f;

        public Act Act
        {
            get => m_Act;
            set
            {
                if (m_Act == value)
                    return;
                m_Act = value;
                m_ActFor = 0f;
            }
        }

        // Of the last step, for a test: where each paw is, from its transform.
        public Vector3 PawAt(int paw) => m_Root.InverseTransformPoint(m_Bones[(int)PawBone(paw)].TransformPoint(PawRest(paw) - BrambleShape.Rest[(int)PawBone(paw)]));
        static Bone PawBone(int paw) => paw switch { 0 => Bone.FrontLeftPaw, 1 => Bone.FrontRightPaw, 2 => Bone.HindLeftPaw, _ => Bone.HindRightPaw };
        static Vector3 PawRest(int paw) => Vector3.Scale(paw < 2 ? k_Front : k_Hind, new Vector3(paw % 2 == 0 ? -1f : 1f, 1f, 1f));
        public Transform BoneOf(Bone bone) => m_Bones[(int)bone];
        public Renderer Skin => m_Skin;

        public BrambleBody(Transform root, BrambleShape shape, Shader fur, Shader solid)
        {
            m_Root = root;
            for (var i = 0; i < m_Bones.Length; i++)
            {
                m_Bones[i] = new GameObject(((Bone)i).ToString()).transform;
                m_Bones[i].SetParent(root, false);
                m_Bones[i].localPosition = BrambleShape.Rest[i];
            }
            m_Mesh = shape.ToMesh();
            for (var i = 0; i < m_Fur.Length; i++)
            {
                // From the skin out, so that each lies over the one before.
                m_Fur[i] = new Material(fur) { name = $"Fur {i}", renderQueue = 2010 + i };
                m_Fur[i].SetFloat(k_ShellId, (float)i / k_Shells);
                if (i == 0)
                    continue;
                m_Fur[i].SetShaderPassEnabled("ShadowCaster", false);
                m_Fur[i].SetFloat("_ZWrite", 0f);
            }
            var skin = new GameObject("Skin");
            skin.transform.SetParent(root, false);
            m_Skin = skin.AddComponent<SkinnedMeshRenderer>();
            m_Skin.sharedMesh = m_Mesh;
            m_Skin.bones = m_Bones;
            m_Skin.rootBone = m_Bones[(int)Bone.Belly];
            m_Skin.quality = SkinQuality.Bone4;
            // Around it in any pose, so it needs no measuring.
            m_Skin.localBounds = new Bounds(new Vector3(0f, 0f, 0f), new Vector3(0.9f, 0.9f, 1f));
            ShowFur(k_Shells);

            m_Ball = MakeBall(100f);
            m_LidBall = MakeBall(k_LidReach);
            m_Iris = MakeIris();
            m_Eye = new Material(solid) { name = "Bramble Eye", mainTexture = m_Iris, renderQueue = 2005 };
            m_Eye.SetFloat("_Smoothness", 0.95f);
            m_Lid = new Material(solid) { name = "Bramble Lid", color = BrambleShape.Lid, renderQueue = 2005 };
            m_Lid.SetFloat("_Smoothness", 0f);
            m_Line = new Material(solid) { name = "Bramble Line", color = BrambleShape.Line, renderQueue = 2005 };
            m_Line.SetFloat("_Smoothness", 0.3f);
            for (var side = 0; side < 2; side++)
            {
                var x = side == 0 ? -1f : 1f;
                var at = Vector3.Scale(BrambleShape.Eye, new Vector3(x, 1f, 1f)) - BrambleShape.Rest[(int)Bone.Head];
                var eye = Ball($"Eye {side}", m_Eye, BrambleShape.k_EyeRadius);
                eye.localPosition = at;
                eye.localRotation = Quaternion.Euler(-2f, x * k_EyesOut, 0f);
                // Two edges that cross at the corners make the eye's shape, the outer corner a little higher.
                for (var rim = 0; rim < 2; rim++)
                {
                    var upper = m_Lids[2 * side + rim] = Ball(rim == 0 ? $"Lid {side}" : $"Rim {side}", rim == 0 ? m_Lid : m_Line, BrambleShape.k_EyeRadius + (rim == 0 ? 0.0007f : 0.0003f));
                    var lower = Ball(rim == 0 ? $"Lower Lid {side}" : $"Lower Rim {side}", rim == 0 ? m_Lid : m_Line, BrambleShape.k_EyeRadius + (rim == 0 ? 0.0006f : 0.0002f));
                    upper.localPosition = lower.localPosition = at;
                    upper.GetComponent<MeshFilter>().sharedMesh = lower.GetComponent<MeshFilter>().sharedMesh = m_LidBall;
                    upper.localRotation = LidTurn(side, k_LidOpen + rim * k_Rim);
                    lower.localRotation = LidTurn(side, k_LidReach - k_LowerLid - rim * k_Rim);
                }
            }

            m_NoseMesh = MakeNose();
            m_NoseMaterial = new Material(solid) { name = "Bramble Nose", color = BrambleShape.Nose, renderQueue = 2005 };
            m_NoseMaterial.SetFloat("_Smoothness", 0.45f);
            m_MouthMesh = MakeMouth();
            m_Mouth = new Material(solid) { name = "Bramble Mouth", color = new Color(0.38f, 0.31f, 0.31f), renderQueue = 2005 };
            m_Mouth.SetFloat("_Smoothness", 0f);
            foreach (var (mesh, material) in new[] { (m_NoseMesh, m_NoseMaterial), (m_MouthMesh, m_Mouth) })
            {
                var part = Ball(mesh.name, material, 1f);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                part.localPosition = -BrambleShape.Rest[(int)Bone.Head];
            }

            m_Whiskers = MakeWhiskers();
            m_Whisker = new Material(solid) { name = "Bramble Whiskers", color = new Color(0.95f, 0.9f, 0.9f), renderQueue = 2025 };
            var whiskers = Ball("Whiskers", m_Whisker, 1f);
            whiskers.GetComponent<MeshFilter>().sharedMesh = m_Whiskers;
            whiskers.localPosition = -BrambleShape.Rest[(int)Bone.Head];

            Transform Ball(string name, Material material, float radius)
            {
                var ball = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                ball.SetParent(m_Bones[(int)Bone.Head], false);
                ball.localScale = radius * Vector3.one;
                ball.GetComponent<MeshFilter>().sharedMesh = m_Ball;
                var renderer = ball.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return ball;
            }
        }

        // How many layers of fur are drawn for an animal this far from the eyes: far off they can't be told apart.
        public static int ShellsAt(float meters) => meters < 1f ? k_Shells : meters < 1.6f ? 6 : meters < 2.6f ? 4 : 2;

        // While the phone can't keep up, the outline of a hand in front of it is a coarser one.
        public bool IsRough
        {
            set => m_Fur[0].SetFloat("_Rough", value ? 1f : 0f);
        }

        public void ShowFur(int shells)
        {
            if (shells == m_Showing)
                return;
            m_Showing = shells;
            var materials = new Material[shells + 1];
            for (var i = 0; i <= shells; i++)
                materials[i] = m_Fur[i == 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt((float)i * k_Shells / shells) - (i == shells && shells < k_Shells ? 1 : 0))];
            m_Skin.sharedMaterials = materials;
        }

        // ---- What each act looks like

        static Pose Of(Act act, float t)
        {
            var pose = new Pose
            {
                Hips = new Vector3(0f, 0.2f, -0.13f), Chest = new Vector3(0f, 0.205f, 0.1f), Head = new Vector3(0f, 0.277f, 0.185f),
                Paw0 = PawRest(0), Paw1 = PawRest(1), Paw2 = PawRest(2), Paw3 = PawRest(3), TailUp = 8f, TailBend = 6f,
            };
            switch (act)
            {
                case Act.Sit:
                case Act.Groom:
                    pose.Hips = new Vector3(0f, 0.082f, -0.09f);
                    pose.HipsPitch = 30f;
                    pose.Chest = new Vector3(0f, 0.19f, 0.045f);
                    pose.ChestPitch = 4f;
                    pose.Head = new Vector3(0f, 0.292f, 0.098f);
                    Feet(ref pose, 0.033f, 0.1f, 0.062f, 0f);
                    pose.Flat = 1f;
                    pose.TailUp = -50f;
                    pose.TailBend = -3f;
                    pose.TailCurl = 27f;
                    if (act == Act.Groom)
                    {
                        // Lick, lick, lick, then over the ear.
                        var turn = Mathf.Repeat(t, 5f);
                        var wipes = turn > 3.2f;
                        var stroke = Mathf.Sin(t * (wipes ? 5f : 9f));
                        pose.Paw1 = wipes ? new Vector3(0.035f, 0.3f + 0.03f * stroke, 0.16f) : new Vector3(0.02f, 0.225f + 0.008f * stroke, 0.178f);
                        pose.HeadPitch = wipes ? -18f + 7f * stroke : -26f + 7f * stroke;
                        pose.Head += new Vector3(0.005f, -0.022f, 0.012f);
                        pose.Lids = 0.7f;
                    }
                    break;
                case Act.Lie:
                case Act.Sleep:
                    pose.Hips = new Vector3(0f, 0.069f, -0.11f);
                    pose.Chest = new Vector3(0f, 0.072f, 0.085f);
                    pose.Head = new Vector3(0f, 0.168f, 0.158f);
                    Feet(ref pose, 0.036f, 0.205f, 0.078f, -0.035f);
                    pose.Flat = 1f;
                    pose.TailUp = -28f;
                    pose.TailBend = -4f;
                    pose.TailCurl = 24f;
                    if (act == Act.Sleep)
                    {
                        pose.Chest.y = 0.066f;
                        pose.Head = new Vector3(0.012f, 0.066f, 0.178f);
                        pose.HeadPitch = 4f;
                        pose.Paw0.z = pose.Paw1.z = 0.165f;
                        pose.Lids = 1f;
                        pose.Roll = 7f;
                        pose.TailCurl = 31f;
                    }
                    break;
                case Act.Stretch:
                    pose.Hips = new Vector3(0f, 0.212f, -0.13f);
                    pose.HipsPitch = -6f;
                    pose.Chest = new Vector3(0f, 0.105f, 0.095f);
                    pose.ChestPitch = 18f;
                    pose.Head = new Vector3(0f, 0.19f, 0.165f);
                    pose.HeadPitch = 14f;
                    Feet(ref pose, 0.045f, 0.235f, 0.05f, k_Hind.z);
                    pose.TailUp = 52f;
                    pose.TailBend = 14f;
                    pose.Lids = 0.75f;
                    break;
                case Act.Crouch:
                    pose.Hips = new Vector3(0f, 0.135f, -0.14f);
                    pose.Chest = new Vector3(0f, 0.14f, 0.075f);
                    pose.Head = new Vector3(0f, 0.225f, 0.155f);
                    pose.HeadPitch = 12f;
                    // Its hips sway before it leaps.
                    pose.Hips.x = 0.007f * Mathf.Sin(t * 17f);
                    pose.TailUp = -4f;
                    break;
                case Act.Leap:
                    pose.Hips = new Vector3(0f, 0.2f, -0.145f);
                    pose.Chest = new Vector3(0f, 0.21f, 0.115f);
                    pose.Head = new Vector3(0f, 0.28f, 0.2f);
                    pose.Paw0 = new Vector3(-0.038f, 0.105f, 0.235f);
                    pose.Paw1 = new Vector3(0.038f, 0.115f, 0.24f);
                    pose.Paw2 = new Vector3(-0.045f, 0.075f, -0.255f);
                    pose.Paw3 = new Vector3(0.045f, 0.07f, -0.26f);
                    pose.TailUp = 12f;
                    pose.TailBend = -3f;
                    break;
            }
            return pose;
        }

        static void Feet(ref Pose pose, float frontX, float frontZ, float hindX, float hindZ)
        {
            pose.Paw0 = new Vector3(-frontX, k_Ground, frontZ);
            pose.Paw1 = new Vector3(frontX, k_Ground, frontZ);
            pose.Paw2 = new Vector3(-hindX, k_Ground, hindZ);
            pose.Paw3 = new Vector3(hindX, k_Ground, hindZ);
        }

        // ---- Every frame

        // speed: forward, in meters a second. lookAt: a place in the world to look at, or null. ground: how high the ground is under a place in the world, from its transform, or null.
        public void Update(float deltaTime, float speed, Vector3? lookAt, Func<Vector3, float?> ground = null)
        {
            var moved = m_HasHeading && deltaTime > 0f ? Quaternion.Inverse(m_Root.rotation) * (m_Root.position - m_LastAt) / deltaTime : Vector3.zero;
            moved.y = 0f;
            // AR putting the room right isn't walking.
            m_Velocity = Vector3.Lerp(m_Velocity, Vector3.ClampMagnitude(moved, Mathf.Max(0.2f, 1.3f * speed)), Share(20f, deltaTime));
            deltaTime = Mathf.Min(deltaTime, 0.1f);
            m_Time += deltaTime;
            m_ActFor += deltaTime;
            var heading = m_Root.eulerAngles.y;
            var turned = m_HasHeading && deltaTime > 0f ? Mathf.DeltaAngle(m_Heading, heading) / deltaTime : 0f;
            m_Heading = heading;
            m_HasHeading = true;
            m_Turning = Mathf.Lerp(m_Turning, turned, Share(8f, deltaTime));

            var quick = m_Act switch { Act.Leap => 16f, Act.Crouch => 11f, Act.Stand => 7f, Act.Groom => 9f, Act.Sleep => 2.5f, _ => 4.5f };
            m_Pose = Pose.Lerp(m_Pose, Of(m_Act, m_ActFor), Share(quick, deltaTime));
            var pose = m_Pose;
            Walk(ref pose, speed, deltaTime);
            m_LastAt = m_Root.position;
            m_LastTurn = m_Root.rotation;
            m_TailRaised = Mathf.Lerp(m_TailRaised, Mathf.Clamp01((0.3f - TailRoom) / 0.2f), Share(5f, deltaTime));
            if (m_Act is Act.Stand or Act.Crouch or Act.Stretch)
                pose.TailUp = Mathf.Lerp(pose.TailUp, 72f, m_TailRaised);
            else if (m_Act != Act.Leap)
                pose.TailCurl = Mathf.Lerp(pose.TailCurl, 36f, m_TailRaised);
            // It breathes, slowly when it sleeps.
            var breath = Mathf.Sin(m_Time * (m_Act == Act.Sleep ? 1.5f : 2.6f));
            pose.Chest.y += 0.0016f * breath;
            pose.Head.y += 0.001f * breath;
            Blink(ref pose, deltaTime);
            LookAt(lookAt, pose, deltaTime);
            StepOn(ref pose, ground, deltaTime);
            Put(pose, breath);
        }

        static float Share(float quick, float deltaTime) => 1f - Mathf.Exp(-quick * deltaTime);

        void Walk(ref Pose pose, float speed, float deltaTime)
        {
            var turning = m_Turning * Mathf.Deg2Rad;
            // Turning where it stands takes steps too: its paws are about so far from its middle.
            var steps = m_Act != Act.Stand ? 0f : Mathf.Max(m_Velocity.magnitude, Mathf.Abs(m_Turning) > 12f ? 0.14f * Mathf.Abs(turning) : 0f);
            var goes = steps > 0.02f;
            if (goes && m_Walking <= 0f)
                for (var paw = 0; paw < 4; paw++)
                    (m_Place[paw], m_Lifted[paw]) = (Get(pose, paw), -1f);
            m_Walking = Mathf.MoveTowards(m_Walking, goes ? 1f : 0f, deltaTime / 0.25f);
            if (m_Walking <= 0f)
            {
                m_Stride = 0f;
                m_HipsSway = m_ChestSway = Vector2.zero;
                Array.Clear(m_Bend, 0, 4);
                Array.Clear(m_Shoulder, 0, 4);
                return;
            }
            var run = Mathf.Clamp01((speed - 0.55f) / 0.35f);
            var onGround = Mathf.Lerp(k_OnGround, k_OnGroundRunning, run);
            // How far a paw goes back while it's on the ground: faster, its steps get longer more than they get quicker.
            var reach = Mathf.Lerp(Mathf.Lerp(0.085f, 0.165f, Mathf.Clamp01(steps / 0.42f)), 0.185f, run);
            m_Stride = Mathf.Repeat(m_Stride + deltaTime * onGround * steps / reach, 1f);
            var share = Mathf.SmoothStep(0f, 1f, m_Walking);
            for (var paw = 0; paw < 4; paw++)
            {
                var isFront = paw < 2;
                var at = Mathf.Repeat(m_Stride - Mathf.Lerp(k_Walk[paw], k_Run[paw], run), 1f);
                var rest = PawRest(paw);
                rest.x *= k_Narrow;
                // Which way the ground goes under this paw, for 1 as fast as it goes: in a turn that's another way for each.
                var way = Vector3.ClampMagnitude(new Vector3(m_Velocity.x + turning * rest.z, 0f, m_Velocity.z - turning * rest.x) / Mathf.Max(steps, 0.02f), 1.3f);
                // Where it was, now that the animal has gone on.
                var was = Quaternion.Inverse(m_Root.rotation) * (m_LastAt + m_LastTurn * m_Place[paw] - m_Root.position);
                was.y = 0f;
                float along, lift, bend;
                Vector3 off;
                const float roll = 0.78f;
                float rolled = isFront ? 36f : 24f;
                if (at < onGround)
                {
                    // It stays where it was set down. Toward the end its weight rolls over its toes.
                    var gone = at / onGround;
                    along = 0.5f - gone;
                    var late = Mathf.SmoothStep(0f, 1f, (gone - roll) / (1f - roll));
                    lift = 0.005f * late;
                    bend = rolled * late;
                    off = Vector3.ClampMagnitude(was - Flat(rest + reach * along * way), k_MostOff);
                    m_Lifted[paw] = -1f;
                    m_Load[paw] = Mathf.Sin(gone * Mathf.PI);
                }
                else
                {
                    var swing = (at - onGround) / (1f - onGround);
                    // It leaves the ground and meets it again about as fast as that goes by, so it reaches a little too far and comes back.
                    var slope = -0.75f * (1f - onGround) / onGround;
                    along = -0.5f + swing * swing * (3f - 2f * swing) + slope * swing * (1f - swing) * (1f - 2f * swing);
                    lift = (isFront ? Mathf.Lerp(0.026f, 0.046f, run) : Mathf.Lerp(0.019f, 0.04f, run)) * Mathf.Sin(Mathf.Pow(swing, 0.8f) * Mathf.PI) + 0.005f * (1f - swing);
                    // Folded as it's pulled up, stretched out before it's set down, toes first a little up.
                    var folded = isFront ? 74f : 42f;
                    bend = swing < 0.3f ? Mathf.SmoothStep(rolled, folded, swing / 0.3f) : swing < 0.86f ? Mathf.SmoothStep(folded, -9f, (swing - 0.3f) / 0.56f) : Mathf.SmoothStep(-9f, 0f, (swing - 0.86f) / 0.14f);
                    var belongs = Flat(rest + reach * along * way);
                    if (m_Lifted[paw] < 0f)
                        (m_Lifted[paw], m_Off[paw]) = (swing, Vector3.ClampMagnitude(was - belongs, 1.5f * k_MostOff));
                    off = m_Off[paw] * (1f - Mathf.SmoothStep(0f, 1f, (swing - m_Lifted[paw]) / Mathf.Max(0.05f, 0.9f - m_Lifted[paw])));
                    m_Load[paw] = -Mathf.Sin(swing * Mathf.PI);
                }
                var place = rest + reach * along * way + off + lift * Vector3.up;
                if (!goes)
                {
                    // It stops: each paw is lifted back under it.
                    var stands = Get(pose, paw);
                    var far = Flat(stands - place).magnitude;
                    place = Vector3.Lerp(stands, place, share) + 4f * share * (1f - share) * Mathf.Min(0.016f, 0.4f * far) * Vector3.up;
                }
                m_Place[paw] = place;
                m_Along[paw] = along * way.z;
                m_Bend[paw] = bend * share;
                // A cat's shoulder blades slide over its ribs: that's half of a front step, and why they stand out in turn.
                m_Shoulder[paw] = share * (isFront ? new Vector3(0f, 0.0055f * m_Load[paw], 0.03f * m_Along[paw]) : new Vector3(0f, 0.0015f * m_Load[paw], 0.006f * m_Along[paw]));
                Set(ref pose, paw, place);
            }
            // The side whose leg is ahead goes ahead, the one whose leg is in the air sinks, and the spine bends between the two.
            var bent = Mathf.Clamp(0.07f * m_Turning, -12f, 12f);
            m_HipsSway = share * new Vector2(5.5f * (m_Along[2] - m_Along[3]) - 0.5f * bent, 1.7f * (m_Load[3] - m_Load[2]));
            m_ChestSway = share * new Vector2(4f * (m_Along[0] - m_Along[1]) + bent, 1.4f * (m_Load[1] - m_Load[0]));
            var beat = 4f * Mathf.PI * m_Stride;
            pose.Hips += share * new Vector3(0.0035f * (m_Load[3] - m_Load[2]), 0.0035f * Mathf.Sin(beat) - 0.006f, 0f);
            pose.Chest += share * new Vector3(0.003f * (m_Load[1] - m_Load[0]), 0.0035f * Mathf.Sin(beat + 1.6f) - 0.012f, 0f);
            // Its head goes low and ahead and stays level, whatever the rest does.
            pose.Head += share * new Vector3(0f, Mathf.Lerp(-0.034f, -0.04f, run), Mathf.Lerp(0.014f, 0.02f, run) + 0.0015f * Mathf.Sin(beat + 0.8f));
            // Its tail hangs back and curves up at the end.
            pose.TailUp += share * Mathf.Lerp(-16f, -6f, run);
            pose.TailBend += share * Mathf.Lerp(5f, 1f, run);
        }

        static Vector3 Flat(Vector3 way) => new(way.x, 0f, way.z);

        static Vector3 Get(in Pose pose, int paw) => paw switch { 0 => pose.Paw0, 1 => pose.Paw1, 2 => pose.Paw2, _ => pose.Paw3 };

        static void Set(ref Pose pose, int paw, Vector3 place)
        {
            switch (paw)
            {
                case 0: pose.Paw0 = place; break;
                case 1: pose.Paw1 = place; break;
                case 2: pose.Paw2 = place; break;
                default: pose.Paw3 = place; break;
            }
        }

        void Blink(ref Pose pose, float deltaTime)
        {
            m_NextBlink -= deltaTime;
            if (m_NextBlink <= 0f)
            {
                m_NextBlink = 1.8f + 5f * (float)m_Random.NextDouble();
                m_Blink = 1f;
            }
            m_Blink = Mathf.Max(0f, m_Blink - deltaTime / 0.22f);
            m_Pleased = Mathf.MoveTowards(m_Pleased, IsPleased ? 0.8f : 0f, deltaTime / 0.6f);
            pose.Lids = Mathf.Max(pose.Lids, m_Pleased, Mathf.Sin(m_Blink * Mathf.PI));
        }

        void LookAt(Vector3? lookAt, in Pose pose, float deltaTime)
        {
            var to = Vector2.zero;
            if (lookAt is { } place && m_Act is not (Act.Sleep or Act.Groom or Act.Stretch))
            {
                var way = m_Root.InverseTransformPoint(place) - pose.Head;
                var yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                // Not at what's behind it: a cat turns around for that, or doesn't care.
                if (Mathf.Abs(yaw) < 115f)
                    to = new Vector2(Mathf.Clamp(yaw, -72f, 72f), Mathf.Clamp(Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg, -35f, 42f));
            }
            else if (m_Walking > 0f)
            {
                // Into the turn, before the rest of it.
                to.x = Mathf.Clamp(0.22f * m_Turning, -32f, 32f);
            }
            m_Look = Vector2.Lerp(m_Look, to, Share(4.5f, deltaTime));
        }

        // Each paw on what's really under it, as on a sofa's cushions.
        void StepOn(ref Pose pose, Func<Vector3, float?> ground, float deltaTime)
        {
            var mean = 0f;
            for (var paw = 0; paw < 4; paw++)
            {
                var place = Get(pose, paw);
                var high = ground != null && m_Act != Act.Leap ? ground(m_Root.TransformPoint(new Vector3(place.x, 0f, place.z))) ?? 0f : 0f;
                m_Step[paw] = Mathf.Lerp(m_Step[paw], Mathf.Clamp(high, -0.05f, 0.05f), Share(14f, deltaTime));
                place.y += m_Step[paw];
                Set(ref pose, paw, place);
                mean += m_Step[paw] / 4f;
            }
            pose.Hips.y += Mathf.Lerp(mean, (m_Step[2] + m_Step[3]) / 2f, 0.6f);
            pose.Chest.y += Mathf.Lerp(mean, (m_Step[0] + m_Step[1]) / 2f, 0.6f);
            pose.Head.y += mean;
        }

        // ---- The bones

        void Put(in Pose pose, float breath)
        {
            var lean = Quaternion.Euler(0f, 0f, pose.Roll);
            var spine = Quaternion.LookRotation((pose.Chest - pose.Hips).normalized) * lean;
            var hips = spine * Quaternion.Euler(-pose.HipsPitch * 0.5f, m_HipsSway.x, m_HipsSway.y);
            var chest = spine * Quaternion.Euler(-pose.ChestPitch, m_ChestSway.x, m_ChestSway.y);
            Bone_(Bone.Hips, pose.Hips, hips);
            // A back rounds as it folds up.
            var folded = Mathf.Clamp01((0.23f - (pose.Chest - pose.Hips).magnitude) / 0.08f);
            Bone_(Bone.Belly, Vector3.Lerp(pose.Hips, pose.Chest, 0.52f) + spine * new Vector3(0f, 0.018f * folded, 0f), spine);
            Bone_(Bone.Chest, pose.Chest, chest);
            m_Bones[(int)Bone.Chest].localScale = new Vector3(1f + 0.012f * breath, 1f + 0.01f * breath, 1f);
            m_Bones[(int)Bone.Belly].localScale = new Vector3(1f + 0.016f * breath, 1f + 0.01f * breath, 1f);

            var neckAt = pose.Chest + chest * (BrambleShape.Rest[(int)Bone.Neck] - BrambleShape.Rest[(int)Bone.Chest]);
            var neckWay = BrambleShape.Rest[(int)Bone.Head] - BrambleShape.Rest[(int)Bone.Neck];
            // The head comes along as it looks up, down or aside.
            var head = pose.Head + new Vector3(0.00025f * m_Look.x, 0.0002f * m_Look.y, -0.00012f * Mathf.Abs(m_Look.x));
            Bone_(Bone.Neck, neckAt, Quaternion.FromToRotation(neckWay, head - neckAt) * Quaternion.Euler(0f, 0.3f * m_Look.x, 0f));
            Bone_(Bone.Head, head, Quaternion.Euler(-pose.HeadPitch - m_Look.y, m_Look.x, 0.12f * m_Look.x) * lean);
            for (var side = 0; side < 2; side++)
            {
                var ear = Bone.EarLeft + side;
                // An ear flicks now and then, and they go back in a leap.
                var flick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(m_Time * (0.83f + 0.21f * side) + 2f * side)), 40f) * Mathf.Sin(m_Time * 38f) * 16f;
                var back = m_Act == Act.Leap ? -22f : 0f;
                Child(ear, Bone.Head, Quaternion.Euler(back, flick, 0f));
                // From up in the head to over the eye, the rim a little ahead.
                var lid = Mathf.Lerp(k_LidOpen, k_LidShut, pose.Lids);
                m_Lids[2 * side].localRotation = LidTurn(side, lid);
                m_Lids[2 * side + 1].localRotation = LidTurn(side, lid + k_Rim);
            }
            Tail(pose, hips);
            for (var paw = 0; paw < 4; paw++)
                Leg(pose, paw, paw < 2 ? chest : hips);
        }

        // In degrees: how far an eyelid reaches around the eye from its middle, how far up the lower one comes, where the upper one's middle is with the eye open and shut, how wide the dark
        // rim along them is, how far out the eyes look, and how much higher their outer corners are.
        const float k_LidReach = 118f;
        const float k_LowerLid = -37f;
        const float k_LidOpen = -(k_LidReach + 42f);
        const float k_LidShut = -(k_LidReach - 42f);
        const float k_Rim = 5f;
        const float k_EyesOut = 13f;
        const float k_Slant = 22f;

        static Quaternion LidTurn(int side, float turn) => Quaternion.Euler(0f, side == 0 ? -k_EyesOut : k_EyesOut, side == 0 ? -k_Slant : k_Slant) * Quaternion.Euler(turn, 0f, 0f);

        void Bone_(Bone bone, Vector3 at, Quaternion turn)
        {
            m_Bones[(int)bone].localPosition = at;
            m_Bones[(int)bone].localRotation = turn;
        }

        void Child(Bone bone, Bone of, Quaternion turn)
        {
            var parent = m_Bones[(int)of];
            Bone_(bone, parent.localPosition + parent.localRotation * (BrambleShape.Rest[(int)bone] - BrambleShape.Rest[(int)of]), parent.localRotation * turn);
        }

        void Tail(in Pose pose, Quaternion hips)
        {
            var at = pose.Hips + hips * (BrambleShape.Rest[(int)Bone.Tail0] - BrambleShape.Rest[(int)Bone.Hips]);
            // Level, whatever the hips do, so that TailUp is what it says.
            var turn = Quaternion.Euler(pose.TailUp, 0f, 0f);
            var lively = m_Act switch { Act.Sleep => 0.15f, Act.Lie => 0.7f, Act.Crouch => 1.6f, _ => 1f };
            for (var i = 0; i < BrambleShape.k_TailBones; i++)
            {
                // A wave that runs along it, and the tip flicks.
                var sway = lively * (4f + 1.6f * i) * Mathf.Sin(m_Time * 1.7f - 0.75f * i) + (i == 5 ? lively * 9f * Mathf.Sin(m_Time * 4.3f) : 0f);
                turn *= Quaternion.Euler(pose.TailBend, pose.TailCurl + sway - Mathf.Clamp(0.03f * m_Turning, -7f, 7f), 0f);
                var next = at + turn * (k_TailLength * Vector3.back);
                // On the ground at most, never in it.
                var lowest = 0.021f;
                if (next.y < lowest && m_Act != Act.Leap)
                {
                    next.y = lowest;
                    var way = (next - at).normalized;
                    turn = Quaternion.LookRotation(-way, Vector3.up);
                    next = at + k_TailLength * way;
                }
                Bone_(Bone.Tail0 + i, at, turn);
                at = next;
            }
        }

        void Leg(in Pose pose, int paw, Quaternion body)
        {
            var isFront = paw < 2;
            var side = paw % 2 == 0 ? -1f : 1f;
            var upper = PawBone(paw) - 2;
            var (trunk, trunkAt) = isFront ? (Bone.Chest, pose.Chest) : (Bone.Hips, pose.Hips);
            Vector3 restA = BrambleShape.Rest[(int)upper], restB = BrambleShape.Rest[(int)upper + 1], restC = BrambleShape.Rest[(int)upper + 2];
            var a = trunkAt + body * (restA - BrambleShape.Rest[(int)trunk] + m_Shoulder[paw]);
            var place = Get(pose, paw);
            // A paw in the air hangs a little; in a step it does more (Walk).
            var hang = Mathf.Clamp01((place.y - k_Ground - Mathf.Max(0f, m_Step[paw])) / 0.05f);
            var c = place + (isFront ? Quaternion.Euler(Mathf.Lerp(45f * hang, m_Bend[paw], m_Walking), 0f, 0f) * k_Wrist
                : Quaternion.Euler(Mathf.Lerp(35f * hang, m_Bend[paw], m_Walking), 0f, 0f) * Vector3.Slerp(k_Heel, k_HeelFlat.normalized * k_Heel.magnitude, pose.Flat));
            float one = (restB - restA).magnitude, two = (restC - restB).magnitude;
            // Elbows point back, knees ahead and out.
            var b = Reach(a, ref c, one, two, isFront ? new Vector3(side * 0.25f, -0.1f, -1f) : new Vector3(side * 0.45f, 0.35f, 1f));
            b.y = Mathf.Max(b.y, 0.02f);
            Bone_(upper, a, Quaternion.FromToRotation(restB - restA, b - a));
            Bone_(upper + 1, b, Quaternion.FromToRotation(restC - restB, c - b));
            Bone_(upper + 2, c, Quaternion.FromToRotation(PawRest(paw) - restC, place - c));
        }

        // Where the joint between two bones of these lengths is, from a to c, bent this way. c comes nearer if it's out of reach.
        public static Vector3 Reach(Vector3 a, ref Vector3 c, float one, float two, Vector3 bend)
        {
            var way = c - a;
            var far = Mathf.Clamp(way.magnitude, Mathf.Abs(one - two) + 1e-4f, one + two - 1e-4f);
            way = way.sqrMagnitude > 1e-10f ? way.normalized : Vector3.down;
            c = a + far * way;
            var along = (one * one - two * two + far * far) / (2f * far);
            bend -= Vector3.Dot(bend, way) * way;
            return a + along * way + Mathf.Sqrt(Mathf.Max(0f, one * one - along * along)) * bend.normalized;
        }

        // Five on either side, thin and bent down a little, seen from both sides.
        static Mesh MakeWhiskers()
        {
            var points = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (var side = -1; side <= 1; side += 2)
                for (var i = 0; i < 5; i++)
                {
                    var from = new Vector3(side * 0.0175f, 0.2865f + 0.0028f * (i % 3), 0.2475f - 0.0035f * (i / 2));
                    var way = Quaternion.Euler(0f, side * (2f + 6f * i), side * (i * 9f - 20f)) * new Vector3(side, 0f, 0f);
                    const int parts = 5;
                    for (var part = 0; part <= parts; part++)
                    {
                        var along = (float)part / parts;
                        var at = from + 0.052f * along * way + 0.009f * along * along * Vector3.down;
                        var half = 0.00045f * (1f - 0.8f * along);
                        points.Add(at + half * Vector3.up);
                        points.Add(at - half * Vector3.up);
                        if (part == 0)
                            continue;
                        int d = points.Count - 1, c = d - 1, b = d - 2, a = d - 3;
                        triangles.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c });
                    }
                }
            var mesh = new Mesh { name = "Bramble Whiskers" };
            mesh.SetVertices(points);
            mesh.SetNormals(points.ConvertAll(_ => Vector3.up));
            mesh.SetUVs(0, points.ConvertAll(_ => Vector2.zero));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Its nose and mouth

        // A small cushion with three rounded corners, the lowest in the middle.
        static Mesh MakeNose()
        {
            const int around = 30, rings = 6;
            var middle = BrambleShape.OnFace(0f, 0.2995f);
            var points = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (var r = 0; r <= rings; r++)
                for (var i = 0; i < around; i++)
                {
                    float turn = 2f * Mathf.PI * i / around, far = (float)r / rings;
                    // Three corners: two above and one below.
                    var reach = 1f + 0.2f * Mathf.Sin(3f * turn) * -1f;
                    var x = far * reach * 0.0063f * Mathf.Cos(turn);
                    var y = far * reach * 0.0045f * Mathf.Sin(turn);
                    var skin = BrambleShape.OnFace(x, middle.y + y);
                    points.Add(new Vector3(x, middle.y + y, skin.z - 0.0008f + 0.0026f * Mathf.Sqrt(Mathf.Max(0f, 1f - far * far))));
                    if (r == 0)
                        continue;
                    int at = r * around + i, next = r * around + (i + 1) % around;
                    triangles.AddRange(new[] { at - around, next, at, at - around, next - around, next });
                }
            return Finished("Bramble Nose", points, triangles);
        }

        // The line down from its nose and the two that curve away under the muzzle, and its nostrils.
        static Mesh MakeMouth()
        {
            var points = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            Stroke(t => new Vector2(0f, Mathf.Lerp(0.2965f, 0.2855f, t)), 0.0003f, 0.0011f);
            for (var side = -1; side <= 1; side += 2)
            {
                var s = side;
                Stroke(t => new Vector2(s * 0.0135f * t, 0.2855f - 0.0055f * Mathf.Sin(Mathf.PI * 0.55f * t)), 0.0004f, 0.0011f);
                Stroke(t => new Vector2(s * Mathf.Lerp(0.0019f, 0.0044f, t), 0.2982f + 0.0011f * Mathf.Sin(Mathf.PI * t)), 0.00055f, 0.0021f);
            }
            return Finished("Bramble Mouth", points, triangles);

            // wide: half of it. out_: how far before the skin, as the fur there is a little longer.
            void Stroke(System.Func<float, Vector2> line, float wide, float out_)
            {
                const int parts = 10;
                for (var i = 0; i <= parts; i++)
                {
                    var t = (float)i / parts;
                    var way = (line(Mathf.Min(1f, t + 0.02f)) - line(Mathf.Max(0f, t - 0.02f))).normalized;
                    var half = wide * (0.35f + 0.65f * Mathf.Sin(Mathf.PI * Mathf.Clamp(t, 0.08f, 0.92f))) * new Vector2(-way.y, way.x);
                    foreach (var p in new[] { line(t) + half, line(t) - half })
                        points.Add(BrambleShape.OnFace(p.x, p.y) + out_ * Vector3.forward);
                    if (i == 0)
                        continue;
                    int d = points.Count - 1, c = d - 1, b = d - 2, a = d - 3;
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            }
        }

        // Every side of it towards the front.
        static Mesh Finished(string name, System.Collections.Generic.List<Vector3> points, System.Collections.Generic.List<int> triangles)
        {
            for (var i = 0; i < triangles.Count; i += 3)
                if (Vector3.Cross(points[triangles[i + 1]] - points[triangles[i]], points[triangles[i + 2]] - points[triangles[i]]).z < 0f)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetUVs(0, points.ConvertAll(_ => Vector2.zero));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Its eyes

        // A part of a ball around z, this many degrees from there to its edge, its texture seen from the front.
        static Mesh MakeBall(float reach)
        {
            const int around = 32, rings = 12;
            var points = new Vector3[around * rings + 1];
            var uvs = new Vector2[points.Length];
            var triangles = new System.Collections.Generic.List<int>();
            points[0] = Vector3.forward;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (var r = 0; r < rings; r++)
                for (var i = 0; i < around; i++)
                {
                    float far = (r + 1f) / rings * reach * Mathf.Deg2Rad, turn = 2f * Mathf.PI * i / around;
                    var p = new Vector3(Mathf.Sin(far) * Mathf.Cos(turn), Mathf.Sin(far) * Mathf.Sin(turn), Mathf.Cos(far));
                    var at = 1 + r * around + i;
                    points[at] = p;
                    uvs[at] = new Vector2(0.5f + 0.5f * p.x, 0.5f + 0.5f * p.y);
                    int next = 1 + r * around + (i + 1) % around;
                    if (r == 0)
                        triangles.AddRange(new[] { 0, next, at });
                    else
                        triangles.AddRange(new[] { at - around, next, at, at - around, next - around, next });
                }
            // Seen from outside.
            for (var i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
            var mesh = new Mesh { name = "Bramble Eye" };
            mesh.SetVertices(points);
            mesh.SetNormals(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A muted green iris, golden near the upright pupil, and darker above, under the lid.
        static Texture2D MakeIris()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                float x = (i % size + 0.5f) / size * 2f - 1f, y = (i / size + 0.5f) / size * 2f - 1f;
                var far = Mathf.Sqrt(x * x + y * y);
                var fibre = 0.5f + 0.5f * Mathf.Sin(Mathf.Atan2(y, x) * 46f + 3f * Mathf.Sin(far * 19f));
                var color = Color.Lerp(new Color(0.72f, 0.62f, 0.30f), new Color(0.44f, 0.50f, 0.27f), Mathf.SmoothStep(0f, 1f, (far - 0.2f) / 0.5f)) * (0.9f + 0.1f * fibre);
                color *= Mathf.Lerp(1f, 0.5f, Mathf.SmoothStep(0f, 1f, (y - 0.05f) / 0.5f));
                color = Color.Lerp(color, new Color(0.03f, 0.05f, 0.07f), Mathf.SmoothStep(0f, 1f, (far - 0.74f) / 0.1f));
                var pupil = Mathf.Sqrt(x * x / 0.06f + y * y / 0.3f);
                color = Color.Lerp(new Color(0.01f, 0.01f, 0.015f), color, Mathf.SmoothStep(0f, 1f, (pupil - 0.9f) / 0.2f));
                // The light of a window in it, which makes it look alive.
                color = Color.Lerp(color, Color.white, Mathf.SmoothStep(0f, 1f, (0.085f - new Vector2(x + 0.2f, y - 0.24f).magnitude) / 0.04f));
                color.a = 1f;
                pixels[i] = color;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Bramble Iris", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        public void Dispose()
        {
            foreach (var material in m_Fur)
                Free(material);
            foreach (var made in new Object[] { m_Eye, m_Lid, m_Whisker, m_NoseMaterial, m_Line, m_Mouth, m_Mesh, m_Ball, m_LidBall, m_Whiskers, m_NoseMesh, m_MouthMesh, m_Iris })
                Free(made);

            static void Free(Object made)
            {
                if (made == null)
                    return;
                if (Application.isPlaying)
                    Object.Destroy(made);
                else
                    Object.DestroyImmediate(made);
            }
        }
    }
}
