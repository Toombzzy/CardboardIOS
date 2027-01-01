using System.Runtime.InteropServices;
using UnityEngine;

namespace CardboardXR.Demos.Maps
{
    // CardboardXRMaps.mm. Does nothing anywhere but on an iPhone.
    public static class MapsNative
    {
        // The page's view on the window, in points, and each way when Street View fills the view.
        public const float k_Width = 1120f;
        public const float k_Height = 630f;
        public const float k_StreetSize = 640f;
        // How many numbers Status gives.
        public const int k_Status = 6;

#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;
        [DllImport("__Internal")] static extern void CardboardXR_MapsPrepare(string page, string key);
        [DllImport("__Internal")] static extern void CardboardXR_MapsWarm(string page, string key);
        [DllImport("__Internal")] static extern void CardboardXR_MapsRest();
        [DllImport("__Internal")] static extern void CardboardXR_MapsShutdown();
        [DllImport("__Internal")] static extern void CardboardXR_MapsSleep(int on);
        [DllImport("__Internal")] static extern void CardboardXR_MapsAskPicture();
        [DllImport("__Internal")] static extern int CardboardXR_MapsTakePicture(System.IntPtr pixels, int capacity);
        [DllImport("__Internal")] static extern void CardboardXR_MapsPlace(float[] maps, int eyes, float[] shape, int corners, float dotX, float dotY);
        [DllImport("__Internal")] static extern void CardboardXR_MapsResize(float width, float height, int fills);
        [DllImport("__Internal")] static extern void CardboardXR_MapsDo(string what, float a, float b, float c);
        [DllImport("__Internal")] static extern void CardboardXR_MapsSearch(string wanted);
        [DllImport("__Internal")] static extern void CardboardXR_MapsStatus([Out] float[] into);
        [DllImport("__Internal")] static extern string CardboardXR_MapsTakeNote();
        [DllImport("__Internal")] static extern string CardboardXR_MapsTakeProblem();
        [DllImport("__Internal")] static extern int CardboardXR_MapsTakeBadKey();
        [DllImport("__Internal")] static extern string CardboardXR_MapsTakeTrouble();
        [DllImport("__Internal")] static extern string CardboardXR_MapsAddress();
#else
        public const bool k_Available = false;
        static void CardboardXR_MapsPrepare(string page, string key) { }
        static void CardboardXR_MapsWarm(string page, string key) { }
        static void CardboardXR_MapsRest() { }
        static void CardboardXR_MapsShutdown() { }
        static void CardboardXR_MapsSleep(int on) { }
        static void CardboardXR_MapsAskPicture() { }
        static int CardboardXR_MapsTakePicture(System.IntPtr pixels, int capacity) => 0;
        static void CardboardXR_MapsPlace(float[] maps, int eyes, float[] shape, int corners, float dotX, float dotY) { }
        static void CardboardXR_MapsResize(float width, float height, int fills) { }
        static void CardboardXR_MapsDo(string what, float a, float b, float c) { }
        static void CardboardXR_MapsSearch(string wanted) { }
        static void CardboardXR_MapsStatus(float[] into) { }
        static string CardboardXR_MapsTakeNote() => "";
        static string CardboardXR_MapsTakeProblem() => "";
        static int CardboardXR_MapsTakeBadKey() => 0;
        static string CardboardXR_MapsTakeTrouble() => "";
        static string CardboardXR_MapsAddress() => "";
#endif

        public static void Prepare(string page, string key) => CardboardXR_MapsPrepare(page, key);
        // Gets it ready to be opened, without a map (MapsWarmth).
        public static void Warm(string page, string key) => CardboardXR_MapsWarm(page, key);
        // Closed, but it may be opened again soon, and is then there at once. It ends by itself after a while, or when the phone needs the memory.
        public static void Rest() => CardboardXR_MapsRest();
        public static void Shutdown() => CardboardXR_MapsShutdown();
        // Draws nothing more, or goes on.
        public static void Sleep(bool on) => CardboardXR_MapsSleep(on ? 1 : 0);
        // A picture of the page as it is, this large, its top row first: there a moment after it's asked for.
        public const int k_PictureWidth = 640;
        public const int k_PictureHeight = 360;
        public static void AskPicture() => CardboardXR_MapsAskPicture();
        public static bool TakePicture(System.IntPtr pixels, int size) => CardboardXR_MapsTakePicture(pixels, size) != 0;
        // Nine numbers for each eye (SheetPlace), the shape that shows and the dot, on the page; no eyes hides it.
        public static void Place(float[] maps, int eyes, float[] shape, int corners, Vector2 dot) =>
            CardboardXR_MapsPlace(maps, eyes, shape, corners, dot.x, dot.y);
        // Street View's picture is square, so it's as wide as it's high.
        public static void FillView(bool on) =>
            CardboardXR_MapsResize(on ? k_StreetSize : k_Width, on ? k_StreetSize : k_Height, on ? 1 : 0);
        // By shares of the view.
        public static void Pan(Vector2 by) => CardboardXR_MapsDo("pan", by.x, by.y, 0f);
        public static void Zoom(int by) => CardboardXR_MapsDo("zoom", by, 0f, 0f);
        public static void Satellite(bool on) => CardboardXR_MapsDo("satellite", on ? 1f : 0f, 0f, 0f);
        // Street View at a place on the map, if there's one near.
        public static void Enter(Vector2 at) => CardboardXR_MapsDo("enter", at.x, at.y, 0f);
        public static void Leave() => CardboardXR_MapsDo("leave", 0f, 0f, 0f);
        // Turns Street View, in degrees from north and up. Status says when that one, by its number, is drawn.
        public static void Look(int count, float heading, float pitch) => CardboardXR_MapsDo("look", count, heading, pitch);
        // To the next place along the street in about this direction.
        public static void Walk(float heading) => CardboardXR_MapsDo("walk", heading, 0f, 0f);
        public static void Search(string wanted) => CardboardXR_MapsSearch(wanted);
        // Whether the map is there, how many times Street View has opened, the way it faced then, the last Look drawn, its zoom, and how
        // far it has got (MapsTrouble).
        public static void Status(float[] into) => CardboardXR_MapsStatus(into);
        public static string TakeNote() => CardboardXR_MapsTakeNote() ?? "";
        public static string TakeProblem() => CardboardXR_MapsTakeProblem() ?? "";
        // Whether Google refused the key, and its name for why, or "".
        public static bool TakeBadKey(out string trouble)
        {
            var bad = CardboardXR_MapsTakeBadKey() != 0;
            trouble = bad ? CardboardXR_MapsTakeTrouble() ?? "" : "";
            return bad;
        }

        // Where Google sees the page as coming from.
        public static string Address => CardboardXR_MapsAddress() ?? "";
    }
}
