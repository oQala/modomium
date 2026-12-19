namespace Modomium.Features.ItemFlight
{
    /// <summary>
    /// Bounds of a flight, for the packets of the other players (external input) and for <see cref="FlyingItem"/>:
    /// a NaN or infinite point or duration would make a flight that never ends. Pure logic (tested).
    /// </summary>
    internal static class FlightLimits
    {
        /// <summary>
        /// Entries read from a packet. A sender lists one per item type and chest: beyond <c>MaxPerType</c> (20 at most)
        /// withdrawals of a type and <c>MaxInFlight</c> (200 at most) flights, nothing more is shown anyway.
        /// </summary>
        public const int MaxEntries = 256;
        /// <summary>Chest ↔ destination: chests are taken within <c>CraftFromChests.Range</c> (150 m at most) of the
        /// player, the destination is near her; beyond this, the point is made up.</summary>
        public const float MaxDistance = 300f;

        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static bool IsFinite(float x, float y, float z) => IsFinite(x) && IsFinite(y) && IsFinite(z);

        /// <summary>Offset between a chest and the point of a received flight: finite and within <see cref="MaxDistance"/>.</summary>
        public static bool WithinReach(float dx, float dy, float dz) =>
            IsFinite(dx, dy, dz) && dx * dx + dy * dy + dz * dz <= MaxDistance * MaxDistance;

        /// <summary>Entries to read for the count a packet announces; negative = unreadable packet.</summary>
        public static int EntriesToRead(int announced) => announced < 0 ? -1 : System.Math.Min(announced, MaxEntries);

        /// <summary>A flight ends: finite positive duration, finite non-negative delay.</summary>
        public static bool EndsInTime(float duration, float delay) =>
            IsFinite(duration) && duration > 0f && IsFinite(delay) && delay >= 0f;
    }
}
