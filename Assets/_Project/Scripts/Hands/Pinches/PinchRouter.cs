using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Hands
{
    // Where the hand's pinches come from: hand tracking in 6DoF, which knows where the hand is, or the
    // 3DoF pinch sensor, which only sees that a pinch happened. Or a game controller's button, which
    // presses what's looked at just as a pinch does (ControllerInput).
    public enum PinchSource
    {
        Hand,
        Camera,
        Controller,
    }

    // What a pinch did (PinchRouter.Order).
    public enum PinchRoute
    {
        Settings,
        Button,
        Demo,
        Grab,
        Click,
        Ignored,
    }

    // Takes pinches that would otherwise click, such as painting in the air (PinchRouter.Handler).
    public interface IPinchHandler
    {
        // A pinch began with the gaze on gazeTarget (or nothing): true to take it, false to let it go on.
        // Only a Hand pinch has a hand position, so a handler that needs one declines it.
        bool TryBeginPinch(GameObject gazeTarget, PinchSource source);

        // The pinch it took ended: the fingers opened or the hand was lost.
        void EndPinch();

        // Whether it's asked while the settings panel is open too, about what isn't on a menu, as drawing in the air beside it.
        bool WorksBesideMenus => false;
    }

    // A list that a pinching hand pulls along (MenuScroll).
    public interface IPinchScroll
    {
        // The hand pinches on it: true if there's anything to scroll, and it follows the hand from now on.
        bool BeginPull();

        // The pinch is over, or its hand was lost: whether the hand pulled it, or was about to, rather than only pinching.
        bool EndPull(bool lost);
    }

    // Every pinch in every scene, from either source, goes through here in one order:
    //   1. the palm's settings gear, while it shows, opens the settings panel, or does nothing if it came too soon;
    //   2. a button under the gaze is clicked, so panels work in every demo whatever it does with
    //      pinches (Orb Rush takes all of them during a round, and was swallowing the panel's);
    //   3. the scene's demo (Handler) is asked, unless the settings panel is open and it doesn't work beside that;
    //   4. something the hand's ray is on is picked up (6DoF);
    //   5. otherwise the gaze clicks what it's on, except a placed object in 6DoF, which only the
    //      hand takes, so looking at a cube and pinching elsewhere doesn't remove it by surprise.
    // A pinch that would click (or open settings) within k_ClickLockoutSeconds of the last click does
    // nothing: both sources sometimes see one pinch as two, opening and closing again 0.1-0.3 s apart,
    // which clicked a button two or three times (cycling the video format through three settings).
    // In a list that scrolls, a hand's pinch only clicks as it ends, and only if it hasn't pulled the list along.
    // Demo pinches and grabs aren't locked out. For a moment after the settings panel opened or closed no pinch does anything (Quiet). Only one source runs at a time (PinchInput hands the
    // camera over between modes). Logs [Pinch].
    public static class PinchRouter
    {
        public const float k_ClickLockoutSeconds = 0.35f;

        static IPinchHandler s_Claimed;
        static IPinchScroll s_Scroll;
        static GazePointer s_Gaze;
        static GazePointer.HeldClick s_Held;
        static float s_LastClick = float.NegativeInfinity;
        static float s_QuietUntil = float.NegativeInfinity;

        // When the last pinch closed, whatever it did, for showing the user that it was seen.
        public static float LastPinch { get; private set; } = float.NegativeInfinity;

        // The current scene's taker of pinches, or null. Demos set it on entering and DemoManager
        // clears it on leaving.
        public static IPinchHandler Handler { get; set; }

        // Whether the pinch that's just ending does because its hand was lost. If that was moving, it wasn't pressing anything.
        public static bool WasLost { get; private set; }

        // Whether End has to be told of this pinch's end: something follows it.
        public static bool IsFollowed => s_Claimed != null || s_Scroll != null;

        // From now on for so many seconds a hand's pinches do nothing. A controller's button still does.
        public static void Quiet(float seconds) => s_QuietUntil = Time.unscaledTime + seconds;

        // The order, pure, for testing. demoTakes is asked only once it's the demo's turn. lockedOut:
        // a click was too recent, so what would click does nothing.
        public static PinchRoute Order(bool settingsButton, bool settingsOpen, bool onButton, System.Func<bool> demoTakes,
            bool canGrab, bool onHandOnlyObject, bool lockedOut = false)
        {
            if (settingsButton && !lockedOut)
                return PinchRoute.Settings;
            if (onButton)
                return lockedOut ? PinchRoute.Ignored : PinchRoute.Button;
            if (!settingsOpen && demoTakes != null && demoTakes())
                return PinchRoute.Demo;
            if (canGrab)
                return PinchRoute.Grab;
            if (onHandOnlyObject || lockedOut)
                return PinchRoute.Ignored;
            return PinchRoute.Click;
        }

        // A pinch closed. canGrab: whether the hand's interactor is on something it can pick up, which
        // the caller then does when this returns Grab.
        public static PinchRoute Begin(PinchSource source, GazePointer gaze, bool canGrab)
        {
            End(lost: true, press: false);
            // A button just looked away from still counts: pinching nudges the head, and is seen a moment late.
            var target = gaze.PinchTarget;
            var handler = Handler;
            var now = Time.unscaledTime;
            // A button is never one press seen as two, and has nothing to do with a palm in view.
            var controller = source == PinchSource.Controller;
            if (!controller)
                LastPinch = now;
            var lockedOut = !controller && now - s_LastClick < k_ClickLockoutSeconds;
            if (!controller && now < s_QuietUntil)
            {
                Debug.Log($"[Pinch] {source} pinch just after the menu opened or closed: ignored");
                return PinchRoute.Ignored;
            }
            var onPalm = !controller && SettingsSummoner.IsButtonShown;
            if (onPalm && !SettingsSummoner.TakePinch(lockedOut))
                return PinchRoute.Ignored;
            var menuInTheWay = SettingsSummoner.IsPanelOpen && (handler == null || !handler.WorksBesideMenus);
            var route = Order(onPalm, menuInTheWay, IsButton(target),
                handler != null ? () => handler.TryBeginPinch(target, source) : null,
                canGrab, source == PinchSource.Hand && target != null && target.GetComponentInParent<PlacedObject>() != null, lockedOut);
            var name = target != null ? target.name : "nothing";
            // Not a click until it ends: if the fingers seem to open for a moment, the next pinch goes on pulling.
            if (route is PinchRoute.Button or PinchRoute.Click && source == PinchSource.Hand && target != null && target.GetComponentInParent<IPinchScroll>() is { } scroll &&
                scroll.BeginPull())
            {
                (s_Scroll, s_Gaze, s_Held) = (scroll, gaze, gaze.HoldClick());
                return route;
            }
            if (route is PinchRoute.Settings or PinchRoute.Button or PinchRoute.Click)
                s_LastClick = now;
            switch (route)
            {
                case PinchRoute.Button:
                case PinchRoute.Click:
                    Debug.Log($"[Pinch] {source} pinch: clicking {name}");
                    gaze.ClickPinchTarget();
                    break;
                case PinchRoute.Demo:
                    s_Claimed = handler;
                    break;
                case PinchRoute.Ignored when lockedOut:
                    Debug.Log($"[Pinch] {source} pinch {(now - s_LastClick) * 1000f:F0} ms after the last click: taken as the same pinch, ignored");
                    break;
                case PinchRoute.Ignored:
                    Debug.Log($"[Pinch] {source} pinch with the gaze on {name} but the hand's ray elsewhere; " +
                              "placed objects are taken by hand, so this did nothing");
                    break;
            }
            return route;
        }

        // The pinch opened, or its hand was lost: ends a demo's claim on it. press: whether what a list held back may still be clicked.
        public static void End(bool lost = false, bool press = true)
        {
            WasLost = lost;
            var scroll = s_Scroll;
            s_Scroll = null;
            if (scroll != null && !scroll.EndPull(lost) && press && s_Gaze != null)
            {
                s_LastClick = Time.unscaledTime;
                s_Gaze.Click(s_Held);
            }
            s_Held = default;
            var claimed = s_Claimed;
            s_Claimed = null;
            claimed?.EndPinch();
        }

        // Clears the scene's handler, ending any pinch it holds: on leaving a scene.
        public static void Clear()
        {
            End(lost: true, press: false);
            Handler = null;
        }

        // A button or other control, which a pinch always clicks.
        public static bool IsButton(GameObject target) =>
            target != null && target.GetComponentInParent<Selectable>() != null;
    }
}
