using System;
using Modomium.Features.SlopeWalk;

namespace Modomium.Tests
{
    /// <summary>Factor of <see cref="SlopeSlowdown"/>: default settings (60°, 30 %) unless stated.</summary>
    internal static class SlopeSlowdownTests
    {
        private static int s_failures;

        public static int Run()
        {
            RunTarget();
            RunUphill();
            Console.WriteLine(s_failures == 0 ? "SlopeSlowdown: all tests pass" : $"SlopeSlowdown: failures: {s_failures}");
            return s_failures;
        }

        private static void RunTarget()
        {
            Check("flat ground", 0f, SlopeSlowdown.Target(0f, 1f, 60f, 30f));
            Check("below the threshold", 0f, SlopeSlowdown.Target(19f, 1f, 60f, 30f));
            Check("at the threshold", 0f, SlopeSlowdown.Target(SlopeSlowdown.StartAngle, 1f, 60f, 30f));
            Check("mid-ramp", 0.15f, SlopeSlowdown.Target(40f, 1f, 60f, 30f));
            Check("full slowdown", 0.3f, SlopeSlowdown.Target(60f, 1f, 60f, 30f));
            Check("beyond the limit", 0.3f, SlopeSlowdown.Target(80f, 1f, 60f, 30f));
            Check("diagonal climb", 0.15f, SlopeSlowdown.Target(60f, 0.5f, 60f, 30f));
            Check("across", 0f, SlopeSlowdown.Target(60f, 0f, 60f, 30f));
            Check("set to 0 %", 0f, SlopeSlowdown.Target(60f, 1f, 60f, 0f));
            Check("lower limit", 0.3f, SlopeSlowdown.Target(40f, 1f, 40f, 30f));
            Check("limit below the threshold, under it", 0f, SlopeSlowdown.Target(9f, 1f, 10f, 30f));
            Check("limit below the threshold, over it", 0.3f, SlopeSlowdown.Target(11f, 1f, 10f, 30f));
            Check("percentage clamped", 1f, SlopeSlowdown.Target(60f, 1f, 60f, 150f));
        }

        private static void RunUphill()
        {
            // Ground going down toward +x: its normal leans toward +x.
            Check("straight up the slope", 1f, SlopeSlowdown.Uphill(-1f, 0f, 0.5f, 0f));
            Check("downhill", 0f, SlopeSlowdown.Uphill(1f, 0f, 0.5f, 0f));
            Check("across", 0f, SlopeSlowdown.Uphill(0f, 1f, 0.5f, 0f));
            Check("diagonal, at 45°", (float)Math.Sqrt(0.5), SlopeSlowdown.Uphill(-1f, 1f, 0.5f, 0f));
            Check("lengths ignored", 1f, SlopeSlowdown.Uphill(-0.2f, 0f, 3f, 0f));
            Check("standing still", 0f, SlopeSlowdown.Uphill(0f, 0f, 0.5f, 0f));
            Check("flat ground", 0f, SlopeSlowdown.Uphill(1f, 0f, 0f, 0f));
        }

        private static void Check(string name, float expected, float actual)
        {
            if (Math.Abs(expected - actual) < 1e-5f)
                return;
            s_failures++;
            Console.WriteLine($"FAILED {name}: expected {expected}, got {actual}");
        }
    }
}
