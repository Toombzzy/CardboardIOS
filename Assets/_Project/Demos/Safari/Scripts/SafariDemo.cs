using System;
using CardboardXR.Demos.Crunchyroll;

namespace CardboardXR.Demos.Safari
{
    // Any site, in a window (SiteDemo): what's typed or said is opened if it's an address, and otherwise searched for. It's the phone's own web view, which Safari
    // is made of too. The Safari app itself can't be shown by another app, so its bookmarks and what it's signed in to aren't here.
    public class SafariDemo : SiteDemo
    {
        public const string k_Home = "https://www.google.com/";

        protected override SitePage Site => SitePage.Safari;
        protected override string Name => "Safari";
        protected override string Home => k_Home;
        // Beside Netflix it may stay open: it's mostly for reading.
        protected override bool IsVideo => false;
        protected override string SearchFor(string wanted) => AddressFor(wanted);

        public static string AddressFor(string wanted)
        {
            wanted = wanted.Trim();
            // Said out loud, an address has words for its dots.
            var said = wanted.Replace(" dot ", ".").Replace(" slash ", "/");
            if (!said.Contains(' ') && LooksLikeAddress(said))
                return said.Contains("://") ? said : "https://" + said;
            return k_Home + "search?q=" + Uri.EscapeDataString(wanted);
        }

        // Something before a dot, and at least two letters as the last part of the name, as in bbc.co.uk/news but not in 3.5.
        static bool LooksLikeAddress(string text)
        {
            if (!Uri.TryCreate(text.Contains("://") ? text : "https://" + text, UriKind.Absolute, out var address) || address.Scheme is not ("https" or "http"))
                return false;
            var dot = address.Host.LastIndexOf('.');
            if (dot < 1 || address.Host.Length - dot < 3)
                return false;
            foreach (var letter in address.Host[(dot + 1)..])
            {
                if (!char.IsLetter(letter))
                    return false;
            }
            return true;
        }
    }
}
