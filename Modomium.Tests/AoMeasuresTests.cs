using System;
using Modomium.Features.VrWindow;

namespace Modomium.Tests
{
    /// <summary><see cref="AoMeasures"/>: applied occlusion, filter confidence, grain and comparison of the eyes.</summary>
    internal static class AoMeasuresTests
    {
        private static int s_failures;

        public static int Run()
        {
            Shading();
            Filter();
            Images();
            Cells();
            Console.WriteLine(s_failures == 0 ? "AoMeasures: all tests pass" : $"AoMeasures: {s_failures} failure(s)");
            return s_failures;
        }

        private static void Shading()
        {
            var look = new AoLook { Intensity = 1, Power = 3, FarClip = 1000 };
            // Occlusion 0.5 stored squared (64 / 255), power 3: 0.125 of the light kept.
            Near("power applied", 32, AoMeasures.Shade(new byte[] { 64, 0, 0, 255 }, look)[0], 1);
            Near("sky: nothing", 255, AoMeasures.Shade(new byte[] { 255, 255, 255, 255 }, look)[0], 0);
            Near("black", 0, AoMeasures.Shade(new byte[] { 0, 0, 0, 0 }, look)[0], 0);
            look.Tint = 0.5;
            Near("tint: floor", 128, AoMeasures.Shade(new byte[] { 0, 0, 0, 0 }, look)[0], 1);
            look.Tint = 0;
            look.Intensity = 0.5;
            Near("half intensity", 128, AoMeasures.Shade(new byte[] { 0, 0, 0, 0 }, look)[0], 1);

            // Fade from 100 to 300 m towards zero intensity: depth 51/255 × 1000 = 200 m, halfway through the fade.
            var fading = new AoLook { Intensity = 1, Power = 1, FarClip = 1000, Fade = true, FadeStart = 100, FadeLength = 200, FadePower = 1 };
            Near("before the fade", 0, AoMeasures.Shade(new byte[] { 0, 10, 0, 0 }, fading)[0], 0);
            Near("halfway through the fade", 128, AoMeasures.Shade(new byte[] { 0, 51, 0, 0 }, fading)[0], 1);
            Near("after the fade", 255, AoMeasures.Shade(new byte[] { 0, 200, 0, 0 }, fading)[0], 0);
            // Low byte of the depth: 25/255 + 128/255² ≈ 0.1 → 100 m, start of the fade.
            Near("low depth byte", 0, AoMeasures.Shade(new byte[] { 0, 25, 128, 0 }, fading)[0], 1);
            fading.FadeIntensity = 1;
            fading.FadeTint = 0.25;
            Near("fade tint", 64, AoMeasures.Shade(new byte[] { 0, 200, 0, 0 }, fading)[0], 1);
        }

        private static void Filter()
        {
            var history = new byte[] { 200, 10, 0, 255, 200, 10, 0, 0, 255, 255, 255, 255 };
            Near("confidence, sky left out", 0.5, AoMeasures.Confidence(history), 1e-9);
            Near("confidence, sky only", 1, AoMeasures.Confidence(new byte[] { 255, 255, 255, 255 }), 0);
        }

        private static void Images()
        {
            var flat = new byte[] { 100, 100, 100, 100 };
            var checker = new byte[] { 0, 200, 200, 0 };
            Near("mean", 100, AoMeasures.Mean(checker), 0);
            Near("grain, flat image", 0, AoMeasures.Grain(flat, 2), 0);
            Near("grain, 2 × 2 checkerboard", 200, AoMeasures.Grain(checker, 2), 0);
            // 7 neighbouring pairs; the end of a row and the start of the next one are not neighbours.
            Near("grain, no wrap from edge to edge", 600.0 / 7, AoMeasures.Grain(new byte[] { 0, 0, 100, 200, 200, 100 }, 3), 1e-9);
            Near("difference of two frames", 100, AoMeasures.Difference(flat, checker), 0);
        }

        private static void Cells()
        {
            // 4 × 2 pixels in 2 × 1 cells: left half, right half.
            var image = new byte[] { 0, 10, 100, 110, 20, 30, 120, 130 };
            var cells = AoMeasures.CellMeans(image, 4, 2, 1);
            Near("left cell", 15, cells[0], 1e-9);
            Near("right cell", 115, cells[1], 1e-9);
            var rows = AoMeasures.CellMeans(image, 4, 1, 2);
            Near("first row of the image", 55, rows[0], 1e-9);
            // Size not a multiple of the grid: each pixel counts once, none outside the grid.
            Near("uneven grid", 7, AoMeasures.CellMeans(new byte[] { 7, 7, 7, 7, 7, 7, 7, 7, 7 }, 3, 2, 2)[3], 1e-9);
            var gap = AoMeasures.Gap(new double[] { 100, 50 }, new double[] { 90, 80 });
            Near("mean difference", 20, gap.Mean, 1e-9);
            Near("largest difference", 30, gap.Max, 1e-9);
        }

        private static void Near(string name, double expected, double actual, double tolerance)
        {
            if (Math.Abs(expected - actual) <= tolerance)
                return;
            s_failures++;
            Console.WriteLine($"FAIL {name}: expected {expected}, got {actual}");
        }
    }
}
