using System;
using CardboardXR.Demos.Crunchyroll;

namespace CardboardXR.Demos.Netflix
{
    // Netflix's own site in a window (SiteDemo), with the user's own account.
    public class NetflixDemo : SiteDemo
    {
        public const string k_Home = "https://www.netflix.com/";

        protected override SitePage Site => SitePage.Netflix;
        protected override string Name => "Netflix";
        protected override string Home => k_Home;
        protected override string SearchFor(string wanted) => SearchAddress(wanted);
        protected override bool FillsItself => true;

        public static string SearchAddress(string wanted) => k_Home + "search?q=" + Uri.EscapeDataString(wanted);
    }
}
