using System;
using CardboardXR.Hands;
using UnityEngine;

namespace CardboardXR.Demos.Steam
{
    // A controller as the PC is told of it: an Xbox one, which every PC game knows. Joy-Cons' buttons go by what's printed on them, so that a game's own "press A" is the button with the A.
    public readonly struct XboxPad : IEquatable<XboxPad>
    {
        // Limelight.h's flags.
        const int k_Up = 0x0001, k_Down = 0x0002, k_Left = 0x0004, k_Right = 0x0008, k_Play = 0x0010, k_Back = 0x0020, k_LeftStick = 0x0040, k_RightStick = 0x0080;
        const int k_Lb = 0x0100, k_Rb = 0x0200, k_A = 0x1000, k_B = 0x2000, k_X = 0x4000, k_Y = 0x8000;
        // The one with the logo, which opens Steam's own menu over a game.
        public const int k_Steam = 0x0400;

        // A stick rarely rests at exactly nothing; from here on it counts.
        const float k_Rest = 0.08f;
        // Smaller changes than this aren't worth telling.
        const float k_Step = 1f / 128f;

        static readonly (PadButtons from, int to)[] k_Buttons =
        {
            (PadButtons.A, k_A), (PadButtons.B, k_B), (PadButtons.X, k_X), (PadButtons.Y, k_Y), (PadButtons.L, k_Lb), (PadButtons.R, k_Rb), (PadButtons.Plus, k_Play), (PadButtons.Minus, k_Back),
            (PadButtons.LeftStick, k_LeftStick), (PadButtons.RightStick, k_RightStick), (PadButtons.Up, k_Up), (PadButtons.Down, k_Down), (PadButtons.Left, k_Left), (PadButtons.Right, k_Right),
        };

        public readonly int Buttons;
        // From 0 to 255.
        public readonly int LeftTrigger;
        public readonly int RightTrigger;
        public readonly Vector2 Left;
        public readonly Vector2 Right;

        public XboxPad(PadButtons buttons, Vector2 left, Vector2 right, bool steam = false)
        {
            Buttons = steam ? k_Steam : 0;
            foreach (var (from, to) in k_Buttons)
            {
                if ((buttons & from) != 0)
                    Buttons |= to;
            }
            LeftTrigger = (buttons & PadButtons.ZL) != 0 ? 255 : 0;
            RightTrigger = (buttons & PadButtons.ZR) != 0 ? 255 : 0;
            Left = Settled(left);
            Right = Settled(right);
        }

        static Vector2 Settled(Vector2 stick)
        {
            var far = stick.magnitude;
            if (far < k_Rest)
                return Vector2.zero;
            stick *= Mathf.Min(1f, (far - k_Rest) / (1f - k_Rest)) / far;
            return new Vector2(Mathf.Round(stick.x / k_Step) * k_Step, Mathf.Round(stick.y / k_Step) * k_Step);
        }

        public bool Equals(XboxPad other) => Buttons == other.Buttons && LeftTrigger == other.LeftTrigger && RightTrigger == other.RightTrigger && Left == other.Left && Right == other.Right;
        public override bool Equals(object other) => other is XboxPad pad && Equals(pad);
        public override int GetHashCode() => HashCode.Combine(Buttons, LeftTrigger, RightTrigger, Left, Right);
    }
}
