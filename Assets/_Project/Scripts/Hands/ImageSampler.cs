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
    public static class ImageSampler
    {
        const int k_RowsAtATime = 16;

        // The whole image, fitted into the square detector input.
        public static void SampleLetterbox(NativeArray<byte> rgba, int width, int height, Letterbox letterbox, float[] output)
        {
            var step = 1f / letterbox.scale;
            Sample(rgba, width, height, letterbox.inputSize, (new Vector2(0.5f, 0.5f) - letterbox.offset) * step,
                new Vector2(step, 0f), new Vector2(0f, step), output);
        }

        // The region, upright, into a size x size input.
        public static void SampleRegion(NativeArray<byte> rgba, int width, int height, HandRegion region, int size, float[] output)
        {
            var first = region.CropToImage(new Vector2(0.5f / size, 0.5f / size));
            var stepX = region.CropToImage(new Vector2(1.5f / size, 0.5f / size)) - first;
            var stepY = region.CropToImage(new Vector2(0.5f / size, 1.5f / size)) - first;
            Sample(rgba, width, height, size, first, stepX, stepY, output);
        }

        static void Sample(NativeArray<byte> rgba, int width, int height, int size, Vector2 first, Vector2 stepX, Vector2 stepY, float[] output)
        {
            var pixels = new NativeArray<float>(size * size * 3, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new Rows
            {
                Rgba = rgba,
                Width = width,
                Height = height,
                Size = size,
                First = first,
                StepX = stepX,
                StepY = stepY,
                Output = pixels,
            }.Schedule(size, k_RowsAtATime).Complete();
            NativeArray<float>.Copy(pixels, 0, output, 0, pixels.Length);
            pixels.Dispose();
        }

        [BurstCompile]
        struct Rows : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> Rgba;
            public int Width;
            public int Height;
            public int Size;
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
                    Sample(rowStart + StepX * x, ref i);
            }

            // At a point in image pixels, where pixel centers are at +0.5.
            void Sample(Vector2 point, ref int i)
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
                Output[i++] = color.x / 255f;
                Output[i++] = color.y / 255f;
                Output[i++] = color.z / 255f;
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
