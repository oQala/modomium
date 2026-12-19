namespace Modomium.Features.SharedSleep
{
    /// <summary>Fixed threshold of shared sleep (pure computation, tested in Modomium.Tests): half, rounded up.</summary>
    internal static class SleepQuorum
    {
        /// <summary>Sleepers needed: 1 out of 1 or 2, 2 out of 3 or 4, 3 out of 5 or 6…</summary>
        public static int Required(int total) => total <= 1 ? 1 : (total + 1) / 2;

        /// <summary>Threshold reached, with at least one real sleeper.</summary>
        public static bool IsReached(int sleepers, int total) => total > 0 && sleepers >= Required(total);
    }
}
