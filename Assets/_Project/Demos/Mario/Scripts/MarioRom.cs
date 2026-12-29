using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace CardboardXR.Demos.Mario
{
    // Finds the player's own copy of the game, a .z64 file. The app doesn't come with one, and must never.
    public static class MarioRom
    {
        public enum Found
        {
            None,
            // There's one, but not the game's American version as it was sold, the only one the port can read.
            Wrong,
            Right,
        }

        const string k_Us = "20b854b239203baf6c961b850a4a51a2";
        const long k_Bytes = 8 * 1024 * 1024;

        // The right one if it's in any of the folders. The port wants it in the first, so it's copied there.
        public static Found Find(params string[] folders) => Find(k_Us, k_Bytes, folders);

        // Public, for testing.
        public static Found Find(string hash, long bytes, params string[] folders)
        {
            var found = Found.None;
            foreach (var folder in folders)
            {
                foreach (var file in Files(folder))
                {
                    found = Found.Wrong;
                    if (new FileInfo(file).Length != bytes || Hash(file) != hash)
                        continue;
                    if (folder != folders[0])
                        File.Copy(file, Path.Combine(folders[0], "baserom.us.z64"), true);
                    return Found.Right;
                }
            }
            return found;
        }

        // Whether there's any .z64 file in them, right or not: opening the game says which.
        public static bool IsThere(params string[] folders)
        {
            foreach (var folder in folders)
            {
                foreach (var _ in Files(folder))
                    return true;
            }
            return false;
        }

        static IEnumerable<string> Files(string folder)
        {
            if (!Directory.Exists(folder))
                yield break;
            foreach (var file in Directory.GetFiles(folder))
            {
                if (file.EndsWith(".z64", StringComparison.OrdinalIgnoreCase))
                    yield return file;
            }
        }

        static string Hash(string file)
        {
            using var md5 = MD5.Create();
            using var stream = File.OpenRead(file);
            return BitConverter.ToString(md5.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
