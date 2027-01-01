using System.Runtime.InteropServices;
using UnityEngine;

namespace CardboardXR.Demos.Crunchyroll
{
    // One site's page (CardboardXRCrunchyroll.mm). Does nothing anywhere but on an iPhone.
    public sealed class SitePage
    {
        public static readonly SitePage Crunchyroll = new(0);
        public static readonly SitePage Netflix = new(1);
        public static readonly SitePage Spotify = new(2);
        public static readonly SitePage Safari = new(3);
        public static readonly SitePage Disney = new(4);

        readonly int m_Site;

        SitePage(int site) => m_Site = site;

        // The page's view, in points, as in the .mm.
        public const float k_Width = 1136f;
        public const float k_Height = 600f;
        // Its picture while the user browses, in pixels.
        public const int k_PictureWidth = 1424;
        public const int k_PictureHeight = 752;

#if UNITY_IOS && !UNITY_EDITOR
        public const bool k_Available = true;
        [DllImport("__Internal")] static extern void CardboardXR_WebSitePrepare(int site, string script);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteShutdown(int site);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteSleep(int site, int on);
        [DllImport("__Internal")] static extern void CardboardXR_WebSitePlace(int site, float[] maps, int eyes, float[] shape, int corners, float dotX, float dotY);
        [DllImport("__Internal")] static extern int CardboardXR_WebSiteCanBend();
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteBend(int site, float[] points, int[] rows, float dotX, float dotY);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteOver(int site, int on);
        [DllImport("__Internal")] static extern int CardboardXR_WebSitePicture(int site, System.IntPtr into, int capacity);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteDo(int site, string what, float a, float b);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteOpen(int site, string address);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteBack(int site);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteTouch(int site);
        [DllImport("__Internal")] static extern int CardboardXR_WebSiteByTouch(int site);
        [DllImport("__Internal")] static extern void CardboardXR_WebSiteStatus(int site, [Out] float[] into);
        [DllImport("__Internal")] static extern int CardboardXR_WebSiteTakeTyping(int site);
        [DllImport("__Internal")] static extern string CardboardXR_WebSiteTakeNote(int site);
        [DllImport("__Internal")] static extern string CardboardXR_WebSiteTakeProblem(int site);
        [DllImport("__Internal")] static extern string CardboardXR_WebSiteTakeTrack(int site);
#else
        public const bool k_Available = false;
        static void CardboardXR_WebSitePrepare(int site, string script) { }
        static void CardboardXR_WebSiteShutdown(int site) { }
        static void CardboardXR_WebSiteSleep(int site, int on) { }
        static void CardboardXR_WebSitePlace(int site, float[] maps, int eyes, float[] shape, int corners, float dotX, float dotY) { }
        static int CardboardXR_WebSiteCanBend() => 0;
        static void CardboardXR_WebSiteBend(int site, float[] points, int[] rows, float dotX, float dotY) { }
        static void CardboardXR_WebSiteOver(int site, int on) { }
        static int CardboardXR_WebSitePicture(int site, System.IntPtr into, int capacity) => 0;
        static void CardboardXR_WebSiteDo(int site, string what, float a, float b) { }
        static void CardboardXR_WebSiteOpen(int site, string address) { }
        static void CardboardXR_WebSiteBack(int site) { }
        static void CardboardXR_WebSiteTouch(int site) { }
        static int CardboardXR_WebSiteByTouch(int site) => 0;
        static void CardboardXR_WebSiteStatus(int site, float[] into) { }
        static int CardboardXR_WebSiteTakeTyping(int site) => 0;
        static string CardboardXR_WebSiteTakeNote(int site) => "";
        static string CardboardXR_WebSiteTakeProblem(int site) => "";
        static string CardboardXR_WebSiteTakeTrack(int site) => "";
#endif

        public void Prepare(string script) => CardboardXR_WebSitePrepare(m_Site, script);
        public void Shutdown() => CardboardXR_WebSiteShutdown(m_Site);
        // Stops what it plays, or goes on with it.
        public void Sleep(bool on) => CardboardXR_WebSiteSleep(m_Site, on ? 1 : 0);
        // Nine numbers for each eye (SheetPlace), the shape that shows and the dot, on the page; no eyes hides it.
        public void Place(float[] maps, int eyes, float[] shape, int corners, Vector2 dot) =>
            CardboardXR_WebSitePlace(m_Site, maps, eyes, shape, corners, dot.x, dot.y);
        // Whether this phone can bend the page as the lens needs (SheetMesh), and doing so.
        public static bool CanBend() => CardboardXR_WebSiteCanBend() != 0;
        public void Bend(SheetMesh mesh, Vector2 dot) => CardboardXR_WebSiteBend(m_Site, mesh.Points, mesh.Rows, dot.x, dot.y);
        // Whether the page itself lies over Unity's picture, for an episode. Otherwise it's out of sight, and gives pictures of itself.
        public void Over(bool on) => CardboardXR_WebSiteOver(m_Site, on ? 1 : 0);
        public bool Picture(System.IntPtr into, int size) => CardboardXR_WebSitePicture(m_Site, into, size) != 0;
        public void Press(Vector2 at) => CardboardXR_WebSiteDo(m_Site, "press", at.x, at.y);
        public void Scroll(float share) => CardboardXR_WebSiteDo(m_Site, "scroll", share, 0f);
        public void Play() => CardboardXR_WebSiteDo(m_Site, "play", 0f, 0f);
        public void Skip(float seconds) => CardboardXR_WebSiteDo(m_Site, "skip", seconds, 0f);
        // To a share of the video's length.
        public void Seek(float share) => CardboardXR_WebSiteDo(m_Site, "seek", share, 0f);
        public void Fill(bool on) => CardboardXR_WebSiteDo(m_Site, "fill", on ? 1f : 0f, 0f);
        public void Open(string address) => CardboardXR_WebSiteOpen(m_Site, address);
        public void Back() => CardboardXR_WebSiteBack(m_Site);
        public void Touch() => CardboardXR_WebSiteTouch(m_Site);
        public bool ByTouch() => CardboardXR_WebSiteByTouch(m_Site) != 0;
        // Whether it plays, how far it is and how long, in seconds.
        public void Status(float[] into) => CardboardXR_WebSiteStatus(m_Site, into);
        public bool TakeTyping() => CardboardXR_WebSiteTakeTyping(m_Site) != 0;
        public string TakeNote() => CardboardXR_WebSiteTakeNote(m_Site) ?? "";
        public string TakeProblem() => CardboardXR_WebSiteTakeProblem(m_Site) ?? "";
        // What it plays, if that has changed (Track).
        public string TakeTrack() => CardboardXR_WebSiteTakeTrack(m_Site) ?? "";
        // One of the page's own (Spotify's music.txt).
        public void Do(string what, float a = 0f) => CardboardXR_WebSiteDo(m_Site, what, a, 0f);
    }
}
