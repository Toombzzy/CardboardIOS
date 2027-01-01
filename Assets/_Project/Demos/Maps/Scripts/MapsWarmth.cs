using System;
using CardboardXR.Demos;
using UnityEngine;

namespace CardboardXR.Demos.Maps
{
    // Most of the wait for a map is the phone starting a web page and fetching Google's program for it, before there's any map to load. So that begins when the app library
    // comes up, where Maps would be opened from: by the time it's picked, that's usually done. No map is made until it's opened, as Google counts those, and if it isn't
    // opened the page is let go again after a while (CardboardXRMaps.mm). Only for someone with a key, who uses Maps, and not beside a game, which needs all the phone has.
    public static class MapsWarmth
    {
        public const string k_Page = "maps-page";

        public static string Page()
        {
            var page = Resources.Load<TextAsset>(k_Page);
            return page != null ? page.text : "";
        }

#if UNITY_IOS && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Watch() => AppLibrary.Opened += Warm;

        static void Warm()
        {
            var demos = CoreServices.Instance != null ? CoreServices.Instance.Demos : null;
            for (var i = 0; demos != null && i < demos.OpenCount; i++)
                if (demos.OpenEntry(i).PlaysGames)
                    return;
            var key = MapsKey.Read();
            if (key.Length > 0)
                MapsNative.Warm(Page(), key);
        }
#endif
    }
}
