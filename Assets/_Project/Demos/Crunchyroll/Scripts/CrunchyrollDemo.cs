using System;

namespace CardboardXR.Demos.Crunchyroll
{
    // Crunchyroll's own site in a window (SiteDemo).
    public class CrunchyrollDemo : SiteDemo
    {
        public const string k_Home = "https://www.crunchyroll.com/";

        protected override SitePage Site => SitePage.Crunchyroll;
        protected override string Name => "Crunchyroll";
        protected override string Home => k_Home;
        protected override string SearchFor(string wanted) => SearchAddress(wanted);

        public static string SearchAddress(string wanted) => k_Home + "search?q=" + Uri.EscapeDataString(wanted);
    }
}
