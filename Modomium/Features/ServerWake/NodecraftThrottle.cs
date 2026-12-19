using System;
using System.Diagnostics;
using System.Threading;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Global pause of Nodecraft calls after an HTTP 429 (Cloudflare rate limiting): a single "next call allowed" time
    /// for all calls, honoured by <see cref="NodecraftClient"/>, the badges and the wake-up session. Any thread. Pure
    /// logic, tested in Modomium.Tests.
    /// </summary>
    internal static class NodecraftThrottle
    {
        private static readonly Stopwatch s_clock = Stopwatch.StartNew();
        private static long s_resumeAtMs;

        /// <summary>Seconds left before the next allowed call (0: no pause).</summary>
        public static int SecondsLeft
        {
            get
            {
                long left = Interlocked.Read(ref s_resumeAtMs) - s_clock.ElapsedMilliseconds;
                return left <= 0 ? 0 : (int)Math.Ceiling(left / 1000.0);
            }
        }

        public static bool IsPaused => SecondsLeft > 0;

        /// <summary>Suspends calls for <paramref name="seconds"/> s (a longer pause already running is kept).</summary>
        public static void Pause(int seconds)
        {
            long wanted = s_clock.ElapsedMilliseconds + seconds * 1000L;
            long current;
            do
            {
                current = Interlocked.Read(ref s_resumeAtMs);
                if (current >= wanted)
                    return;
            }
            while (Interlocked.CompareExchange(ref s_resumeAtMs, wanted, current) != current);
        }
    }
}
