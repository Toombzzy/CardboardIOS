using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CardboardXR.Stereo
{
    public enum VisionPage
    {
        Lenses,
        Camera,
        Spatial,
        Edges,
        Picture,
        Comfort,
        Speed,
        Controls,
        Controllers,
        Room,
    }

    // One of the user's settings: its place in the menu, range and default, and its value, which is
    // saved on the phone once the user changes it. Values are in the unit shown (mm, degrees, percent).
    public class VisionSetting
    {
        const string k_KeyPrefix = "Vision.";

        public readonly VisionPage Page;
        public readonly string Id;
        public readonly string Title;
        // One line saying what it does, shown while it's looked at.
        public readonly string Hint;
        public readonly float Min;
        public readonly float Max;
        public readonly float Step;
        // The only values it takes, rising, or null for any step from Min to Max.
        public readonly float[] Choices;
        public readonly bool IsToggle;

        readonly Func<float> m_Default;
        readonly Func<float, string> m_Format;
        // The launch option that overrides the saved value until the user changes it, or null.
        readonly string m_LaunchOption;
        bool m_Loaded;
        float? m_Value;

        public VisionSetting(VisionPage page, string id, string title, string hint, float min, float max, float step,
            Func<float> byDefault, Func<float, string> format, float[] choices = null, bool isToggle = false, string launchOption = null)
        {
            Page = page;
            Id = id;
            Title = title;
            Hint = hint;
            Min = min;
            Max = max;
            Step = step;
            Choices = choices;
            IsToggle = isToggle;
            m_Default = byDefault;
            m_Format = format;
            m_LaunchOption = launchOption;
        }

        string Key => k_KeyPrefix + Id;

        public float Default => m_Default();

        // The user's value, or the default, which for the lenses is the viewer's own and may be out of
        // the range offered.
        public float Value
        {
            get
            {
                if (!m_Loaded)
                    Load();
                return m_Value ?? m_Default();
            }
            set
            {
                m_Loaded = true;
                m_Value = Snap(value);
                PlayerPrefs.SetFloat(Key, m_Value.Value);
                PlayerPrefs.Save();
                Debug.Log($"[Settings] {Title}: {Text}");
                VisionSettings.RaiseChanged(this);
            }
        }

        public bool On => Value > 0.5f;

        public string Text => m_Format(Value);

        // How far along its range the value is, for a slider.
        public float Fraction => Choices != null
            ? Choices.Length > 1 ? ChoiceIndex(Value) / (float)(Choices.Length - 1) : 0f
            : Mathf.InverseLerp(Min, Max, Value);

        public void SetFraction(float fraction) => Value = Choices != null
            ? Choices[Mathf.RoundToInt(Mathf.Clamp01(fraction) * (Choices.Length - 1))]
            : Mathf.Lerp(Min, Max, fraction);

        // One step up (1) or down (-1), stopping at the ends.
        public float Stepped(int direction) => Choices != null
            ? Choices[Mathf.Clamp(ChoiceIndex(Value) + direction, 0, Choices.Length - 1)]
            : Snap(Value + direction * Step);

        // The nearest value it can take.
        public float Snap(float value) => Choices != null
            ? Choices[ChoiceIndex(value)]
            : Mathf.Clamp(Min + Mathf.Round((value - Min) / Step) * Step, Min, Max);

        // Back to the default, forgetting the saved value.
        public void Reset()
        {
            m_Loaded = true;
            m_Value = null;
            PlayerPrefs.DeleteKey(Key);
            VisionSettings.RaiseChanged(this);
        }

        int ChoiceIndex(float value)
        {
            var nearest = 0;
            for (var i = 1; i < Choices.Length; i++)
            {
                if (Mathf.Abs(Choices[i] - value) < Mathf.Abs(Choices[nearest] - value))
                    nearest = i;
            }
            return nearest;
        }

        void Load()
        {
            m_Loaded = true;
            if (m_LaunchOption != null)
            {
                var launched = LaunchOptions.GetInt(m_LaunchOption, int.MinValue);
                if (launched != int.MinValue)
                {
                    // As given: a launch option may go past what the menu offers.
                    m_Value = launched;
                    return;
                }
            }
            if (PlayerPrefs.HasKey(Key))
                m_Value = Snap(PlayerPrefs.GetFloat(Key));
        }
    }

    // Everything the settings menu (VisionPanel) changes. Each part of the app reads its own settings
    // from here, and those that keep a copy listen to Changed. The lens and edge settings default to the
    // viewer's own numbers, from its QR code, and are forgotten when another viewer is chosen
    // (ForgetLenses), since they correct that one. Logs [Settings].
    public static class VisionSettings
    {
        static readonly List<VisionSetting> s_All = new();

        // The chosen viewer as its QR code describes it, which StereoRig sets.
        public static ViewerParams Viewer { get; set; } = ViewerParams.CardboardV1;

        // A setting has a new value.
        public static event Action<VisionSetting> Changed;

        public static IReadOnlyList<VisionSetting> All => s_All;

        // Lenses: what to change when the picture is blurred, doubled or bent.
        public static readonly VisionSetting FocalLength = Range(VisionPage.Lenses, "focalLength", "Zoom",
            "Lower it if everything looks zoomed in, raise it if too small. It's your viewer's lens distance", 25f, 70f, 0.5f,
            () => Viewer.screenToLensDistance * 1000f, Millimeters);
        public static readonly VisionSetting LensSpacing = Range(VisionPage.Lenses, "lensSpacing", "Lens spacing",
            "Distance between the lens centers. Change it if you see double", 50f, 75f, 0.5f,
            () => Viewer.interLensDistance * 1000f, Millimeters);
        public static readonly VisionSetting LensHeight = Range(VisionPage.Lenses, "lensHeight", "Picture height",
            "Moves the picture up or down to meet the lens centers", -10f, 10f, 0.5f,
            () => 0f, v => Signed(v, "0.#", " mm"));
        public static readonly VisionSetting Distortion = Percent(VisionPage.Lenses, "distortion", "Lens correction",
            "How much bending is undone. Change it if straight lines look curved", 0f, 200f, 5f, 100f);

        // Camera: how it shows the room around the user. High is what it was before there was a choice.
        public static readonly VisionSetting CameraQuality = Choice(VisionPage.Camera, "cameraQuality", "Camera quality",
            "How sharp the room looks. Ultra is the finest and makes the phone hotter; lower keeps it cooler", new[] { 0f, 1f, 2f, 3f, 4f },
            Stereo.CameraQuality.k_High, v => Stereo.CameraQuality.Names[Mathf.Clamp(Mathf.RoundToInt(v), 0, 4)]);

        // Where the camera is from the eyes, which is as much the viewer's doing as the phone's. The defaults suit a phone
        // with its camera at the left end, in a Cardboard viewer.
        public static readonly VisionSetting SideView = Percent(VisionPage.Camera, "sideView", "Real viewpoint",
            "Higher puts your hands exactly where they are and as large, but bends the room more beside them", 0f, 100f, 10f, 0f);
        public static readonly VisionSetting CameraAside = Range(VisionPage.Camera, "cameraAside", "Camera to the left",
            "How far left of your nose the camera is. Change it if your hands look off to one side", -100f, 100f, 2f,
            () => 62f, v => Signed(v, "0", " mm"));
        public static readonly VisionSetting CameraAbove = Range(VisionPage.Camera, "cameraAbove", "Camera above",
            "How far above your eyes the camera is. Change it if your hands look too high or low", -60f, 60f, 2f,
            () => 20f, v => Signed(v, "0", " mm"));
        public static readonly VisionSetting CameraAhead = Range(VisionPage.Camera, "cameraAhead", "Camera in front",
            "How far in front of your eyes the camera is. Raise it if your hands look too close", 0f, 150f, 2f,
            () => 66f, v => Number(v, "0") + " mm");

        // The eyes' midpoint from the AR camera, in meters: right, up and forward.
        public static Vector3 CameraToEyes => new Vector3(CameraAside.Value, -CameraAbove.Value, -CameraAhead.Value) / 1000f;

        // Edges: how much there is to see around the middle.
        public static readonly VisionSetting LiveView = Percent(VisionPage.Camera, "liveView", "Live picture size",
            "How far the camera's live picture reaches. 100% is true to life; more stretches its edges", 100f, 150f, 5f, 100f);
        public static readonly VisionSetting OuterEdge = Edge("outerEdge", "Outer view", "How far each eye sees out to the side", 0);
        public static readonly VisionSetting InnerEdge = Edge("innerEdge", "Inner view", "How far each eye sees toward the nose", 1);
        public static readonly VisionSetting TopEdge = Edge("topEdge", "Upper view", "How far you see upward", 3);
        public static readonly VisionSetting BottomEdge = Edge("bottomEdge", "Lower view", "How far you see downward", 2);
        public static readonly VisionSetting EdgeFade = Percent(VisionPage.Edges, "edgeFade", "Edge fade",
            "Darkens the edges softly, which can ease motion sickness. Viewer view only", 0f, 100f, 10f, 0f);
        public static readonly VisionSetting FillEdges = Toggle(VisionPage.Edges, "fillEdges", "Fill in the room",
            "Shows what the camera saw earlier around its live picture. Off, everything you see is live", false);
        public static readonly VisionSetting VideoSize = Percent(VisionPage.Edges, "videoSize", "Full screen size",
            "How large videos and windows are full screen, and videos all around you", 60f, 150f, 5f, 100f);

        // Picture. The first four are drawn with the lens correction, so the phone view doesn't have them.
        public static readonly VisionSetting Brightness = Percent(VisionPage.Picture, "brightness", "Brightness",
            "Lightens or darkens the picture. Viewer view only", 50f, 150f, 5f, 100f);
        public static readonly VisionSetting Contrast = Percent(VisionPage.Picture, "contrast", "Contrast",
            "The difference between light and dark. Viewer view only", 50f, 150f, 5f, 100f);
        public static readonly VisionSetting Saturation = Percent(VisionPage.Picture, "saturation", "Color",
            "How strong colors are, down to black and white. Viewer view only", 0f, 200f, 10f, 100f);
        public static readonly VisionSetting Warmth = Range(VisionPage.Picture, "warmth", "Warmth",
            "Warmer is more orange, cooler more blue. Viewer view only", -100f, 100f, 10f, () => 0f, v => Signed(v, "0", ""));
        // 60% is 10 ms, in which lamps on 50 Hz mains, which flicker at 100, give each image as much light as the last.
        public static readonly VisionSetting MotionBlur = Percent(VisionPage.Camera, "motionBlur", "Motion blur",
            "How much the camera's view smears as you move. Lower is sharper. By lamp light it's never so low that they flicker", 10f, 100f, 10f, 60f);
        public static readonly VisionSetting ScreenLight = Percent(VisionPage.Picture, "screenLight", "Screen light",
            "The phone's own brightness while the app is open. Lower keeps it cooler", 10f, 100f, 10f, 90f, "brightness");

        // Comfort.
        public static readonly VisionSetting Depth = Percent(VisionPage.Comfort, "depth", "3D depth",
            "How deep 3D looks, in VR and the camera's view", 0f, 150f, 10f, 100f);
        public static readonly VisionSetting RealDepth = Toggle(VisionPage.Spatial, "realDepth", "Real room depth",
            "The camera's view in true 3D, on iPhones with LiDAR. Turn off if edges ripple", true);
        // Spatial: how virtual things and the real room meet. Each does and costs nothing while it's off.
        public static readonly VisionSetting HandsOverWindows = Toggle(VisionPage.Spatial, "handsOverWindows", "Hands over windows",
            "Your real hand shows in front of a window it's in front of. Turn off if its outline flickers", true);
        public static readonly VisionSetting RealInFront = Toggle(VisionPage.Spatial, "realInFront", "Real in front",
            "Your hands and furniture cover the virtual things behind them, such as cubes", true);
        public static readonly VisionSetting HandPush = Toggle(VisionPage.Spatial, "handPush", "Push with your hand",
            "A quick hand bats virtual things away. Reaching slowly never does", true);
        public static readonly VisionSetting ThingShadows = Toggle(VisionPage.Spatial, "thingShadows", "Shadows under things",
            "A soft shadow right under virtual things, which shows how high they are", true);
        public static readonly VisionSetting TidyRoom = Toggle(VisionPage.Spatial, "tidyRoom", "Tidy room shape",
            "Rebuilds your scanned room with whole, flat walls and solid furniture, for things to stand on. Lining up still uses the scan", true);
        public static readonly VisionSetting MenuSize = Percent(VisionPage.Comfort, "menuSize", "Menu size",
            "The size of menus and their text", 100f, 220f, 10f, 160f, "uiScale");
        public static readonly VisionSetting PointerSize = Percent(VisionPage.Comfort, "pointerSize", "Pointer size",
            "The size of the dot you aim with", 50f, 300f, 25f, 100f);
        public static readonly VisionSetting RoomDistance = Range(VisionPage.Comfort, "roomDistance", "Room distance",
            "How far away the camera's flat picture sits, without Real room depth", 0.5f, 5f, 0.25f, () => 2f, v => Number(v, "0.##") + " m");
        public static readonly VisionSetting PhoneZoom = Range(VisionPage.Comfort, "phoneZoom", "Phone view width",
            "How wide a view the phone shows without a viewer", 40f, 100f, 5f, () => 60f, Degrees);

        public static readonly VisionSetting GameSize = Range(VisionPage.Comfort, "gameSize", "Game screen",
            "How far around you games reach full screen. Lower it to see their corners more easily", 70f, 120f, 5f, () => 110f, Degrees);

        public static readonly VisionSetting GameSharpness = Choice(VisionPage.Comfort, "gameSharpness", "3DS sharpness",
            "How much finer 3DS games are drawn than on the console. It's lowered by itself if one stutters. From the next time a game opens", new[] { 1f, 2f, 3f, 4f },
            2f, v => Mathf.RoundToInt(v) + "x");

        public static readonly VisionSetting WindowShadows = Toggle(VisionPage.Picture, "windowShadows", "Window shadows",
            "A soft dark line right under each large window", true);
        public static readonly VisionSetting WindowOpacity = Percent(VisionPage.Picture, "windowOpacity", "Window opacity",
            "How solid windows and menus are. Lower shows more of what's behind them", 30f, 100f, 5f, 80f);

        // Speed: what costs heat and battery.
        public static readonly VisionSetting Sharpness = Percent(VisionPage.Speed, "sharpness", "Sharpness",
            "The picture's detail, the camera's too. Lower it if the phone gets hot or the picture stutters", 50f, 150f, 10f, 140f, "renderScale");
        public static readonly VisionSetting Crispness = Percent(VisionPage.Speed, "crispness", "Crispness",
            "Brings out fine detail, in the camera's view the most. Viewer view only", 0f, 100f, 10f, 60f);
        public static readonly VisionSetting Smoothing = Choice(VisionPage.Speed, "smoothing", "Smooth edges",
            "Softens jagged edges. Higher makes the phone hotter", new[] { 1f, 2f, 4f, 8f }, 2f,
            v => v < 1.5f ? "Off" : Number(v, "0") + "x", "msaa");
        public static readonly VisionSetting HandRate = Choice(VisionPage.Speed, "handRate", "Hand tracking",
            "How often your hand is looked for. Lower keeps the phone cooler", new[] { 0f, 10f, 15f, 20f, 30f }, 0f,
            v => v < 0.5f ? "Fastest" : Number(v, "0") + "/s", "handHz");
        public static readonly VisionSetting Prediction = Range(VisionPage.Speed, "prediction", "Head prediction",
            "Raise it if the view trails your head, lower it if it overshoots", 0f, 100f, 5f, () => 30f,
            v => Number(v, "0") + " ms", "predictionMs");

        public static readonly VisionSetting SecondHandModel = Toggle(VisionPage.Speed, "secondHandModel", "Second hand model",
            "Apple's hand model helps follow your hand. Off keeps the phone cooler", true);
        public static readonly VisionSetting PinchCamera = Choice(VisionPage.Speed, "pinchCamera", "Pinch camera",
            "Images a second to look for pinches in when the room isn't being followed. Lower keeps the phone cooler", new[] { 15f, 30f }, 30f,
            v => Number(v, "0") + "/s");

        public static readonly VisionSetting FlatVideo = Toggle(VisionPage.Speed, "flatVideo", "Flat site video",
            "Keeps Crunchyroll, Netflix and Disney+ videos flat on their window. Turn off if one stays black or stutters", true);

        // Controls, with a row below them showing whether the hand and its pinches are seen (VisionPanel).
        public static readonly VisionSetting PinchSensitivity = Choice(VisionPage.Controls, "pinchSensitivity", "Pinch sensitivity",
            "Raise it if pinches are missed, lower it if things click by themselves", new[] { 0f, 1f, 2f }, 1f,
            v => v < 0.5f ? "Low" : v < 1.5f ? "Normal" : "High");
        public static readonly VisionSetting HandHint = Toggle(VisionPage.Controls, "handHint", "Raise hand reminder",
            "Says so when the camera can't see a hand to pinch with", true);
        public static readonly VisionSetting HoldTime = Range(VisionPage.Comfort, "holdTime", "Hold to recenter",
            "How long to hold a screen tap before the view recenters", 0.5f, 3f, 0.25f, () => 1f, v => Number(v, "0.##") + " s");

        public static readonly VisionSetting HandWait = Range(VisionPage.Controls, "handWait", "Hand wait",
            "How long your hand is ignored when room tracking or a room scan starts, to find surfaces sooner", 0f, 6f, 0.5f, () => 0f,
            v => v < 0.25f ? "None" : Number(v, "0.#") + " s");

        public static readonly VisionSetting HandJoints = Toggle(VisionPage.Controls, "handJoints", "Show hand joints",
            "Draws your tracked hand's joints and bones", true);
        public static readonly VisionSetting VolumeByThumb = Toggle(VisionPage.Controls, "volumeByThumb", "Thumbs up volume",
            "Hold a thumbs up, then turn it: upright is full volume, a quarter turn left is silent", true);
        public static readonly VisionSetting PhotoGestures = Toggle(VisionPage.Controls, "photoGestures", "Photo gestures",
            "Two C hands facing each other take a photo, two L hands a screenshot", true);

        // Room, with how steady the view has been below them (VisionPanel).
        public static readonly VisionSetting SteadyStill = Toggle(VisionPage.Room, "steadyStill", "Steady when still",
            "Holds the view while your head is still. Moving always shows in full", true);
        public static readonly VisionSetting WallWarning = Choice(VisionPage.Spatial, "wallWarning", "Wall warning",
            "In VR, shows real surfaces when you get this close to them", new[] { 0f, 50f, 75f, 100f, 150f, 200f }, 0f,
            v => v < 0.5f ? "Off" : Number(v / 100f, "0.##") + " m", "boundaryCm");

        public static readonly VisionSetting HideBehind = Toggle(VisionPage.Spatial, "hideBehind", "Hide behind furniture",
            "In a room you've scanned, passthrough hides things that are behind your walls and furniture", false);

        public static readonly VisionSetting RoomInLobby = Toggle(VisionPage.Room, "roomInLobby", "My room as lobby",
            "Once your scanned room is recognized, the lobby is your own room, with passthrough off", true);

        public static readonly VisionSetting NightLight = Toggle(VisionPage.Room, "nightLight", "Night light",
            "The phone's own light comes on in a dark room, so your hands and the room are seen", false);

        // Controllers, with what's connected below them (VisionPanel).
        public static readonly VisionSetting UseController = Toggle(VisionPage.Controllers, "useController", "Use controller",
            "Moves between buttons and presses them with a Bluetooth controller", true);
        public static readonly VisionSetting SwapAb = Toggle(VisionPage.Controllers, "swapAb", "Swap A and B",
            "Turn on if B presses things and A goes back", false);

        public static string PageTitle(VisionPage page) => page.ToString();

        // The page's icon, by name (see M3Icons).
        public static string PageIcon(VisionPage page) => page switch
        {
            VisionPage.Lenses => "lens",
            VisionPage.Camera => "photo_camera",
            VisionPage.Spatial => "layers",
            VisionPage.Controllers => "sports_esports",
            VisionPage.Room => "view_in_ar",
            VisionPage.Edges => "vrpano",
            VisionPage.Picture => "contrast",
            VisionPage.Comfort => "self_improvement",
            VisionPage.Speed => "speed",
            _ => "front_hand",
        };

        public static List<VisionSetting> OnPage(VisionPage page) => s_All.FindAll(setting => setting.Page == page);

        // Whether a setting changes how the picture meets the lenses, so the eyes have to be made again.
        public static bool IsLens(VisionSetting setting) =>
            setting.Page == VisionPage.Lenses ||
            setting.Page == VisionPage.Edges && setting != EdgeFade && setting != FillEdges && setting != VideoSize;

        public static void ResetPage(VisionPage page)
        {
            foreach (var setting in OnPage(page))
                setting.Reset();
            PlayerPrefs.Save();
            Debug.Log($"[Settings] Reset {PageTitle(page)}");
        }

        public static void ResetAll()
        {
            foreach (var setting in s_All)
                setting.Reset();
            PlayerPrefs.Save();
            Debug.Log("[Settings] Reset everything");
        }

        // Another viewer was chosen: its own lens numbers apply, not corrections to the last one's.
        public static void ForgetLenses()
        {
            foreach (var setting in s_All)
            {
                if (IsLens(setting))
                    setting.Reset();
            }
            PlayerPrefs.Save();
        }

        internal static void RaiseChanged(VisionSetting setting) => Changed?.Invoke(setting);

        // The viewer with the user's lens and edge settings, on a screen of this height in meters.
        public static ViewerParams Adjusted(ViewerParams viewer, float screenHeight)
        {
            Viewer = viewer;
            return Adjust(viewer, screenHeight, FocalLength.Value / 1000f, LensSpacing.Value / 1000f, LensHeight.Value / 1000f,
                Distortion.Value / 100f, new[] { OuterEdge.Value, InnerEdge.Value, BottomEdge.Value, TopEdge.Value });
        }

        // A copy of the viewer with these lens numbers, in meters and degrees. raise moves the picture
        // up the screen. Pure, for testing.
        public static ViewerParams Adjust(ViewerParams viewer, float screenHeight, float screenToLens, float lensSpacing, float raise,
            float distortion, float[] fieldOfView)
        {
            var alignment = viewer.verticalAlignment;
            var tray = viewer.trayToLensDistance;
            if (alignment == ViewerParams.VerticalAlignment.Top)
            {
                tray -= raise;
            }
            else if (alignment == ViewerParams.VerticalAlignment.Bottom)
            {
                tray += raise;
            }
            else if (raise != 0f)
            {
                // A centered viewer has no tray to measure from: the same place, from the bottom.
                alignment = ViewerParams.VerticalAlignment.Bottom;
                tray = screenHeight / 2f + LensDistortion.k_DefaultBorderSizeMeters + raise;
            }
            return new ViewerParams
            {
                vendor = viewer.vendor,
                model = viewer.model,
                screenToLensDistance = screenToLens,
                interLensDistance = lensSpacing,
                leftEyeFieldOfViewAngles = (float[])fieldOfView.Clone(),
                verticalAlignment = alignment,
                trayToLensDistance = tray,
                distortionCoefficients = Array.ConvertAll(viewer.distortionCoefficients, k => k * distortion),
                primaryButton = viewer.primaryButton,
            };
        }

        static VisionSetting Add(VisionSetting setting)
        {
            s_All.Add(setting);
            return setting;
        }

        static VisionSetting Range(VisionPage page, string id, string title, string hint, float min, float max, float step,
            Func<float> byDefault, Func<float, string> format, string launchOption = null) =>
            Add(new VisionSetting(page, id, title, hint, min, max, step, byDefault, format, launchOption: launchOption));

        static VisionSetting Percent(VisionPage page, string id, string title, string hint, float min, float max, float step,
            float byDefault, string launchOption = null) =>
            Range(page, id, title, hint, min, max, step, () => byDefault, v => Number(v, "0") + "%", launchOption);

        // Viewers say how much of the view is worth drawing, and the first Cardboard's 40 degrees, which many copies give too, is
        // less than a big phone can show. So at least this much is, as far as the screen reaches (LensDistortion).
        const float k_LeastEdge = 60f;

        // index is the angle's place in ViewerParams.leftEyeFieldOfViewAngles.
        static VisionSetting Edge(string id, string title, string hint, int index) =>
            Range(VisionPage.Edges, id, title, hint, 20f, 70f, 2f, () => Mathf.Max(k_LeastEdge, Viewer.leftEyeFieldOfViewAngles[index]), Degrees);

        static VisionSetting Choice(VisionPage page, string id, string title, string hint, float[] choices, float byDefault,
            Func<float, string> format, string launchOption = null) =>
            Add(new VisionSetting(page, id, title, hint, choices[0], choices[^1], 1f, () => byDefault, format, choices, launchOption: launchOption));

        static VisionSetting Toggle(VisionPage page, string id, string title, string hint, bool byDefault) =>
            Add(new VisionSetting(page, id, title, hint, 0f, 1f, 1f, () => byDefault ? 1f : 0f, v => v > 0.5f ? "On" : "Off", isToggle: true));

        static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        static string Millimeters(float value) => Number(value, "0.#") + " mm";

        static string Degrees(float value) => Number(value, "0") + "°";

        static string Signed(float value, string format, string unit) => (value > 0f ? "+" : "") + Number(value, format) + unit;
    }
}
