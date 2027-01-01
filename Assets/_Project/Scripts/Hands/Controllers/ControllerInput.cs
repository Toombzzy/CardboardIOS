using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Hands
{
    // What a controller asks for, apart from pressing what's looked at.
    public enum ControllerAction
    {
        // B
        Back,
        // +
        Menu,
        // -
        Recenter,
        // X
        Play,
        // Y
        Extra,
        // Either stick or the direction buttons, again and again while held.
        Up,
        Down,
        Left,
        Right,
    }

    // A demo's PinchRouter.Handler that also has uses for a controller's other buttons.
    public interface IControllerHandler
    {
        // True to take it, false for what it does everywhere. Not asked while the settings panel is open.
        bool TryControllerAction(ControllerAction action);
    }

    // A game that's played with the controllers, such as Mario 64: while it's being played they're its own, and neither
    // press nor move anything else. Only - and Home stay the app's: a tap of - recenters, or is the game's if it uses it, and holding it
    // opens the settings; Home opens the apps.
    public interface IControllerGame
    {
        bool IsPlaying { get; }

        // Whether it has a use for a tap of -, such as for a console's Select.
        bool UsesMinus => false;

        // Every frame, all controllers as one.
        void Play(PadButtons buttons, Vector2 left, Vector2 right);
    }

    // Works the app with a Bluetooth controller: the direction buttons or a stick step from button to button
    // (ButtonFocus), or the head aims, and A or any shoulder button or trigger presses the one ringed or
    // looked at, just as a pinch does (PinchRouter). Home opens and closes the settings panel with the apps, in a game too, which then waits. B goes back, + opens and closes the
    // settings panel and - recenters, unless the demo has its own use for them (IControllerHandler).
    // Joy-Cons can't point by being moved, because iOS doesn't pass on their motion. All connected
    // controllers count as one, so two single Joy-Cons work as a pair. The Controllers page of the
    // settings menu shows what's connected. Put it on the XR Origin, beside SettingsSummoner. Logs [Controller].
    // Before GazePointer, which points where this says.
    [DefaultExecutionOrder(-10)]
    public class ControllerInput : MonoBehaviour
    {
        const PadButtons k_Press = PadButtons.A | PadButtons.L | PadButtons.R | PadButtons.ZL | PadButtons.ZR;

        const float k_MinusSeconds = 0.1f;

        [SerializeField] GazePointer m_Gaze;
        [Tooltip("The settings panel, which the ring stays in while it's open.")]
        [SerializeField] RectTransform m_Panel;

        readonly StickSteps m_Steps = new();
        SettingsSummoner m_Settings;
        ButtonFocus m_Focus;
        PadButtons m_Last;
        readonly HeldButton m_Minus = new();
        // A tap of - is only known once it's let go, so the game gets it until then.
        float m_MinusUntil = float.NegativeInfinity;
        bool m_Pressing;
        // Whether a game has them, and those still held from before that changed, which count for neither.
        bool m_Playing;
        PadButtons m_Stale;
        bool m_WasHome;
        int m_Count;
        float m_LastPinch = float.NegativeInfinity;

        // When a game was last given a button or a stick.
        public static float PlayedAt { get; private set; } = float.NegativeInfinity;

        void Start() => m_Settings = GetComponent<SettingsSummoner>();

        void OnDisable()
        {
            EndPress();
            m_Focus?.Clear();
        }

        void Update()
        {
            m_Focus ??= new ButtonFocus(m_Gaze);
            // A pinch presses the ringed button like any other, and then the head aims again.
            if (PinchRouter.LastPinch > m_LastPinch)
            {
                m_LastPinch = PinchRouter.LastPinch;
                m_Gaze.ReturnToHead();
            }
            m_Focus.Update();
            Controllers.Refresh();
            var pads = Controllers.Pads;
            if (pads.Count != m_Count)
            {
                m_Count = pads.Count;
                Debug.Log($"[Controller] {m_Count} connected");
                foreach (var pad in pads)
                    Debug.Log($"[Controller] {pad.Status}");
            }

            var buttons = PadButtons.None;
            var left = Vector2.zero;
            var right = Vector2.zero;
            if (VisionSettings.UseController.On)
            {
                foreach (var pad in pads)
                {
                    buttons |= pad.Buttons;
                    left = Larger(left, pad.LeftStick);
                    right = Larger(right, pad.RightStick);
                }
                if (VisionSettings.SwapAb.On)
                    buttons = SwapAb(buttons);
            }
            var home = (buttons & PadButtons.Home) != 0;
            if (home && !m_WasHome)
            {
                Debug.Log("[Controller] Home");
                m_Settings.ToggleApps();
            }
            m_WasHome = home;
            var stick = Larger(left, right);
            var game = SettingsSummoner.IsPanelOpen ? null : PinchRouter.Handler as IControllerGame;
            var playing = game != null && game.IsPlaying;
            if (playing != m_Playing)
            {
                m_Playing = playing;
                m_Stale = buttons;
                EndPress();
                m_Focus.Clear();
                Debug.Log($"[Controller] {(playing ? "Playing a game" : "Working the app")}");
            }
            m_Stale &= buttons;
            buttons &= ~m_Stale;
            if (playing)
            {
                m_Last = buttons;
                var given = buttons & ~(PadButtons.Minus | PadButtons.Home);
                if (Time.unscaledTime < m_MinusUntil)
                    given |= PadButtons.Minus;
                if (given != PadButtons.None || Larger(left, right).magnitude > 0.3f)
                    PlayedAt = Time.unscaledTime;
                game.Play(given, left, right);
                switch (m_Minus.Update((buttons & PadButtons.Minus) != 0, Time.unscaledTime))
                {
                    case HeldButton.Press.Tap when game.UsesMinus:
                        m_MinusUntil = Time.unscaledTime + k_MinusSeconds;
                        break;
                    case HeldButton.Press.Tap:
                        m_Gaze.OnHold.Invoke();
                        break;
                    case HeldButton.Press.Hold:
                        m_Settings.Open();
                        break;
                }
                return;
            }
            var began = buttons & ~m_Last;
            m_Last = buttons;

            var press = (buttons & k_Press) != 0;
            if (press && !m_Pressing)
            {
                m_Pressing = true;
                m_Focus.Use();
                PinchRouter.Begin(PinchSource.Controller, m_Gaze, false);
            }
            else if (!press)
            {
                EndPress();
            }

            if ((began & PadButtons.B) != 0)
                Do(ControllerAction.Back);
            if ((began & PadButtons.Plus) != 0)
                Do(ControllerAction.Menu);
            if ((began & PadButtons.Minus) != 0)
                Do(ControllerAction.Recenter);
            if ((began & PadButtons.X) != 0)
                Do(ControllerAction.Play);
            if ((began & PadButtons.Y) != 0)
                Do(ControllerAction.Extra);
            if (m_Steps.Update(Larger(stick, Directions(buttons)), Time.unscaledTime) is { } step)
                Do(step);
        }

        void EndPress()
        {
            if (!m_Pressing)
                return;
            m_Pressing = false;
            PinchRouter.End();
        }

        void Do(ControllerAction action)
        {
            var open = SettingsSummoner.IsPanelOpen;
            if (!open && PinchRouter.Handler is IControllerHandler handler && handler.TryControllerAction(action))
                return;
            var root = open ? m_Panel : null;
            switch (action)
            {
                case ControllerAction.Up:
                    m_Focus.Step(Vector2.up, root);
                    break;
                case ControllerAction.Down:
                    m_Focus.Step(Vector2.down, root);
                    break;
                case ControllerAction.Left:
                    m_Focus.Step(Vector2.left, root);
                    break;
                case ControllerAction.Right:
                    m_Focus.Step(Vector2.right, root);
                    break;
                case ControllerAction.Back when open:
                case ControllerAction.Menu when open:
                    m_Settings.Close();
                    break;
                case ControllerAction.Menu:
                    m_Settings.Open();
                    break;
                case ControllerAction.Recenter:
                    m_Gaze.OnHold.Invoke();
                    break;
            }
        }

        static Vector2 Larger(Vector2 a, Vector2 b) => b.sqrMagnitude > a.sqrMagnitude ? b : a;

        // The direction buttons as a stick pushed all the way.
        static Vector2 Directions(PadButtons buttons) => new(
            ((buttons & PadButtons.Right) != 0 ? 1f : 0f) - ((buttons & PadButtons.Left) != 0 ? 1f : 0f),
            ((buttons & PadButtons.Up) != 0 ? 1f : 0f) - ((buttons & PadButtons.Down) != 0 ? 1f : 0f));

        // Pure, for testing.
        public static PadButtons SwapAb(PadButtons buttons)
        {
            var others = buttons & ~(PadButtons.A | PadButtons.B);
            if ((buttons & PadButtons.A) != 0)
                others |= PadButtons.B;
            if ((buttons & PadButtons.B) != 0)
                others |= PadButtons.A;
            return others;
        }
    }

    // Turns a stick into steps: one as it's pushed, then more while it's held, as a held key repeats.
    // Pure, for testing.
    public class StickSteps
    {
        public const float k_Push = 0.6f;
        public const float k_LetGo = 0.4f;
        public const float k_FirstSeconds = 0.45f;
        public const float k_RepeatSeconds = 0.25f;

        ControllerAction? m_Held;
        float m_Next;

        public ControllerAction? Update(Vector2 stick, float now)
        {
            var across = Mathf.Abs(stick.x) > Mathf.Abs(stick.y);
            var pushed = across ? Mathf.Abs(stick.x) : Mathf.Abs(stick.y);
            if (pushed < (m_Held.HasValue ? k_LetGo : k_Push))
            {
                m_Held = null;
                return null;
            }
            var way = across
                ? stick.x > 0f ? ControllerAction.Right : ControllerAction.Left
                : stick.y > 0f ? ControllerAction.Up : ControllerAction.Down;
            if (way != m_Held)
            {
                m_Held = way;
                m_Next = now + k_FirstSeconds;
                return way;
            }
            if (now < m_Next)
                return null;
            m_Next = now + k_RepeatSeconds;
            return way;
        }
    }

    // Tells a button tapped from one held. Pure, for testing.
    public class HeldButton
    {
        public const float k_HoldSeconds = 0.6f;

        public enum Press
        {
            None,
            Tap,
            Hold,
        }

        float m_Since = float.NaN;
        bool m_Told;

        public Press Update(bool down, float now)
        {
            if (!down)
            {
                var tapped = !float.IsNaN(m_Since) && !m_Told;
                m_Since = float.NaN;
                m_Told = false;
                return tapped ? Press.Tap : Press.None;
            }
            if (float.IsNaN(m_Since))
                m_Since = now;
            if (m_Told || now - m_Since < k_HoldSeconds)
                return Press.None;
            m_Told = true;
            return Press.Hold;
        }
    }
}
