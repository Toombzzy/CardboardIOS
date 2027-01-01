using System;
using System.Runtime.InteropServices;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos.YouTube
{
    // What the web views need to draw as Unity does: the lenses, the screen and the user's settings, as
    // StereoRig and the distortion shader use them. Sent as JSON; lengths in meters, angles as tangents.
    [Serializable]
    public class YouTubeSettings
    {
        public bool stereo;
        public float width;
        public float tall;
        public float lens;
        public float spacing;
        // Of the lenses' centers above the bottom of the screen.
        public float height;
        // Outer, inner, bottom and top.
        public float[] fov;
        public float[] k;
        public float depth;
        // Half the phone view's height.
        public float zoom;
        // Brightness, contrast, color and warmth.
        public float[] grade;
        public float edgeFade;
        public float pointer;
        public float sharpness;
        // In milliseconds.
        public float prediction;
        // Whether the room is showing now, to start with it around the video too.
        public bool room;
        // Whether to be in the cinema (Theatre), and not only have a big screen.
        public bool cinema;

        // viewer is as adjusted by the user (StereoRig.Viewer).
        public static YouTubeSettings For(ViewerParams viewer, Vector2 screen, bool mono)
        {
            var lens = new LensDistortion(viewer, screen.x, screen.y);
            var fov = lens.GetFieldOfView(Eye.Left);
            return new YouTubeSettings
            {
                stereo = !mono,
                width = screen.x,
                tall = screen.y,
                lens = viewer.screenToLensDistance,
                spacing = viewer.interLensDistance,
                height = lens.LensHeight,
                fov = new[] { Mathf.Tan(fov.x), Mathf.Tan(fov.y), Mathf.Tan(fov.z), Mathf.Tan(fov.w) },
                k = (float[])viewer.distortionCoefficients.Clone(),
                depth = VisionSettings.Depth.Value / 100f,
                zoom = Mathf.Tan(VisionSettings.PhoneZoom.Value * Mathf.Deg2Rad / 2f),
                grade = new[]
                {
                    VisionSettings.Brightness.Value / 100f, VisionSettings.Contrast.Value / 100f,
                    VisionSettings.Saturation.Value / 100f, VisionSettings.Warmth.Value / 100f,
                },
                edgeFade = VisionSettings.EdgeFade.Value / 100f,
                pointer = VisionSettings.PointerSize.Value / 100f,
                sharpness = VisionSettings.Sharpness.Value / 100f,
                prediction = VisionSettings.Prediction.Value,
            };
        }
    }

    public enum VoiceState
    {
        Off,
        Listening,
        Done,
        Failed,
    }

    // Plugins/iOS/CardboardXRYouTube.mm, which says what each does. Elsewhere there's no YouTube and no voice.
    static class YouTubeNative
    {
        // The site's picture, in pixels.
        public const int k_PictureWidth = 1280;
        public const int k_PictureHeight = 742;
        // The video's, in the window.
        public const int k_VideoWidth = 1280;
        public const int k_VideoHeight = 720;

#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;
        public static void Prepare(string page, string eyes, string site, string settings) => CardboardXR_YouTubePrepare(page, eyes, site, settings);
        public static void Shutdown() => CardboardXR_YouTubeShutdown();
        // Stops everything the web views play and draw, or goes on with it.
        public static void Sleep(bool on) => CardboardXR_YouTubeSleep(on ? 1 : 0);
        public static void Watch(string video, string settings) => CardboardXR_YouTubeWatch(video, settings);
        // The video goes on over all of the view.
        public static void Cover(string settings) => CardboardXR_YouTubeCover(settings);
        public static void Close() => CardboardXR_YouTubeClose();
        public static void Seek(float share) => CardboardXR_YouTubeSeek(share);
        // Whether it plays, how far it is, how long it is and how it's laid out.
        public static void Status(float[] into) => CardboardXR_YouTubeStatus(into);
        // 0 without a new one, 1 for one lying down, and 2 for an upright one, whose width and height are the other way around.
        public static int VideoPicture(System.IntPtr pixels, int size) => CardboardXR_YouTubeVideoPicture(pixels, size);
        public static void Browse(string settings) => CardboardXR_YouTubeBrowse(settings);
        public static int State() => CardboardXR_YouTubeState();
        public static void Hand(float[] fingers, bool pinching) => CardboardXR_YouTubeHand(fingers, pinching ? 1 : 0);
        // The hand's joints from the eyes (right, up and ahead, in meters), or none of them.
        public static void Joints(float[] joints, int count, bool pinching) => CardboardXR_YouTubeJoints(joints, count, pinching ? 1 : 0);
        public static void Place(float[] place, int era, double seconds) => CardboardXR_YouTubePlace(place, era, seconds);
        public static void Screen(float[] at) => CardboardXR_YouTubeScreen(at);
        public static void Pinch() => CardboardXR_YouTubePinch();
        public static void Button(string name) => CardboardXR_YouTubeButton(name);
        public static bool WantsCamera() => CardboardXR_YouTubeWantsCamera() != 0;
        public static void Camera(int state) => CardboardXR_YouTubeCamera(state);
        // Whether what the player draws is where the head points, rather than the room around it.
        public static bool HasGaze() => CardboardXR_YouTubeHasGaze() != 0;
        public static string TakeProblem() => CardboardXR_YouTubeTakeProblem() ?? "";
        public static string TakePlaying() => CardboardXR_YouTubeTakePlaying() ?? "";
        public static string TakeNote() => CardboardXR_YouTubeTakeNote() ?? "";
        public static string TakePicked() => CardboardXR_YouTubeTakePicked() ?? "";
        public static bool TakeTyping() => CardboardXR_YouTubeTakeTyping() != 0;
        public static void SiteOpen(string address) => CardboardXR_YouTubeSiteOpen(address);
        public static void SiteTap(Vector2 at) => CardboardXR_YouTubeSiteTap(at.x, at.y);
        public static void SiteScroll(float share, bool smooth) => CardboardXR_YouTubeSiteScroll(share, smooth ? 1 : 0);
        public static void SiteBack() => CardboardXR_YouTubeSiteBack();
        // For a game controller: to the next link that way (right, down), or none if both are 0; and presses it.
        public static void SiteStep(int right, int down) => CardboardXR_YouTubeSiteStep(right, down);
        public static void SitePress() => CardboardXR_YouTubeSitePress();
        // Once after a step with nothing that way.
        public static bool TakeSiteEdge() => CardboardXR_YouTubeTakeSiteEdge() != 0;
        public static bool SitePicture(System.IntPtr pixels, int size) => CardboardXR_YouTubeSitePicture(pixels, size) != 0;
        public static void VoiceStart() => CardboardXR_VoiceStart();
        public static void VoiceStop() => CardboardXR_VoiceStop();
        public static VoiceState Voice() => (VoiceState)CardboardXR_VoiceState();
        public static string VoiceText() => CardboardXR_VoiceText() ?? "";

        [DllImport("__Internal")] static extern void CardboardXR_YouTubePrepare(string page, string eyes, string site, string settings);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeShutdown();
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSleep(int on);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeWatch(string video, string settings);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeCover(string settings);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeClose();
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSeek(float share);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeStatus([Out] float[] into);
        [DllImport("__Internal")] static extern int CardboardXR_YouTubeVideoPicture(System.IntPtr pixels, int capacity);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeBrowse(string settings);
        [DllImport("__Internal")] static extern int CardboardXR_YouTubeState();
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeHand(float[] fingers, int pinching);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeJoints(float[] joints, int count, int pinching);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubePlace(float[] place, int era, double seconds);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeScreen(float[] at);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubePinch();
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeButton(string name);
        [DllImport("__Internal")] static extern int CardboardXR_YouTubeWantsCamera();
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeCamera(int state);
        [DllImport("__Internal")] static extern int CardboardXR_YouTubeHasGaze();
        [DllImport("__Internal")] static extern string CardboardXR_YouTubeTakeProblem();
        [DllImport("__Internal")] static extern string CardboardXR_YouTubeTakePlaying();
        [DllImport("__Internal")] static extern string CardboardXR_YouTubeTakeNote();
        [DllImport("__Internal")] static extern string CardboardXR_YouTubeTakePicked();
        [DllImport("__Internal")] static extern int CardboardXR_YouTubeTakeTyping();
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSiteOpen(string address);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSiteTap(float across, float down);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSiteScroll(float share, int smooth);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSiteBack();
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSiteStep(int right, int down);
        [DllImport("__Internal")] static extern void CardboardXR_YouTubeSitePress();
        [DllImport("__Internal")] static extern int CardboardXR_YouTubeTakeSiteEdge();
        [DllImport("__Internal")] static extern int CardboardXR_YouTubeSitePicture(System.IntPtr pixels, int capacity);
        [DllImport("__Internal")] static extern void CardboardXR_VoiceStart();
        [DllImport("__Internal")] static extern void CardboardXR_VoiceStop();
        [DllImport("__Internal")] static extern int CardboardXR_VoiceState();
        [DllImport("__Internal")] static extern string CardboardXR_VoiceText();
#else
        public const bool k_Available = false;
        public static void Prepare(string page, string eyes, string site, string settings) { }
        public static void Shutdown() { }
        public static void Sleep(bool on) { }
        public static void Watch(string video, string settings) { }
        public static void Cover(string settings) { }
        public static void Close() { }
        public static void Seek(float share) { }
        public static void Status(float[] into) { }
        public static int VideoPicture(System.IntPtr pixels, int size) => 0;
        public static void Browse(string settings) { }
        public static int State() => 0;
        public static void Hand(float[] fingers, bool pinching) { }
        public static void Joints(float[] joints, int count, bool pinching) { }
        public static void Place(float[] place, int era, double seconds) { }
        public static bool HasGaze() => false;
        public static void Screen(float[] at) { }
        public static void Pinch() { }
        public static void Button(string name) { }
        public static bool WantsCamera() => false;
        public static void Camera(int state) { }
        public static string TakeProblem() => "";
        public static string TakePlaying() => "";
        public static string TakeNote() => "";
        public static string TakePicked() => "";
        public static bool TakeTyping() => false;
        public static void SiteOpen(string address) { }
        public static void SiteTap(Vector2 at) { }
        public static void SiteScroll(float share, bool smooth) { }
        public static void SiteBack() { }
        public static void SiteStep(int right, int down) { }
        public static void SitePress() { }
        public static bool TakeSiteEdge() => false;
        public static bool SitePicture(System.IntPtr pixels, int size) => false;
        public static void VoiceStart() { }
        public static void VoiceStop() { }
        public static VoiceState Voice() => VoiceState.Off;
        public static string VoiceText() => "";
#endif
    }
}
