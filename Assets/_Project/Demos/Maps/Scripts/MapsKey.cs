using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CardboardXR.Demos.Maps
{
    // The user's own key for Google Maps, which Google asks of every app that shows its map. It's in a file on the phone, next to the app's other
    // folders in the Files app, and never in the app itself or its source.
    public static class MapsKey
    {
        public const string k_File = "google-maps-key.txt";

        public static string FullPath => Path.Combine(Application.persistentDataPath, k_File);

        // The key in a text, or "" if there's none. It goes into a script, so it's nothing but letters, digits, - and _.
        public static string From(string text)
        {
            var key = (text ?? "").Trim(' ', '\t', '\r', '\n', '\uFEFF', '"', '\'');
            return key.Length is >= 30 and <= 80 && key.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_') ? key : "";
        }

        public static string Read()
        {
            try
            {
                return File.Exists(FullPath) ? From(File.ReadAllText(FullPath)) : "";
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Maps] Couldn't read the key: {problem.Message}");
                return "";
            }
        }

        public static bool Save(string key)
        {
            try
            {
                File.WriteAllText(FullPath, key);
                return true;
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Maps] Couldn't save the key: {problem.Message}");
                return false;
            }
        }
    }
}
