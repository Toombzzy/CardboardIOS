using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    // A bird's wing: where each of its long feathers is, from folded against the body to fully open. An arm of three bones unfolds like a Z, and each feather's root rides on it. Folded,
    // the whole wing bends around the body's side; open it's flat. Pure arithmetic, for the shape (which is made open) and every frame.
    // In the shoulder's space: x outward, y up over the back, z toward the head. It's the right wing; the left is its mirror image.
    public static class Wing
    {
        // On the upper arm, the forearm and the hand, from the body outward.
        public const int k_Arm = 3, k_Forearm = 8, k_Hand = 10;
        public const int k_Quills = k_Arm + k_Forearm + k_Hand;
        const float k_Upper = 0.036f, k_Lower = 0.052f, k_Fingers = 0.034f;
        // How round the body is where a folded wing lies on it, in meters.
        const float k_Body = 0.045f;

        public struct Pose
        {
            // From 0, folded, to 1.
            public float Open;
            // In degrees: how far down it hangs from the shoulder, how far its front edge is turned down, how far the whole wing is swept back, and how much its tips bend up.
            public float Down, Twist, Back, Flex;

            public static Pose Lerp(in Pose a, in Pose b, float t) => new()
            {
                Open = Mathf.Lerp(a.Open, b.Open, t), Down = Mathf.Lerp(a.Down, b.Down, t), Twist = Mathf.Lerp(a.Twist, b.Twist, t), Back = Mathf.Lerp(a.Back, b.Back, t), Flex = Mathf.Lerp(a.Flex, b.Flex, t),
            };
        }

        // As it lies against the body.
        public static readonly Pose Folded = new() { Open = 0f, Down = 28f };
        // As its feathers are made.
        public static readonly Pose Made = new() { Open = 1f };

        // In meters.
        public static float Length(int quill)
        {
            if (quill < k_Arm)
                return 0.055f + 0.011f * quill;
            if (quill < k_Arm + k_Forearm)
                return Mathf.Lerp(0.083f, 0.088f, (quill - k_Arm) / (k_Forearm - 1f));
            var out_ = (quill - k_Arm - k_Forearm) / (k_Hand - 1f);
            return Mathf.Lerp(0.092f, 0.126f, Mathf.Sin(Mathf.Min(1f, out_ * 1.2f) * Mathf.PI / 2f)) - 0.014f * Mathf.Max(0f, out_ - 0.85f) / 0.15f;
        }

        // In degrees from straight out, on the flat wing: -90 is straight back.
        static (float folded, float open) Angle(int quill)
        {
            if (quill < k_Arm)
                return (-93f, -104f + 3.5f * quill);
            if (quill < k_Arm + k_Forearm)
                return (-92f, Mathf.Lerp(-95f, -84f, (quill - k_Arm) / (k_Forearm - 1f)));
            var out_ = (quill - k_Arm - k_Forearm) / (k_Hand - 1f);
            return (-92.5f - 2.5f * out_, Mathf.Lerp(-78f, -11f, out_));
        }

        // Where the root of a feather is on the flat wing, x outward and y toward the head, and the way its bone goes, in degrees.
        public static (Vector2 at, float bone) Root(int quill, float open)
        {
            float upper = Mathf.Lerp(-97f, -30f, open), lower = Mathf.Lerp(50f, 22f, open), hand = Mathf.Lerp(-74f, -12f, open);
            Vector2 elbow = k_Upper * Way(upper), wrist = elbow + k_Lower * Way(lower);
            if (quill < k_Arm)
                return (Mathf.Lerp(0.35f, 0.95f, quill / (k_Arm - 1f)) * elbow, upper);
            if (quill < k_Arm + k_Forearm)
                return (Vector2.Lerp(elbow, wrist, 0.07f + 0.9f * (quill - k_Arm) / (k_Forearm - 1f)), lower);
            return (wrist + (quill - k_Arm - k_Forearm) / (k_Hand - 1f) * k_Fingers * Way(hand), hand);
        }

        static Vector2 Way(float degrees) => new(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        // Each feather's root, and its turn: its own z along it and its y out of the wing's upper side.
        public static (Vector3 at, Quaternion turn) Quill(in Pose pose, int quill)
        {
            var (root, _) = Root(quill, pose.Open);
            var (folded, open) = Angle(quill);
            var angle = Mathf.Lerp(folded, open, pose.Open);
            // Around the body while it's folded.
            var bent = (1f - pose.Open) * (1f - pose.Open) / k_Body;
            var start = pose.Down * Mathf.Deg2Rad;
            var tilt = start + bent * root.x;
            var at = bent > 0.01f ? new Vector3((Mathf.Sin(tilt) - Mathf.Sin(start)) / bent, (Mathf.Cos(tilt) - Mathf.Cos(start)) / bent, root.y)
                : new Vector3(root.x * Mathf.Cos(start), -root.x * Mathf.Sin(start), root.y);
            var across = new Vector3(Mathf.Cos(tilt), -Mathf.Sin(tilt), 0f);
            var up = new Vector3(Mathf.Sin(tilt), Mathf.Cos(tilt), 0f);
            // The inner ones lie over the outer ones. Folded, its front edge goes down to the chest, which is narrower there.
            var ahead = Mathf.Max(0f, root.y + 0.005f) * (1f - pose.Open);
            at += (0.0009f + 0.00021f * (k_Quills - quill) - 8f * ahead * ahead) * up;
            var way = Mathf.Cos(angle * Mathf.Deg2Rad) * across + Mathf.Sin(angle * Mathf.Deg2Rad) * Vector3.forward;
            // The tips of the hand's feathers bend with the air.
            var out_ = Mathf.Max(0f, (quill - k_Arm - k_Forearm + 1f) / k_Hand);
            var bend = Quaternion.AngleAxis(pose.Flex * out_ * out_, Vector3.Cross(way, up));
            var turn = Quaternion.LookRotation(bend * way, bend * up);
            // Folded, both wings come together over the tail, and lie down on the rump.
            var whole = Quaternion.Euler(Mathf.Lerp(-1.5f, 0f, pose.Open) + pose.Twist, Mathf.Lerp(12f, 0f, pose.Open) + pose.Back, 0f);
            return (whole * at, whole * turn);
        }

        public static (Vector3 at, Quaternion turn) Mirrored((Vector3 at, Quaternion turn) quill) =>
            (new Vector3(-quill.at.x, quill.at.y, quill.at.z), new Quaternion(quill.turn.x, -quill.turn.y, -quill.turn.z, quill.turn.w));
    }
}
