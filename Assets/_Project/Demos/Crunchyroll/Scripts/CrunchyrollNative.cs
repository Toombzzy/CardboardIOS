using System.Runtime.InteropServices;
using UnityEngine;

namespace CardboardXR.Demos.Crunchyroll
{
    // CardboardXRCrunchyroll.mm. Does nothing anywhere but on an iPhone.
    public static class CrunchyrollNative
    {
        // The page's view, in points, as in the .mm.
        public const float k_Width = 1136f;
        public const float k_Height = 600f;
        // Its picture while the user browses, in pixels.
        public const int k_PictureWidth = 1424;
        public const int k_PictureHeight = 752;

#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollPrepare(string script);
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollShutdown();
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollSleep(int on);
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollPlace(float[] maps, int eyes, float[] shape, int corners, float dotX, float dotY);
        [DllImport("__Internal")] static extern int CardboardXR_CrunchyrollCanBend();
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollBend(float[] points, int[] rows, float dotX, float dotY);
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollOver(int on);
        [DllImport("__Internal")] static extern int CardboardXR_CrunchyrollPicture([Out] byte[] into, int capacity);
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollDo(string what, float a, float b);
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollOpen(string address);
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollBack();
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollTouch();
        [DllImport("__Internal")] static extern int CardboardXR_CrunchyrollByTouch();
        [DllImport("__Internal")] static extern void CardboardXR_CrunchyrollStatus([Out] float[] into);
        [DllImport("__Internal")] static extern int CardboardXR_CrunchyrollTakeTyping();
        [DllImport("__Internal")] static extern string CardboardXR_CrunchyrollTakeNote();
        [DllImport("__Internal")] static extern string CardboardXR_CrunchyrollTakeProblem();
#else
        public const bool k_Available = false;
        static void CardboardXR_CrunchyrollPrepare(string script) { }
        static void CardboardXR_CrunchyrollShutdown() { }
        static void CardboardXR_CrunchyrollSleep(int on) { }
        static void CardboardXR_CrunchyrollPlace(float[] maps, int eyes, float[] shape, int corners, float dotX, float dotY) { }
        static int CardboardXR_CrunchyrollCanBend() => 0;
        static void CardboardXR_CrunchyrollBend(float[] points, int[] rows, float dotX, float dotY) { }
        static void CardboardXR_CrunchyrollOver(int on) { }
        static int CardboardXR_CrunchyrollPicture(byte[] into, int capacity) => 0;
        static void CardboardXR_CrunchyrollDo(string what, float a, float b) { }
        static void CardboardXR_CrunchyrollOpen(string address) { }
        static void CardboardXR_CrunchyrollBack() { }
        static void CardboardXR_CrunchyrollTouch() { }
        static int CardboardXR_CrunchyrollByTouch() => 0;
        static void CardboardXR_CrunchyrollStatus(float[] into) { }
        static int CardboardXR_CrunchyrollTakeTyping() => 0;
        static string CardboardXR_CrunchyrollTakeNote() => "";
        static string CardboardXR_CrunchyrollTakeProblem() => "";
#endif

        public static void Prepare(string script) => CardboardXR_CrunchyrollPrepare(script);
        public static void Shutdown() => CardboardXR_CrunchyrollShutdown();
        // Stops what it plays, or goes on with it.
        public static void Sleep(bool on) => CardboardXR_CrunchyrollSleep(on ? 1 : 0);
        // Nine numbers for each eye (SheetPlace), the shape that shows and the dot, on the page; no eyes hides it.
        public static void Place(float[] maps, int eyes, float[] shape, int corners, Vector2 dot) =>
            CardboardXR_CrunchyrollPlace(maps, eyes, shape, corners, dot.x, dot.y);
        // Whether this phone can bend the page as the lens needs (SheetMesh), and doing so.
        public static bool CanBend() => CardboardXR_CrunchyrollCanBend() != 0;
        public static void Bend(SheetMesh mesh, Vector2 dot) => CardboardXR_CrunchyrollBend(mesh.Points, mesh.Rows, dot.x, dot.y);
        // Whether the page itself lies over Unity's picture, for an episode. Otherwise it's out of sight, and gives pictures of itself.
        public static void Over(bool on) => CardboardXR_CrunchyrollOver(on ? 1 : 0);
        public static bool Picture(byte[] into) => CardboardXR_CrunchyrollPicture(into, into.Length) != 0;
        public static void Press(Vector2 at) => CardboardXR_CrunchyrollDo("press", at.x, at.y);
        public static void Scroll(float share) => CardboardXR_CrunchyrollDo("scroll", share, 0f);
        public static void Play() => CardboardXR_CrunchyrollDo("play", 0f, 0f);
        public static void Skip(float seconds) => CardboardXR_CrunchyrollDo("skip", seconds, 0f);
        public static void Fill(bool on) => CardboardXR_CrunchyrollDo("fill", on ? 1f : 0f, 0f);
        public static void Open(string address) => CardboardXR_CrunchyrollOpen(address);
        public static void Back() => CardboardXR_CrunchyrollBack();
        public static void Touch() => CardboardXR_CrunchyrollTouch();
        public static bool ByTouch() => CardboardXR_CrunchyrollByTouch() != 0;
        // Whether it plays, how far it is and how long, in seconds.
        public static void Status(float[] into) => CardboardXR_CrunchyrollStatus(into);
        public static bool TakeTyping() => CardboardXR_CrunchyrollTakeTyping() != 0;
        public static string TakeNote() => CardboardXR_CrunchyrollTakeNote() ?? "";
        public static string TakeProblem() => CardboardXR_CrunchyrollTakeProblem() ?? "";
    }
}
