using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // A screen's place in the saved room, in the room's own axes (AR's session space), with its size if it has one.
    [Serializable]
    public class RoomScreen
    {
        public string name;
        public Vector3 position;
        public Quaternion rotation;
        public float size;
    }

    // The saved room, as files: what AR knows the room by, and where the screens were left in it. A scan shows the
    // inside of someone's home, so it's kept in a hidden folder of the app's, not in Documents, which the
    // Files app shows, and left out of backups (SavedRoom). There's one room.
    //   The room's files have its ID in their names, and room.json, which says which ID counts, is written last. So a
    // save that's cut short leaves the old room as it was.
    public sealed class RoomStore
    {
        [Serializable]
        public class Info
        {
            public string id;
            // When it was scanned, in universal time, as ticks.
            public long savedAt;
            public bool hasMesh;
            public List<RoomScreen> screens = new();
        }

        const string k_InfoName = "room.json";
        const string k_MapEnd = ".map";
        const string k_MeshEnd = ".mesh";

        readonly string m_Folder;
        readonly object m_Lock = new();
        Info m_Info;

        public RoomStore(string folder)
        {
            m_Folder = folder;
            try
            {
                var path = Path.Combine(folder, k_InfoName);
                if (File.Exists(path))
                    m_Info = JsonUtility.FromJson<Info>(File.ReadAllText(path));
                if (m_Info != null && (string.IsNullOrEmpty(m_Info.id) || !File.Exists(PathOf(k_MapEnd))))
                    m_Info = null;
            }
            catch (Exception e)
            {
                m_Info = null;
                Debug.LogWarning($"[Room] Couldn't read the saved room: {e.Message}");
            }
        }

        // Library/Application Support beside the app's Documents on iOS; elsewhere, in the app's own data.
        public static string FolderFor(string documents, bool ios) => ios
            ? Path.Combine(Path.GetDirectoryName(documents) ?? documents, "Library", "Application Support", "Room")
            : Path.Combine(documents, "Room");

        public string Folder => m_Folder;
        public bool HasRoom => m_Info != null;
        public string Id => m_Info?.id;
        // The room's ID if its shape was saved too, which takes LiDAR.
        public string MeshId => m_Info is { hasMesh: true } info ? info.id : null;
        public DateTime SavedAt => m_Info != null ? new DateTime(m_Info.savedAt, DateTimeKind.Utc) : default;

        string PathOf(string end) => Path.Combine(m_Folder, m_Info.id + end);

        public byte[] ReadMap()
        {
            lock (m_Lock)
                return HasRoom ? File.ReadAllBytes(PathOf(k_MapEnd)) : null;
        }

        public byte[] ReadMesh()
        {
            lock (m_Lock)
                return MeshId != null && File.Exists(PathOf(k_MeshEnd)) ? File.ReadAllBytes(PathOf(k_MeshEnd)) : null;
        }

        // Replaces the room. mesh is null without a shape. keepScreens: it's the same room in the same axes, so the screens' places still hold. Off the
        // main thread, since a map is tens of megabytes.
        public void Save(string id, byte[] map, byte[] mesh, bool keepScreens)
        {
            lock (m_Lock)
            {
                Directory.CreateDirectory(m_Folder);
                var info = new Info { id = id, savedAt = DateTime.UtcNow.Ticks, hasMesh = mesh != null };
                if (keepScreens && m_Info != null)
                    info.screens = m_Info.screens;
                File.WriteAllBytes(Path.Combine(m_Folder, id + k_MapEnd), map);
                if (mesh != null)
                    File.WriteAllBytes(Path.Combine(m_Folder, id + k_MeshEnd), mesh);
                WriteInfo(info);
                m_Info = info;
                RemoveFiles(except: id);
            }
        }

        public void Delete()
        {
            lock (m_Lock)
            {
                m_Info = null;
                var path = Path.Combine(m_Folder, k_InfoName);
                if (File.Exists(path))
                    File.Delete(path);
                RemoveFiles(except: null);
            }
        }

        public bool TryGetScreen(string name, out RoomScreen screen)
        {
            screen = m_Info?.screens.Find(s => s.name == name);
            return screen != null;
        }

        public void SetScreen(RoomScreen screen)
        {
            lock (m_Lock)
            {
                if (m_Info == null)
                    return;
                m_Info.screens.RemoveAll(s => s.name == screen.name);
                m_Info.screens.Add(screen);
                WriteInfo(m_Info);
            }
        }

        public void ForgetScreen(string name)
        {
            lock (m_Lock)
            {
                if (m_Info != null && m_Info.screens.RemoveAll(s => s.name == name) > 0)
                    WriteInfo(m_Info);
            }
        }

        // Beside the old one first, then swapped, so there's always a whole one.
        void WriteInfo(Info info)
        {
            var path = Path.Combine(m_Folder, k_InfoName);
            var fresh = path + ".new";
            File.WriteAllText(fresh, JsonUtility.ToJson(info));
            if (File.Exists(path))
                File.Replace(fresh, path, null);
            else
                File.Move(fresh, path);
        }

        // Only the kinds of file this makes.
        void RemoveFiles(string except)
        {
            if (!Directory.Exists(m_Folder))
                return;
            foreach (var end in new[] { k_MapEnd, k_MeshEnd })
            {
                foreach (var path in Directory.GetFiles(m_Folder, "*" + end))
                {
                    if (except == null || Path.GetFileNameWithoutExtension(path) != except)
                        File.Delete(path);
                }
            }
        }
    }
}
