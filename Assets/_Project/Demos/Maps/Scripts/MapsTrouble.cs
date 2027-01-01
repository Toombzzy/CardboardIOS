namespace CardboardXR.Demos.Maps
{
    // What to tell the user when the map doesn't come. Google only writes why in its page's console, as a name such as BillingNotEnabledMapError, and an empty
    // window said nothing at all. Pure, for testing.
    public static class MapsTrouble
    {
        // How long to wait, in seconds, before trying again. Nothing at all from Google after the first is a connection that hangs, and a fresh one often doesn't; each
        // try waits longer, for one that's only slow. Once its program is in, starting over would throw that away, so it gets long.
        const float k_PatienceSeconds = 12f;
        const float k_LongPatienceSeconds = 45f;
        public static float Patience(int tries, int step) => step >= k_Program ? k_LongPatienceSeconds : k_PatienceSeconds * (tries + 1);

        // How far the page has got (MapsNative.Status).
        public const int k_Page = 1;
        public const int k_Program = 2;
        public const int k_Tiles = 3;

        // What the window says meanwhile.
        public static string Progress(int step) => step switch
        {
            0 => "Google Maps is opening…",
            k_Page => "Getting Google Maps from the internet…",
            _ => "Drawing the map…",
        };

        // How often it's tried again by itself.
        public const int k_Tries = 2;

        public const string k_Slow = "Google Maps isn't answering. Check the phone's internet, then press Try again.";

        // name: Google's own for what's wrong. address: the page's, as Google sees it.
        public static string Explain(string name, string address) => (name ?? "") switch
        {
            "RefererNotAllowedMapError" => $"Your Google key is limited to other websites.\nIn Google's console allow {address}/* or take the limit off.",
            "ApiNotActivatedMapError" or "ApiTargetBlockedMapError" => "Your Google key can't show maps yet.\nIn Google's console turn on the Maps JavaScript API for it.",
            "BillingNotEnabledMapError" => "Google wants a billing account before it shows maps.\nAdd one in Google's console, under Billing.",
            "ExpiredKeyMapError" => "Your Google key has expired.\nMake a new one, copy it, then press Paste key.",
            "DeletedApiProjectMapError" or "ProjectDeniedMapError" => "Google has closed the project your key belongs to.\nMake a new key, copy it, then press Paste key.",
            "OverQuotaMapError" => "Your Google key has used up today's maps.\nIt works again tomorrow, or raise its limit in Google's console.",
            "InvalidKeyMapError" or "MissingKeyMapError" or "" => "Google didn't accept the key.\nCopy it again from Google's console, then press Paste key.",
            _ => $"Google didn't accept the key: {name}.\nCheck it in Google's console, or press Paste key for another.",
        };
    }
}
