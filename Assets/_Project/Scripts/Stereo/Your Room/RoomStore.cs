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

    // The saved rooms, as files: what AR knows each by, its shape, and where the screens were left in it. A scan shows the
    // inside of someone's home, so they're kept in a hidden folder of the app's, not in Documents, which the
    // Files app shows, and left out of backups (SavedRoom).
    //   A room's files have its ID in their names, and rooms.json, which says which IDs count, is written last. So a
    // save that's cut short leaves the rooms as they were. Before there could be several, room.json had the one.
    public sealed class RoomStore
    {
        [Serializable]
        public class Info
        {
            public string id;
            public string name;
            // When it was scanned, in universal time, as ticks.
            public long savedAt;
            public bool hasMesh;
            public List<RoomScreen> screens = new();
            public List<RoomGap> gaps = new();

            public DateTime SavedAt => new(savedAt, DateTimeKind.Utc);
        }

        [Serializable]
        class Index
        {
            // The room last recognized or scanned.
            public string current;
            public List<Info> rooms = new();
        }

        const string k_IndexName = "rooms.json";
        const string k_OldName = "room.json";
        const string k_MapEnd = ".map";
        const string k_MeshEnd = ".mesh";
        // The shape made tidy (RoomTidy), which can be made again.
        const string k_TidyEnd = ".tidy";
        // There's no typing in the viewer, so a room's name is picked from these.
        static readonly string[] k_Names = { "Bedroom", "Living room", "Kitchen", "Office", "Hallway", "Garage", "Garden", "Bathroom" };

        readonly string m_Folder;
        readonly object m_Lock = new();
        // Replaced as a whole when rooms come or go, since a save does that off the main thread.
        Index m_Index = new();
        // The list couldn't be read, so files it doesn't name may still be rooms: none is removed.
        bool m_Unreadable;

        public RoomStore(string folder)
        {
            m_Folder = folder;
            try
            {
                var path = Path.Combine(folder, k_IndexName);
                var old = Path.Combine(folder, k_OldName);
                if (File.Exists(path))
                    m_Index = JsonUtility.FromJson<Index>(File.ReadAllText(path)) ?? new Index();
                else if (File.Exists(old) && JsonUtility.FromJson<Info>(File.ReadAllText(old)) is { } room)
                    m_Index = new Index { current = room.id, rooms = { room } };
                m_Index.rooms.RemoveAll(r => string.IsNullOrEmpty(r.id) || !File.Exists(PathOf(r.id, k_MapEnd)));
                foreach (var room in m_Index.rooms)
                {
                    if (string.IsNullOrEmpty(room.name))
                        room.name = NewName(m_Index);
                }
            }
            catch (Exception e)
            {
                m_Index = new Index();
                m_Unreadable = true;
                Debug.LogWarning($"[Room] Couldn't read the saved rooms: {e.Message}");
            }
        }

        // Library/Application Support beside the app's Documents on iOS; elsewhere, in the app's own data.
        public static string FolderFor(string documents, bool ios) => ios
            ? Path.Combine(Path.GetDirectoryName(documents) ?? documents, "Library", "Application Support", "Room")
            : Path.Combine(documents, "Room");

        public string Folder => m_Folder;
        // Oldest first.
        public IReadOnlyList<Info> Rooms => m_Index.rooms;
        public Info Current
        {
            get
            {
                var index = m_Index;
                return index.rooms.Find(r => r.id == index.current) ?? (index.rooms.Count > 0 ? index.rooms[^1] : null);
            }
        }
        public bool HasRoom => Current != null;
        public string Id => Current?.id;
        // The room's ID if its shape was saved too, which takes LiDAR.
        public string MeshId => Current is { hasMesh: true } info ? info.id : null;
        public DateTime SavedAt => Current?.SavedAt ?? default;

        string PathOf(string id, string end) => Path.Combine(m_Folder, id + end);

        public byte[] ReadMap()
        {
            lock (m_Lock)
                return Current is { } room ? File.ReadAllBytes(PathOf(room.id, k_MapEnd)) : null;
        }

        public byte[] ReadMesh(string id)
        {
            lock (m_Lock)
                return m_Index.rooms.Exists(r => r.id == id && r.hasMesh) && File.Exists(PathOf(id, k_MeshEnd)) ? File.ReadAllBytes(PathOf(id, k_MeshEnd)) : null;
        }

        public byte[] ReadTidy(string id)
        {
            lock (m_Lock)
                return m_Index.rooms.Exists(r => r.id == id) && File.Exists(PathOf(id, k_TidyEnd)) ? File.ReadAllBytes(PathOf(id, k_TidyEnd)) : null;
        }

        // Not for a room that was deleted meanwhile.
        public void SaveTidy(string id, byte[] mesh)
        {
            lock (m_Lock)
            {
                if (m_Index.rooms.Exists(r => r.id == id && r.hasMesh))
                    File.WriteAllBytes(PathOf(id, k_TidyEnd), mesh);
            }
        }

        public List<RoomGap> Gaps(string id)
        {
            lock (m_Lock)
                return m_Index.rooms.Find(r => r.id == id) is { } room ? new List<RoomGap>(room.gaps) : new List<RoomGap>();
        }

        // The gaps found in a room that was built anew. What the user said about one that was there before still goes.
        public void SetGaps(string id, List<RoomGap> gaps)
        {
            lock (m_Lock)
            {
                if (m_Index.rooms.Find(r => r.id == id) is not { } room)
                    return;
                foreach (var gap in gaps)
                    if (room.gaps.Find(g => g.IsAt(gap)) is { } known)
                        gap.choice = known.choice;
                room.gaps = gaps;
                Write(m_Index);
            }
        }

        public void ChooseGap(string id, int index, GapChoice choice)
        {
            lock (m_Lock)
            {
                if (m_Index.rooms.Find(r => r.id == id) is not { } room || index < 0 || index >= room.gaps.Count)
                    return;
                room.gaps[index].choice = choice;
                Write(m_Index);
            }
        }

        // Adds a room, which is the current one then. mesh is null without a shape. With replaces it takes the current room's place
        // instead, with its name and its screens: replaces is where the old one's axes are in the new one's. Off the main thread, since a map is
        // tens of megabytes.
        public void Save(string id, byte[] map, byte[] mesh, Pose? replaces)
        {
            lock (m_Lock)
            {
                Directory.CreateDirectory(m_Folder);
                var old = replaces.HasValue ? Current : null;
                var info = new Info { id = id, name = old?.name ?? NewName(m_Index), savedAt = DateTime.UtcNow.Ticks, hasMesh = mesh != null };
                if (old != null)
                {
                    foreach (var screen in old.screens)
                    {
                        var at = new Pose(screen.position, screen.rotation).GetTransformedBy(replaces.Value);
                        info.screens.Add(new RoomScreen { name = screen.name, position = at.position, rotation = at.rotation, size = screen.size });
                    }
                    // Only what was said about them: the new scan's own gaps take that over (SetGaps).
                    foreach (var gap in old.gaps)
                    {
                        var at = new Pose(gap.position, gap.rotation).GetTransformedBy(replaces.Value);
                        info.gaps.Add(new RoomGap { position = at.position, rotation = at.rotation, size = gap.size, choice = gap.choice });
                    }
                }
                File.WriteAllBytes(PathOf(id, k_MapEnd), map);
                if (mesh != null)
                    File.WriteAllBytes(PathOf(id, k_MeshEnd), mesh);
                var index = new Index { current = id, rooms = m_Index.rooms.FindAll(r => r != old) };
                index.rooms.Add(info);
                Use(index);
            }
        }

        public void Delete(string id)
        {
            lock (m_Lock)
                Use(new Index { current = m_Index.current, rooms = m_Index.rooms.FindAll(r => r.id != id) });
        }

        public void Select(string id)
        {
            lock (m_Lock)
            {
                if (m_Index.current == id || !m_Index.rooms.Exists(r => r.id == id))
                    return;
                m_Index.current = id;
                Write(m_Index);
            }
        }

        // Gives a room the next name in the list that no other has.
        public void Rename(string id)
        {
            lock (m_Lock)
            {
                if (m_Index.rooms.Find(r => r.id == id) is not { } room)
                    return;
                var from = Array.IndexOf(k_Names, room.name);
                for (var i = 1; i <= k_Names.Length; i++)
                {
                    var name = k_Names[(from + i) % k_Names.Length];
                    if (m_Index.rooms.Exists(r => r.name == name))
                        continue;
                    room.name = name;
                    Write(m_Index);
                    return;
                }
            }
        }

        static string NewName(Index index)
        {
            var number = 1;
            while (index.rooms.Exists(r => r.name == $"Room {number}"))
                number++;
            return $"Room {number}";
        }

        public bool TryGetScreen(string name, out RoomScreen screen)
        {
            screen = Current?.screens.Find(s => s.name == name);
            return screen != null;
        }

        public void SetScreen(RoomScreen screen)
        {
            lock (m_Lock)
            {
                if (Current is not { } room)
                    return;
                room.screens.RemoveAll(s => s.name == screen.name);
                room.screens.Add(screen);
                Write(m_Index);
            }
        }

        public void ForgetScreen(string name)
        {
            lock (m_Lock)
            {
                if (Current is { } room && room.screens.RemoveAll(s => s.name == name) > 0)
                    Write(m_Index);
            }
        }

        void Use(Index index)
        {
            if (!Directory.Exists(m_Folder))
                return;
            Write(index);
            m_Index = index;
            var old = Path.Combine(m_Folder, k_OldName);
            if (File.Exists(old))
                File.Delete(old);
            if (!m_Unreadable)
                RemoveFiles(index);
        }

        // Beside the old one first, then swapped, so there's always a whole one.
        void Write(Index index)
        {
            var path = Path.Combine(m_Folder, k_IndexName);
            var fresh = path + ".new";
            File.WriteAllText(fresh, JsonUtility.ToJson(index));
            if (File.Exists(path))
                File.Replace(fresh, path, null);
            else
                File.Move(fresh, path);
        }

        // Only the kinds of file this makes, of rooms that are gone.
        void RemoveFiles(Index index)
        {
            foreach (var end in new[] { k_MapEnd, k_MeshEnd, k_TidyEnd })
            {
                foreach (var path in Directory.GetFiles(m_Folder, "*" + end))
                {
                    var id = Path.GetFileNameWithoutExtension(path);
                    if (!index.rooms.Exists(r => r.id == id))
                        File.Delete(path);
                }
            }
        }
    }
}
