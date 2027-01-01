using UnityEngine;

namespace CardboardXR.Stereo
{
    // The real room as physics knows it: the surfaces AR has found, and the shape of the room the user scanned (RoomMeshView). For things that stand on it.
    public static class RoomSurfaces
    {
        // Unity's own Ignore Raycast layer, which the scanned room is on, and that of the surfaces AR finds (StereoBuilder).
        public const int k_RoomLayer = 2;
        public const int k_PlaneLayer = 30;
        public const int Mask = 1 << k_RoomLayer | 1 << k_PlaneLayer;
        // How deep inside furniture something let go of may be, in meters: farther behind, it was put there on purpose.
        const float k_Deepest = 0.25f;
        const float k_Skin = 0.001f;

        // The scanned room, while it stands exactly on the real one. What AR finds of the same surfaces is then left out (PlaneCollider): the two are never at quite the same height,
        // and things would jump from one to the other.
        public static Collider Scanned { get; set; }

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        static readonly Collider[] s_Near = new Collider[16];

        // The nearest surface that way, of the room itself or, with things, of virtual things too, but not of own.
        public static bool TryHit(Vector3 from, Vector3 way, float far, out RaycastHit nearest, Transform own = null, bool things = false)
        {
            nearest = default;
            var count = Physics.RaycastNonAlloc(from, way, s_Hits, far, things ? Mask | 1 : Mask, QueryTriggerInteraction.Ignore);
            var found = false;
            for (var i = 0; i < count; i++)
            {
                var hit = s_Hits[i];
                // What moves on the room's layer is a hand (HandTouch).
                if (IsLeftOut(hit.collider) || hit.rigidbody != null && (!things || hit.collider.gameObject.layer == k_RoomLayer) || own != null && hit.collider.transform.IsChildOf(own) ||
                    found && hit.distance >= nearest.distance)
                    continue;
                nearest = hit;
                found = true;
            }
            return found;
        }

        static bool IsLeftOut(Collider surface) => (surface.excludeLayers & 1) != 0;

        // Whether this place on a surface is the scanned room's own, or as near to it as the two measurements are.
        public static bool IsScanned(Vector3 place, Vector3 up, float within) =>
            Scanned != null && Scanned.enabled && Scanned.Raycast(new Ray(place + up * within, -up), out _, 2f * within);

        // Where something let go of at a place goes, so that it isn't stuck in a table or a wall: in front of it, as seen from the eyes, and off its surface. A hand's
        // measured distance is easily a few centimeters off, and nothing stops it at a surface it doesn't quite touch.
        public static Vector3 Free(Collider thing, Vector3 eyes)
        {
            var body = thing.transform;
            var start = body.position;
            var at = start;
            var size = thing.bounds.extents;
            var toMiddle = thing.bounds.center - start;
            var way = at + toMiddle - eyes;
            var far = way.magnitude;
            if (far > 0.05f && TryHit(eyes, way / far, far, out var hit, body) && far - hit.distance < k_Deepest)
                at = hit.point + hit.normal * Mathf.Min(size.x, Mathf.Min(size.y, size.z)) - toMiddle;
            for (var turn = 0; turn < 4; turn++)
            {
                var count = Physics.OverlapBoxNonAlloc(at + toMiddle, size, s_Near, Quaternion.identity, Mask, QueryTriggerInteraction.Ignore);
                var moved = false;
                for (var i = 0; i < count; i++)
                {
                    var other = s_Near[i];
                    if (IsLeftOut(other) || other.attachedRigidbody != null || other.transform.IsChildOf(body) || !Physics.ComputePenetration(thing, at, body.rotation, other,
                            other.transform.position, other.transform.rotation, out var out_, out var deep))
                        continue;
                    at += out_ * (deep + k_Skin);
                    moved = true;
                }
                if (!moved)
                    break;
            }
            return at;
        }
    }
}
