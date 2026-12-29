using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Fills the models' NHWC float inputs (RGB, 0 to 1) from an RGBA32 camera image whose first row
    // is the top of the image, with bilinear filtering. Pixels outside the image are black. The rows are
    // shared out among the worker threads and compiled by Burst, since the hand can't be placed until
    // it's done.
    //   A dark picture is brightened, which the models need: with test photos darkened to 4% and given a camera's noise, the hand
    // model's certainty that there's a hand fell to 0, and brightened it was 0.99, its joints where they were in the light.
    public static class ImageSampler
    {
        const int k_RowsAtATime = 16;
        // All but the brightest tenth of the picture is darker than this once brightened, and by no more than so many times: past
        // that it's only noise.
        const float k_Bright = 0.45f;
        const float k_MaxGain = 12f;
        // How many samples across and down are averaged for a pixel, at most.
        const int k_MaxAverage = 3;

        // The whole image, fitted into the square detector input. It's shrunk to a third there, and averaging what's under each pixel
        // takes the noise out: at 15% light the palm finder found every test hand with this and brightening, and none without. Gives how
        // many times it was brightened.
        public static float SampleLetterbox(NativeArray<byte> rgba, int width, int height, Letterbox letterbox, float[] output)
        {
            var step = 1f / letterbox.scale;
            return Sample(rgba, width, height, letterbox.inputSize, Mathf.Clamp(Mathf.CeilToInt(step - 0.01f), 1, k_MaxAverage), (new Vector2(0.5f, 0.5f) - letterbox.offset) * step,
                new Vector2(step, 0f), new Vector2(0f, step), output);
        }

        // The region, upright, into a size x size input. Gives how many times it was brightened.
        public static float SampleRegion(NativeArray<byte> rgba, int width, int height, HandRegion region, int size, float[] output)
        {
            var first = region.CropToImage(new Vector2(0.5f / size, 0.5f / size));
            var stepX = region.CropToImage(new Vector2(1.5f / size, 0.5f / size)) - first;
            var stepY = region.CropToImage(new Vector2(0.5f / size, 1.5f / size)) - first;
            return Sample(rgba, width, height, size, 1, first, stepX, stepY, output);
        }

        static float Sample(NativeArray<byte> rgba, int width, int height, int size, int average, Vector2 first, Vector2 stepX, Vector2 stepY, float[] output)
        {
            var pixels = new NativeArray<float>(size * size * 3, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new Rows
            {
                Rgba = rgba,
                Width = width,
                Height = height,
                Size = size,
                Average = average,
                First = first,
                StepX = stepX,
                StepY = stepY,
                Output = pixels,
            }.Schedule(size, k_RowsAtATime).Complete();
            var gain = new NativeArray<float>(1, Allocator.TempJob);
            new Brighten { Pixels = pixels, Gain = gain }.Run();
            var brightened = gain[0];
            gain.Dispose();
            NativeArray<float>.Copy(pixels, 0, output, 0, pixels.Length);
            pixels.Dispose();
            return brightened;
        }

        [BurstCompile]
        struct Brighten : IJob
        {
            const int k_Levels = 256;

            public NativeArray<float> Pixels;
            [WriteOnly] public NativeArray<float> Gain;

            public void Execute()
            {
                var levels = new NativeArray<int>(k_Levels, Allocator.Temp);
                for (var i = 0; i < Pixels.Length; i += 3)
                    levels[Mathf.Clamp((int)(Mathf.Max(Pixels[i], Mathf.Max(Pixels[i + 1], Pixels[i + 2])) * 255f + 0.5f), 0, k_Levels - 1)]++;
                var brighter = Pixels.Length / 3 / 10;
                var level = k_Levels - 1;
                for (var count = levels[level]; level > 0 && count <= brighter; count += levels[level])
                    level--;
                levels.Dispose();
                // All black is no picture.
                var gain = level == 0 ? 1f : Mathf.Clamp(k_Bright * 255f / level, 1f, k_MaxGain);
                Gain[0] = gain;
                if (gain <= 1f)
                    return;
                for (var i = 0; i < Pixels.Length; i++)
                    Pixels[i] = Mathf.Min(1f, Pixels[i] * gain);
            }
        }

        [BurstCompile]
        struct Rows : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> Rgba;
            public int Width;
            public int Height;
            public int Size;
            public int Average;
            public Vector2 First;
            public Vector2 StepX;
            public Vector2 StepY;
            // Each row writes only its own part.
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float> Output;

            public void Execute(int y)
            {
                var rowStart = First + StepY * y;
                var i = y * Size * 3;
                for (var x = 0; x < Size; x++)
                {
                    var color = Vector3.zero;
                    for (var down = 0; down < Average; down++)
                    {
                        for (var across = 0; across < Average; across++)
                            color += Sample(rowStart + StepX * (x + Aside(across)) + StepY * Aside(down));
                    }
                    color /= 255f * Average * Average;
                    Output[i++] = color.x;
                    Output[i++] = color.y;
                    Output[i++] = color.z;
                }
            }

            // How far from the pixel's middle one of its samples is, in pixels.
            float Aside(int sample) => (sample + 0.5f) / Average - 0.5f;

            // At a point in image pixels, where pixel centers are at +0.5.
            Vector3 Sample(Vector2 point)
            {
                var fx = point.x - 0.5f;
                var fy = point.y - 0.5f;
                var x0 = Mathf.FloorToInt(fx);
                var y0 = Mathf.FloorToInt(fy);
                var tx = fx - x0;
                var ty = fy - y0;
                var color = Vector3.zero;
                Add(x0, y0, (1f - tx) * (1f - ty), ref color);
                Add(x0 + 1, y0, tx * (1f - ty), ref color);
                Add(x0, y0 + 1, (1f - tx) * ty, ref color);
                Add(x0 + 1, y0 + 1, tx * ty, ref color);
                return color;
            }

            void Add(int x, int y, float weight, ref Vector3 color)
            {
                if (weight <= 0f || x < 0 || y < 0 || x >= Width || y >= Height)
                    return;
                var p = (y * Width + x) * 4;
                color += new Vector3(Rgba[p], Rgba[p + 1], Rgba[p + 2]) * weight;
            }
        }
    }
}
