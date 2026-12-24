using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using UnityEngine.InputSystem;
#endif

namespace CardboardXR.Hands
{
    // A controller's buttons, by Nintendo's names. The order is CardboardXRControllers.mm's.
    [Flags]
    public enum PadButtons
    {
        None = 0,
        A = 1 << 0,
        B = 1 << 1,
        X = 1 << 2,
        Y = 1 << 3,
        L = 1 << 4,
        R = 1 << 5,
        ZL = 1 << 6,
        ZR = 1 << 7,
        Plus = 1 << 8,
        Minus = 1 << 9,
        Home = 1 << 10,
        LeftStick = 1 << 11,
        RightStick = 1 << 12,
        Up = 1 << 13,
        Down = 1 << 14,
        Left = 1 << 15,
        Right = 1 << 16,
    }

    // One connected controller now.
    public struct Pad
    {
        public string Name;
        // 0 to 1, or below 0 if the controller doesn't say.
        public float Battery;
        public bool Charging;
        public PadButtons Buttons;
        public Vector2 LeftStick;
        public Vector2 RightStick;

        // How far a stick is pushed before it counts, since they rarely rest at exactly nothing.
        const float k_StickShown = 0.3f;

        // The name and battery, for the menu.
        public string Status => Battery < 0f ? $"{Name}: connected"
            : $"{Name}: connected, battery {Mathf.RoundToInt(Battery * 100f)}%{(Charging ? ", charging" : "")}";

        // What's pressed, for trying the buttons: "A + ZR", or empty.
        public string Pressed
        {
            get
            {
                var text = new StringBuilder();
                foreach (PadButtons button in Enum.GetValues(typeof(PadButtons)))
                {
                    if (button != PadButtons.None && (Buttons & button) != 0)
                        Add(button switch
                        {
                            PadButtons.Plus => "+",
                            PadButtons.Minus => "-",
                            PadButtons.LeftStick => "left stick press",
                            PadButtons.RightStick => "right stick press",
                            _ => button.ToString(),
                        });
                }
                if (LeftStick.magnitude > k_StickShown)
                    Add("left stick");
                if (RightStick.magnitude > k_StickShown)
                    Add("right stick");
                return text.ToString();

                void Add(string name) => text.Append(text.Length > 0 ? ", " : "").Append(name);
            }
        }
    }

    // The connected Bluetooth controllers. On the iPhone from CardboardXRControllers.mm, because Unity's own
    // input takes only whole controllers and not one Joy-Con, and doesn't know the battery. Elsewhere from
    // Unity, which is enough to try things in the Editor.
    public static class Controllers
    {
        static readonly List<Pad> s_Pads = new();

        // As of the last Refresh, which ControllerInput does each frame.
        public static IReadOnlyList<Pad> Pads => s_Pads;

#if UNITY_IOS && !UNITY_EDITOR
        const float k_NameSeconds = 1f;

        static readonly List<string> s_Names = new();
        static float s_NamesAt = float.NegativeInfinity;
        static readonly float[] s_Values = new float[7];

        public static void Refresh()
        {
            s_Pads.Clear();
            var count = CardboardXR_ControllerCount();
            // The names seldom change, and each is a new string.
            if (count != s_Names.Count || Time.unscaledTime - s_NamesAt > k_NameSeconds)
            {
                s_NamesAt = Time.unscaledTime;
                s_Names.Clear();
                for (var i = 0; i < count; i++)
                    s_Names.Add(CardboardXR_ControllerName(i));
            }
            for (var i = 0; i < count; i++)
            {
                if (CardboardXR_ControllerRead(i, s_Values) == 0)
                    continue;
                s_Pads.Add(new Pad
                {
                    Name = s_Names[i],
                    Buttons = (PadButtons)(int)s_Values[0],
                    Battery = s_Values[1],
                    Charging = s_Values[2] > 0.5f,
                    LeftStick = new Vector2(s_Values[3], s_Values[4]),
                    RightStick = new Vector2(s_Values[5], s_Values[6]),
                });
            }
        }

        [DllImport("__Internal")] static extern int CardboardXR_ControllerCount();
        [DllImport("__Internal")] static extern string CardboardXR_ControllerName(int index);
        [DllImport("__Internal")] static extern int CardboardXR_ControllerRead(int index, [Out] float[] values);
#else
        public static void Refresh()
        {
            s_Pads.Clear();
            foreach (var gamepad in Gamepad.all)
            {
                var buttons = PadButtons.None;
                void Add(UnityEngine.InputSystem.Controls.ButtonControl control, PadButtons button)
                {
                    if (control.isPressed)
                        buttons |= button;
                }
                Add(gamepad.aButton, PadButtons.A);
                Add(gamepad.bButton, PadButtons.B);
                Add(gamepad.xButton, PadButtons.X);
                Add(gamepad.yButton, PadButtons.Y);
                Add(gamepad.leftShoulder, PadButtons.L);
                Add(gamepad.rightShoulder, PadButtons.R);
                Add(gamepad.leftTrigger, PadButtons.ZL);
                Add(gamepad.rightTrigger, PadButtons.ZR);
                Add(gamepad.startButton, PadButtons.Plus);
                Add(gamepad.selectButton, PadButtons.Minus);
                Add(gamepad.leftStickButton, PadButtons.LeftStick);
                Add(gamepad.rightStickButton, PadButtons.RightStick);
                Add(gamepad.dpad.up, PadButtons.Up);
                Add(gamepad.dpad.down, PadButtons.Down);
                Add(gamepad.dpad.left, PadButtons.Left);
                Add(gamepad.dpad.right, PadButtons.Right);
                s_Pads.Add(new Pad
                {
                    Name = gamepad.displayName,
                    Battery = -1f,
                    Buttons = buttons,
                    LeftStick = gamepad.leftStick.ReadValue(),
                    RightStick = gamepad.rightStick.ReadValue(),
                });
            }
        }
#endif
    }
}
