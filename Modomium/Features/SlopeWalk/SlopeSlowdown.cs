using System;

namespace Modomium.Features.SlopeWalk
{
    /// <summary>Pure computation of the uphill slowdown (no Unity nor Valheim, tested in Modomium.Tests).</summary>
    internal static class SlopeSlowdown
    {
        /// <summary>Slope in degrees from which the slowdown starts.</summary>
        public const float StartAngle = 20f;

        /// <summary>
        /// Uphill share of the movement, from 0 to 1: 1 straight up the slope, 0 across and downhill. The ground normal
        /// leans downhill, so going up = going against its horizontal component.
        /// </summary>
        public static float Uphill(float moveX, float moveZ, float normalX, float normalZ)
        {
            float moveLength = (float)Math.Sqrt(moveX * moveX + moveZ * moveZ);
            float normalLength = (float)Math.Sqrt(normalX * normalX + normalZ * normalZ);
            if (moveLength <= 0f || normalLength <= 0f)
                return 0f;
            return Clamp01(-(moveX * normalX + moveZ * normalZ) / (moveLength * normalLength));
        }

        /// <summary>Share of speed to remove, from 0 to 1: ramp from <see cref="StartAngle"/> to <paramref name="maxAngle"/>.</summary>
        public static float Target(float angle, float uphill, float maxAngle, float maxPercent)
        {
            float range = maxAngle - StartAngle;
            float ramp = range > 0f ? Clamp01((angle - StartAngle) / range) : (angle >= maxAngle ? 1f : 0f);
            return ramp * Clamp01(uphill) * Clamp01(maxPercent / 100f);
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
