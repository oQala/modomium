using System;
using Modomium.Features.SpiritCaller;

namespace Modomium.Tests
{
    /// <summary>Decisions of <see cref="FollowSpacing"/>, distance to keep 3 m.</summary>
    internal static class FollowSpacingTests
    {
        private static int s_failures;

        public static int Run()
        {
            RunModes();
            RunGap();
            RunEscape();
            Console.WriteLine(s_failures == 0 ? "FollowSpacing: all tests pass" : $"FollowSpacing: failures: {s_failures}");
            return s_failures;
        }

        private static void RunModes()
        {
            Mode("far away", SpacingMode.Approach, SpacingMode.Hold, 10f);
            Mode("approach goes on inside the band", SpacingMode.Approach, SpacingMode.Approach, 4f);
            Mode("approach ends before the distance", SpacingMode.Hold, SpacingMode.Approach, 3.7f);
            Mode("standing still inside the band", SpacingMode.Hold, SpacingMode.Hold, 4.4f);
            Mode("standing still at the distance", SpacingMode.Hold, SpacingMode.Hold, 3f);
            Mode("lets the player come close", SpacingMode.Hold, SpacingMode.Hold, 1f);
            Mode("player close while approaching", SpacingMode.Hold, SpacingMode.Approach, 1f);
            Mode("contact", SpacingMode.BackAway, SpacingMode.Hold, 0.7f);
            Mode("contact while approaching", SpacingMode.BackAway, SpacingMode.Approach, 0.7f);
            Mode("backing away goes on just past contact", SpacingMode.BackAway, SpacingMode.BackAway, 1f);
            Mode("backing away ends", SpacingMode.Hold, SpacingMode.BackAway, 1.2f);
            Mode("player gone while backing away", SpacingMode.Approach, SpacingMode.BackAway, 5f);
            Mode("another player in contact", SpacingMode.BackAway, SpacingMode.Hold, 3f, 0.7f);
            Mode("another player just past contact", SpacingMode.BackAway, SpacingMode.BackAway, 3f, 1f);
            Mode("another player close", SpacingMode.Hold, SpacingMode.Hold, 3f, 1f);
            Mode("another player on the way to a far one", SpacingMode.Approach, SpacingMode.Approach, 4f, 0.7f);
            Mode("pushed too far from the followed player", SpacingMode.Approach, SpacingMode.BackAway, 5f, 0.7f);
        }

        private static void RunGap()
        {
            // Bear lying along z: axis 0.4 m on each side, radius 1.3.
            Check("in front", 3f, FollowSpacing.Gap(0f, 4.7f, 0f, 0f, 0f, 1f, 0.4f, 1.3f, 0f));
            Check("on the side", 3f, FollowSpacing.Gap(4.3f, 0f, 0f, 0f, 0f, 1f, 0.4f, 1.3f, 0f));
            Check("off-centre body", 3f, FollowSpacing.Gap(10f, 6.7f, 10f, 2f, 0f, 1f, 0.4f, 1.3f, 0f));
            Check("inside", -1.3f, FollowSpacing.Gap(0f, 0.2f, 0f, 0f, 0f, 1f, 0.4f, 1.3f, 0f));
            Check("standing capsule", 2f, FollowSpacing.Gap(2.5f, 0f, 0f, 0f, 0f, 1f, 0f, 0.5f, 0f));
            Check("small step ignored", 2f, FollowSpacing.Gap(2.5f, 0f, 0f, 0f, 0f, 1f, 0f, 0.5f, -1.5f));
            Check("another floor", 3f, FollowSpacing.Gap(0f, 0f, 0f, 0f, 0f, 1f, 0f, 0.5f, 4.5f));
            Check("height and distance", 5f, FollowSpacing.Gap(3.5f, 0f, 0f, 0f, 0f, 1f, 0f, 0.5f, 5.5f));
        }

        private static void RunEscape()
        {
            // Summon in front of the player, toward +z.
            int side = 1;
            Check("player still: no side step", 0f, FollowSpacing.Escape(0f, 1f, 0f, 0f, ref side, out float x, out float z) ? 1f : 0f);
            Check("player still: straight away", 1f, z);
            Check("player still: side forgotten", 0f, side);
            FollowSpacing.Escape(0f, 1f, 0f, -4f, ref side, out x, out z);
            Check("player leaving: straight away", 1f, z);

            Check("player coming: side step", 1f, FollowSpacing.Escape(0.6f, 0.8f, 0f, 4f, ref side, out x, out z) ? 1f : 0f);
            Check("steps to the side it is on (+x)", 1f, x > 0.9f ? 1f : 0f);
            Check("stays ahead", 1f, z > 0f ? 1f : 0f);
            Check("unit vector", 1f, x * x + z * z);
            int right = side;
            FollowSpacing.Escape(-0.1f, 0.995f, 0f, 4f, ref side, out x, out z);
            Check("tiny offset: same side kept", right, side);
            FollowSpacing.Escape(-0.6f, 0.8f, 0f, 4f, ref side, out x, out z);
            Check("steps to the side it is on (-x)", 1f, x < -0.9f ? 1f : 0f);
            side = 0;
            FollowSpacing.Escape(0f, 1f, 0f, 4f, ref side, out x, out z);
            Check("dead ahead: a side is chosen", 1f, Math.Abs(side));
        }

        private static void Mode(string name, SpacingMode expected, SpacingMode previous, float gap) =>
            Mode(name, expected, previous, gap, gap);

        private static void Mode(string name, SpacingMode expected, SpacingMode previous, float gap, float nearestGap)
        {
            SpacingMode actual = FollowSpacing.Next(previous, gap, nearestGap, 3f);
            if (actual == expected)
                return;
            s_failures++;
            Console.WriteLine($"FAILED {name}: expected {expected}, got {actual}");
        }

        private static void Check(string name, float expected, float actual)
        {
            if (Math.Abs(expected - actual) < 1e-4f)
                return;
            s_failures++;
            Console.WriteLine($"FAILED {name}: expected {expected}, got {actual}");
        }
    }
}
