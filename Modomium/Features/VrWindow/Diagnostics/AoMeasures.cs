using System;

namespace Modomium.Features.VrWindow
{
    /// <summary>Settings by which Amplify turns its occlusion into darkening (tints reduced to their brightness).</summary>
    internal struct AoLook
    {
        public double Intensity, Power, Tint, FarClip;
        /// <summary>Fade with distance (m) towards the <c>Fade…</c> settings.</summary>
        public bool Fade;
        public double FadeStart, FadeLength, FadeIntensity, FadePower, FadeTint;
    }

    /// <summary>
    /// Measures of an eye's ambient occlusion, from the history of Amplify's temporal filter (RGBA, 4 bytes per pixel:
    /// squared occlusion, linear depth 0-1 on two bytes, confidence in the history). Occlusion images have one byte
    /// per pixel: share of light kept, 255 = no occlusion.
    /// </summary>
    internal static class AoMeasures
    {
        /// <summary>Occlusion as Amplify applies it (<c>CalcOcclusion</c> in its shaders).</summary>
        public static byte[] Shade(byte[] history, AoLook look)
        {
            var image = new byte[history.Length / 4];
            for (int i = 0; i < image.Length; i++)
            {
                int p = i * 4;
                double occlusion = Math.Sqrt(history[p] / 255.0);
                double depth = (history[p + 1] / 255.0 + history[p + 2] / (255.0 * 255.0)) * look.FarClip;
                double fade = look.Fade ? Clamp01((depth - look.FadeStart) / look.FadeLength) : 0.0;
                double lit = Math.Pow(occlusion, Lerp(look.Power, look.FadePower, fade));
                lit = Lerp(Lerp(look.Tint, look.FadeTint, fade), 1.0, lit);
                lit = Lerp(1.0, lit, Lerp(look.Intensity, look.FadeIntensity, fade));
                image[i] = (byte)Math.Round(Clamp01(lit) * 255.0);
            }
            return image;
        }

        /// <summary>Mean confidence (0-1) of the filter in its history, sky excluded: low = history rejected, so the
        /// occlusion noise is not smoothed.</summary>
        public static double Confidence(byte[] history)
        {
            double sum = 0;
            int count = 0;
            for (int p = 0; p + 3 < history.Length; p += 4)
            {
                if (history[p] == 255 && history[p + 1] == 255 && history[p + 2] == 255 && history[p + 3] == 255)
                    continue;  // sky
                sum += history[p + 3];
                count++;
            }
            return count == 0 ? 1.0 : sum / (255.0 * count);
        }

        public static double Mean(byte[] image)
        {
            double sum = 0;
            foreach (byte value in image)
                sum += value;
            return sum / Math.Max(1, image.Length);
        }

        /// <summary>Mean difference between neighbouring pixels (grain and edges).</summary>
        public static double Grain(byte[] image, int width)
        {
            double sum = 0;
            int count = 0;
            for (int i = 0; i < image.Length; i++)
            {
                if ((i + 1) % width != 0)
                {
                    sum += Math.Abs(image[i] - image[i + 1]);
                    count++;
                }
                if (i + width < image.Length)
                {
                    sum += Math.Abs(image[i] - image[i + width]);
                    count++;
                }
            }
            return sum / Math.Max(1, count);
        }

        /// <summary>Mean pixel-by-pixel difference of two images of the same size (a frame and the next one).</summary>
        public static double Difference(byte[] a, byte[] b)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++)
                sum += Math.Abs(a[i] - b[i]);
            return sum / Math.Max(1, a.Length);
        }

        /// <summary>Mean of each cell of a grid, stored in image order.</summary>
        public static double[] CellMeans(byte[] image, int width, int columns, int rows)
        {
            int height = image.Length / width;
            var sums = new double[columns * rows];
            var counts = new int[columns * rows];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int cell = y * rows / height * columns + x * columns / width;
                    sums[cell] += image[y * width + x];
                    counts[cell]++;
                }
            for (int i = 0; i < sums.Length; i++)
                sums[i] /= Math.Max(1, counts[i]);
            return sums;
        }

        /// <summary>Mean and largest absolute differences between two grids of cells.</summary>
        public static (double Mean, double Max) Gap(double[] left, double[] right)
        {
            double sum = 0, max = 0;
            for (int i = 0; i < left.Length; i++)
            {
                double gap = Math.Abs(right[i] - left[i]);
                sum += gap;
                max = Math.Max(max, gap);
            }
            return (sum / Math.Max(1, left.Length), max);
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private static double Clamp01(double value) => value < 0 ? 0 : value > 1 ? 1 : value;
    }
}
