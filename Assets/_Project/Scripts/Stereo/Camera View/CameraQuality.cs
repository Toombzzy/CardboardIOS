using UnityEngine;

namespace CardboardXR.Stereo
{
    // What each step of the Camera quality setting means. High is all of the picture ARKit gives, as it always was. The lower ones keep fewer of its
    // pixels and look at it less often for each pixel of the screen, which is less heat. Ultra takes the largest picture the phone offers without giving up the
    // rate or the shape, reads it with a finer filter, draws the eyes larger, and cuts the outlines of near things finer. None changes how often the picture comes.
    public readonly struct CameraQuality
    {
        public const float k_High = 3f;
        public static readonly string[] Names = { "Performance", "Low", "Medium", "High", "Ultra" };

        // How much of the usual height the picture is kept at, and whether it's kept as large as it comes if that's more.
        public readonly float Share;
        public readonly bool IsNative;
        // The widest picture asked of the camera, in pixels.
        public readonly int MaxWidth;
        // How it's read (Passthrough.shader): -2 once, -1 once and sharpened, 0 four times, 1 by the finer filter.
        public readonly float Filter;
        // How much larger the eyes are drawn, and how wide the outlines are kept, in pixels.
        public readonly float Eyes;
        public readonly int Outline;

        CameraQuality(float share, bool isNative, int maxWidth, float filter, float eyes, int outline)
        {
            Share = share;
            IsNative = isNative;
            MaxWidth = maxWidth;
            Filter = filter;
            Eyes = eyes;
            Outline = outline;
        }

        static readonly CameraQuality[] k_Levels =
        {
            new(0.5f, false, 1920, -2f, 1f, 512),
            new(0.65f, false, 1920, -1f, 1f, 768),
            new(0.8f, false, 1920, 0f, 1f, 1024),
            new(1f, false, 1920, 0f, 1f, 1024),
            new(1f, true, 4096, 1f, 1.25f, 1440),
        };

        public static CameraQuality At(float value) => k_Levels[Mathf.Clamp(Mathf.RoundToInt(value), 0, k_Levels.Length - 1)];

        public static CameraQuality Now => At(VisionSettings.CameraQuality.Value);

        // The picture's height, in pixels, from the usual one and the camera's own.
        public int Height(int usual, int camera) => IsNative ? Mathf.Max(usual, camera) : Mathf.RoundToInt(usual * Share);
    }
}
