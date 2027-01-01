using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Stereo
{
    public enum GapChoice
    {
        Undecided,
        Fill,
        LeaveOpen,
    }

    // A large part of a wall or the roof that the scan has nothing of, in the room's own axes. It may be a doorway, a window or a mirror, or just have been missed, which only the user
    // knows. RoomModel makes it solid; left open, it's cut out again.
    [Serializable]
    public class RoomGap
    {
        public Vector3 position;
        // Its right, its up, and into the wall.
        public Quaternion rotation;
        // In meters.
        public Vector2 size;
        public GapChoice choice;

        // Whether it's the same place, found again in a room that was built anew.
        public bool IsAt(RoomGap other) => (position - other.position).magnitude < 0.4f && Vector3.Dot(rotation * Vector3.forward, other.rotation * Vector3.forward) > 0.9f;
    }

    public static class RoomGaps
    {
        // How near the gap's plane a triangle must lie to be that wall's, in meters.
        const float k_OnWall = 0.004f;

        // The room with the gaps cut out that are to be left open. Not for the main thread.
        public static RoomMesh Opened(RoomMesh room, IReadOnlyList<RoomGap> gaps)
        {
            foreach (var gap in gaps)
                if (gap.choice == GapChoice.LeaveOpen)
                    room = WithoutWall(room, gap);
            return room;
        }

        static RoomMesh WithoutWall(RoomMesh room, RoomGap gap)
        {
            Vector3 into = gap.rotation * Vector3.forward, right = gap.rotation * Vector3.right, up = gap.rotation * Vector3.up;
            var sides = new[] { (right, gap.size.x / 2f), (-right, gap.size.x / 2f), (up, gap.size.y / 2f), (-up, gap.size.y / 2f) };
            var points = new List<Vector3>(room.Points);
            var triangles = new List<int>(room.Triangles.Length);
            var made = new Dictionary<Vector3Int, int>();
            for (var i = 0; i + 2 < room.Triangles.Length; i += 3)
            {
                int a = room.Triangles[i], b = room.Triangles[i + 1], c = room.Triangles[i + 2];
                if (!IsOnWall(points[a]) || !IsOnWall(points[b]) || !IsOnWall(points[c]))
                {
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    continue;
                }
                // What's beyond each side of it in turn stays.
                var left = new[] { points[a], points[b], points[c] };
                var first = triangles.Count;
                var isCut = true;
                foreach (var (way, half) in sides)
                {
                    var at = Vector3.Dot(gap.position, way) + half;
                    var kept = RoomModel.Clipped(left, way, at, null);
                    left = RoomModel.Clipped(left, -way, -at, null);
                    Add(kept);
                    if (left.Length < 3 || RoomModel.AreaOf(left) < 1e-7f)
                    {
                        isCut = false;
                        break;
                    }
                }
                if (isCut)
                    continue;
                // None of it is in the gap, so it stays as it was.
                triangles.RemoveRange(first, triangles.Count - first);
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
            return new RoomMesh(points.ToArray(), triangles.ToArray());

            bool IsOnWall(Vector3 p) => Mathf.Abs(Vector3.Dot(p - gap.position, into)) < k_OnWall;

            void Add(Vector3[] corners)
            {
                if (corners.Length < 3 || RoomModel.AreaOf(corners) < 1e-7f)
                    return;
                for (var j = 1; j + 1 < corners.Length; j++)
                {
                    triangles.Add(Name(corners[0]));
                    triangles.Add(Name(corners[j]));
                    triangles.Add(Name(corners[j + 1]));
                }
            }

            int Name(Vector3 p)
            {
                var key = Vector3Int.RoundToInt(2000f * p);
                if (made.TryGetValue(key, out var name))
                    return name;
                made[key] = name = points.Count;
                points.Add(p);
                return name;
            }
        }
    }
}
