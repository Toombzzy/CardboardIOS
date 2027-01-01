using System;
using CardboardXR.Demos.Crunchyroll;

namespace CardboardXR.Demos.Disney
{
    // Disney+'s own site in a window (SiteDemo), with the user's own account.
    public class DisneyDemo : SiteDemo
    {
        public const string k_Home = "https://www.disneyplus.com/";

        protected override SitePage Site => SitePage.Disney;
        protected override string Name => "Disney+";
        protected override string Id => "disney";
        protected override string Home => k_Home;
        protected override string SearchFor(string wanted) => SearchAddress(wanted);
        protected override bool FillsItself => true;

        // Its search page is given no words by its address, so they're put behind it for page.txt, which types them there.
        public static string SearchAddress(string wanted) => k_Home + "browse/search#cr-search=" + Uri.EscapeDataString(wanted);
    }
}
