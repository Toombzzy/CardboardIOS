namespace CardboardXR.Demos.Steam
{
    // How the PC sends its picture. More bits look better, and need a better connection and more mobile data.
    public readonly struct StreamQuality
    {
        public const int k_PerSecond = 60;

        static readonly StreamQuality[] k_All = { new(1920, 1080, 15), new(1920, 1080, 30), new(1280, 720, 10) };

        // For a phone that's too hot: the one that's the least work.
        public static StreamQuality Lightest => k_All[^1];

        public readonly int Width;
        public readonly int Height;
        public readonly int Megabits;

        StreamQuality(int width, int height, int megabits)
        {
            Width = width;
            Height = height;
            Megabits = megabits;
        }

        public string Name => $"{Height}p {Megabits} Mb";

        // What it takes of a mobile plan.
        public float GigabytesAnHour => Megabits * 3600f / 8000f;

        public static int Next(int index) => (Clamp(index) + 1) % k_All.Length;

        // The next that asks less of the connection, or the same if there's none.
        public static int Easier(int index)
        {
            index = Clamp(index);
            var best = index;
            for (var i = 0; i < k_All.Length; i++)
            {
                if (k_All[i].Megabits < k_All[index].Megabits && (best == index || k_All[i].Megabits > k_All[best].Megabits))
                    best = i;
            }
            return best;
        }

        public static StreamQuality At(int index) => k_All[Clamp(index)];
        static int Clamp(int index) => index < 0 || index >= k_All.Length ? 0 : index;
    }
}
