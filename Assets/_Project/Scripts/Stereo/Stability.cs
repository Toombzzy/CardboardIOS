using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo
{
    // Where everything that moves the view or a screen says so, with what was going on at the time, to find
    // why something that should stay put didn't. The Room settings page shows the last few minutes
    // (VisionPanel). Logs [Stability].
    public static class Stability
    {
        static readonly StabilityRecord s_Record = new();

        // Why AR isn't tracking fully, from ArPoseSource, and whether it is.
        public static NotTrackingReason Reason { get; set; }
        public static bool IsTracking { get; set; }
        // Whether AR is on at all.
        public static bool IsOn { get; set; }
        // Whether the room is drawn at the depth LiDAR measures (PassthroughController).
        public static bool DepthOn { get; set; }

        // size is in meters, or 0 if it has none.
        public static void Report(StabilityEvent what, float size, string detail)
        {
            s_Record.Add(what, size, Time.unscaledTime);
            var thermal = DeviceState.Supported ? DeviceState.ThermalState : "n/a";
            Debug.Log($"[Stability] {what}{(size > 0f ? $" {size * 100f:F1} cm" : "")}: {detail}; AR {State()}, " +
                      $"thermal {thermal}, LiDAR depth {(DepthOn ? "on" : "off")}");
        }

        static string State() => !IsOn ? "off" : IsTracking ? "tracking" : $"not tracking ({Reason})";

        // How it's going now, in words for the user.
        public static string Now
        {
            get
            {
                if (!IsOn)
                    return "6DoF is off";
                var state = IsTracking ? "Tracking" : Reason switch
                {
                    NotTrackingReason.Initializing => "Starting",
                    NotTrackingReason.Relocalizing => "Finding the room",
                    NotTrackingReason.InsufficientLight => "Too dark",
                    NotTrackingReason.InsufficientFeatures => "Too little to see",
                    NotTrackingReason.ExcessiveMotion => "Moving too fast",
                    _ => "Not tracking",
                };
                var thermal = DeviceState.Supported ? $", heat {DeviceState.ThermalState}" : "";
                return $"{state}{thermal}, depth {(DepthOn ? "on" : "off")}";
            }
        }

        public static string Tracking => s_Record.Tracking(Time.unscaledTime);

        public static string Screens => s_Record.Screens(Time.unscaledTime);
    }
}
