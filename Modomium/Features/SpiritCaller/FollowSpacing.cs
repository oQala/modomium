using System;

namespace Modomium.Features.SpiritCaller
{
    internal enum SpacingMode { Approach, Hold, BackAway }

    /// <summary>
    /// Pure decisions of a summon that keeps its distance (no Unity nor Valheim, tested in Modomium.Tests). Horizontal
    /// plane: x and z, in metres.
    /// </summary>
    internal static class FollowSpacing
    {
        /// <summary>
        /// Gaps at which backing away starts and ends, from the player's centre: her body reaches 0.5 m, so it starts almost
        /// at contact. Closer than the distance to keep, the summon lets her come.
        /// </summary>
        public const float Contact = 0.8f, ContactEnd = 1.1f;

        /// <summary>Margins above the distance to keep: approaching ends, approaching starts.</summary>
        public const float ApproachEnd = 0.75f, ApproachStart = 1.5f;

        /// <summary>Height difference that does not count: slopes, steps.</summary>
        public const float FreeHeight = 1.5f;

        /// <summary>Speed (m/s) and alignment from which the player is heading for the summon.</summary>
        public const float HeadingSpeed = 1f, HeadingAlignment = 0.5f;

        /// <summary>Lateral offset (sine) under which the side already chosen is kept.</summary>
        private const float ClearSide = 0.15f;

        /// <summary>Share of the player's direction in a side step: the summon stays ahead of her while moving over.</summary>
        private const float ForwardShare = 0.4f;

        /// <summary>
        /// Next mode, with hysteresis: between two thresholds the summon stands still. <paramref name="gap"/>: to the
        /// player it follows; <paramref name="nearestGap"/>: to the nearest player, whoever she is. Catching up with the
        /// followed player comes first: it moves anyway, and must not be held back by someone standing on its way.
        /// </summary>
        public static SpacingMode Next(SpacingMode previous, float gap, float nearestGap, float distance)
        {
            if (gap > distance + (previous == SpacingMode.Approach ? ApproachEnd : ApproachStart))
                return SpacingMode.Approach;
            return nearestGap < (previous == SpacingMode.BackAway ? ContactEnd : Contact) ? SpacingMode.BackAway : SpacingMode.Hold;
        }

        /// <summary>
        /// Distance from a point to the edge of a capsule seen from above (axis of <paramref name="halfLength"/> on each
        /// side of the centre along the unit vector f), negative inside. A height difference beyond
        /// <see cref="FreeHeight"/> adds up (player on another floor).
        /// </summary>
        public static float Gap(float pointX, float pointZ, float centerX, float centerZ, float fX, float fZ,
            float halfLength, float radius, float heightDifference)
        {
            float x = pointX - centerX, z = pointZ - centerZ;
            float along = Math.Max(-halfLength, Math.Min(halfLength, x * fX + z * fZ));
            x -= along * fX;
            z -= along * fZ;
            float flat = (float)Math.Sqrt(x * x + z * z) - radius;
            float height = Math.Abs(heightDifference) - FreeHeight;
            if (height <= 0f)
                return flat;
            flat = Math.Max(0f, flat);
            return (float)Math.Sqrt(flat * flat + height * height);
        }

        /// <summary>
        /// Direction (unit vector) in which to leave. <paramref name="awayX"/>, <paramref name="awayZ"/>: unit vector from
        /// the player to the summon. If her velocity points at the summon, it steps to the side it is already on
        /// (<paramref name="side"/>, ±1, kept while the offset is too small to tell), otherwise it goes straight away
        /// (side 0). Returns true for a side step.
        /// </summary>
        public static bool Escape(float awayX, float awayZ, float velocityX, float velocityZ, ref int side,
            out float x, out float z)
        {
            x = awayX;
            z = awayZ;
            float speed = (float)Math.Sqrt(velocityX * velocityX + velocityZ * velocityZ);
            if (speed < HeadingSpeed || (velocityX * awayX + velocityZ * awayZ) / speed < HeadingAlignment)
            {
                side = 0;
                return false;
            }
            float vX = velocityX / speed, vZ = velocityZ / speed;
            float offset = vX * awayZ - vZ * awayX;
            if (Math.Abs(offset) > ClearSide || side == 0)
                side = offset < 0f ? -1 : 1;
            x = -vZ * side + vX * ForwardShare;
            z = vX * side + vZ * ForwardShare;
            float length = (float)Math.Sqrt(x * x + z * z);
            x /= length;
            z /= length;
            return true;
        }
    }
}
