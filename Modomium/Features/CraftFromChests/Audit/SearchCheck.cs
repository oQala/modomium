using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>
    /// With the audit on, checks and measures the shortcuts of the search against the plain way of doing it: the
    /// container registry against a scan of every piece (once a minute), the stock index against the inventories
    /// themselves (one count out of <see cref="CountInterval"/>). A difference is an error of the audit. The time spent
    /// here is kept out of the timings.
    /// </summary>
    internal static class SearchCheck
    {
        private const float ScanSeconds = 60f;
        /// <summary>Prime, so as not to fall on the same ingredient of a recipe every time.</summary>
        private const int CountInterval = 97;

        private static float s_nextScan;
        private static int s_counts;

        /// <summary>
        /// Just after a rebuild that took <paramref name="spent"/> ticks and found <paramref name="chests"/>. The scan
        /// comes second, with the chests already in the processor's cache: the comparison is in its favour.
        /// </summary>
        public static void Scan(Vector3 center, float range, List<Container> chests, long spent)
        {
            if (!ChestAudit.Active || Time.time < s_nextScan) return;
            s_nextScan = Time.time + ScanSeconds;
            long start = Stopwatch.GetTimestamp();
            var expected = new List<Container>();
            int inRange = ChestSearch.FindAmongPieces(center, range, expected);
            long scan = Stopwatch.GetTimestamp() - start;
            ChestAudit.Scanned(SearchTimings.Microseconds(spent), SearchTimings.Microseconds(scan), Piece.s_allPieces.Count, inRange,
                chests.Count, new ListDifference<Container>(expected, chests));
            SearchTimings.Exclude(Stopwatch.GetTimestamp() - start);
        }

        /// <summary>Right after a count of <paramref name="name"/> in <paramref name="chests"/>.</summary>
        public static void Count(List<Container> chests, StockIndex index, string name, int quality)
        {
            if (!ChestAudit.Active || ++s_counts % CountInterval != 0) return;
            long start = Stopwatch.GetTimestamp();
            int indexed = index.Count(name, quality);
            long middle = Stopwatch.GetTimestamp();
            int direct = 0;
            foreach (Container chest in chests) direct += chest.GetInventory().CountItems(name, quality);
            SearchTimings.Sampled(middle - start, Stopwatch.GetTimestamp() - middle);
            if (indexed == direct) return;
            ChestAudit.Miscounted(name, quality, indexed, direct);
            index.Invalidate();  // one report per fault, not one per sample
        }
    }
}
