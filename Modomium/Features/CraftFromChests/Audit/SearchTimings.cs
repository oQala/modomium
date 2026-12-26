using System;
using System.Diagnostics;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>
    /// Time spent looking for chests and counting their items, summed up once a minute in the audit file. A count includes
    /// the search it triggers, a search the rebuild of its list. Costs one test per call with the audit off.
    /// </summary>
    internal static class SearchTimings
    {
        private struct Tally
        {
            public int Calls;
            public long Ticks;
            public long Longest;

            public void Add(long ticks)
            {
                Calls++;
                Ticks += ticks;
                Longest = Math.Max(Longest, ticks);
            }

            /// <summary>"<paramref name="calls"/>=… <paramref name="name"/>_us=… <paramref name="name"/>_max_us=…"</summary>
            public void Write(AuditLine line, string calls, string name) =>
                line.Add(calls, Calls).Add(name + "_us", (long)Microseconds(Ticks)).Add(name + "_max_us", (long)Microseconds(Longest));
        }

        private static Tally s_finds;
        private static Tally s_rebuilds;
        private static Tally s_counts;
        private static Tally s_indexings;
        private static Tally s_indexSamples;
        private static Tally s_directSamples;
        private static long s_containers;
        private static long s_inRange;
        private static long s_kept;
        private static int s_firstFrame;
        /// <summary>Time spent by the checks (<see cref="SearchCheck"/>), taken out of the measurement they run in.</summary>
        private static long s_excluded;

        /// <summary>To pass to the method that ends the measurement; 0 with the audit off.</summary>
        public static long Start() => ChestAudit.Active ? Now : 0L;

        private static long Now => Stopwatch.GetTimestamp() - s_excluded;

        public static void Exclude(long ticks) => s_excluded += ticks;

        /// <summary>Whole search: list rebuilt if needed, contents checked.</summary>
        public static void Found(long start) => Add(ref s_finds, start);

        /// <summary>Returns the time spent (0 with the audit off).</summary>
        /// <param name="containers">Containers noted (<see cref="ContainerRegistry"/>).</param>
        /// <param name="inRange">Those within range, examined one by one.</param>
        /// <param name="kept">Usable chests.</param>
        public static long Rebuilt(long start, int containers, int inRange, int kept)
        {
            if (start == 0L) return 0L;
            s_containers += containers;
            s_inRange += inRange;
            s_kept += kept;
            return Add(ref s_rebuilds, start);
        }

        public static void Counted(long start) => Add(ref s_counts, start);

        /// <summary>Contents of all the chests added up again.</summary>
        public static void Indexed(long start) => Add(ref s_indexings, start);

        /// <summary>The same count both ways, the search left aside.</summary>
        public static void Sampled(long index, long direct)
        {
            s_indexSamples.Add(index);
            s_directSamples.Add(direct);
        }

        private static long Add(ref Tally tally, long start)
        {
            if (start == 0L) return 0L;
            long ticks = Now - start;
            tally.Add(ticks);
            return ticks;
        }

        /// <summary>Summary since the previous one, null if nothing was searched.</summary>
        public static AuditLine TakeSummary(int frame)
        {
            AuditLine line = null;
            if (s_finds.Calls > 0)
            {
                line = new AuditLine("timing").Add("frames", frame - s_firstFrame);
                s_finds.Write(line, "finds", "find");
                s_rebuilds.Write(line, "rebuilds", "rebuild");
                s_counts.Write(line, "counts", "count");
                s_indexings.Write(line, "indexings", "indexing");
                line.Add("containers", Mean(s_containers)).Add("containers_in_range", Mean(s_inRange)).Add("chests", Mean(s_kept))
                    .Add("samples", s_indexSamples.Calls).Add("sample_index_us", Microseconds(s_indexSamples.Ticks))
                    .Add("sample_direct_us", Microseconds(s_directSamples.Ticks));
            }
            Reset(frame);
            return line;
        }

        private static void Reset(int frame)
        {
            s_finds = s_rebuilds = s_counts = s_indexings = s_indexSamples = s_directSamples = default;
            s_containers = s_inRange = s_kept = 0L;
            s_firstFrame = frame;
        }

        private static long Mean(long total) => s_rebuilds.Calls == 0 ? 0L : total / s_rebuilds.Calls;

        public static double Microseconds(long ticks) => ticks * 1e6 / Stopwatch.Frequency;
    }
}
