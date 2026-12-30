using System;
using System.IO;
using UnityEngine;

namespace CardboardXR.Demos
{
    // The one folder for the player's own game files, whatever console they're for: ROMs, in the app's folder in the
    // iPhone's Files app. There from the first launch, so files can be put in it before a game is opened. The app
    // comes with no games, and must never.
    public static class RomFolder
    {
        public const string k_Name = "ROMs";

        public static string FullPath => Path.Combine(Application.persistentDataPath, k_Name);

#if UNITY_IOS && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Make()
        {
            try
            {
                Directory.CreateDirectory(FullPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Demos] No {k_Name} folder: {e.Message}");
            }
        }
#endif
    }
}
