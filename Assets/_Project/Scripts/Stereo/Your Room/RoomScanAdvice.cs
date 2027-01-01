using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo
{
    // What to tell the user while they scan, and when the room is known well enough to save.
    public static class RoomScanAdvice
    {
        // Saving straight away would keep only the wall in front of the user, however sure ARKit is of that.
        const float k_LeastSeconds = 10f;
        // ARKit only says it knows the place in view, so for a big room "still adding to it" has to do after this long.
        const float k_LongSeconds = 45f;

        public static bool CanSave(bool tracking, RoomMapping mapping, float seconds) =>
            tracking && seconds >= k_LeastSeconds && (mapping == RoomMapping.Mapped || mapping == RoomMapping.Extending && seconds >= k_LongSeconds);

        public static string Text(bool tracking, NotTrackingReason reason, RoomMapping mapping, float seconds)
        {
            if (!tracking)
                return reason switch
                {
                    NotTrackingReason.InsufficientLight => "It's too dark. Turn on a light.",
                    NotTrackingReason.InsufficientFeatures => "There's too little to see here. Point at something with more detail.",
                    NotTrackingReason.ExcessiveMotion => "Move the phone more slowly.",
                    _ => "Starting. Move the phone a little.",
                };
            if (CanSave(true, mapping, seconds))
                return "Ready to save. Look down on tables and chairs too, from both sides.";
            return mapping is RoomMapping.Extending or RoomMapping.Mapped
                ? "Good. Walk around slowly, and point at each wall, the floor and the furniture."
                : "Walk around slowly, and point at the walls, the floor and the furniture.";
        }
    }
}
