using System.Collections.Generic;
using System.Linq;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Category phase: alternating reference / cut blocks (<see cref="BenchPlan.CategoryBlocks"/>), each one settled
    /// then measured; the cut is given back at the end of each block and during a pause. Gains computed at the end, or
    /// on the blocks done if the bench stops earlier (<see cref="Summarize"/>).
    /// </summary>
    internal static class CategoryPhase
    {
        public static IEnumerable<object> Run(BenchSession session)
        {
            var results = session.Results;
            var cuts = session.Cuts;
            results.Categories = cuts.Select(c => new CategoryResult { Key = c.Key, Label = c.Label, Means = c.Means, Count = c.Count }).ToList();
            results.Blocks = BenchPlan.CategoryBlocks(cuts.Count);
            results.BlockMetrics = new List<BlockMetrics>();
            int previous = BenchPlan.Reference;
            foreach (int block in results.Blocks)
            {
                var cut = block == BenchPlan.Reference ? null : cuts[block];
                if (cut != null && block != previous)
                {
                    session.Phase = $"category {block + 1}/{cuts.Count} ({cut.Key})";
                    PerfBenchCommand.Say($"Bench: {cut.Label} ({block + 1}/{cuts.Count})", false);
                }
                if (cut != null) previous = block;
                session.ApplyCut(cut);
                foreach (var step in session.Measure(BenchPlan.SettleFrames, BenchPlan.BlockFrames,
                             session.RestoreCut, () => session.ApplyCut(cut)))
                    yield return step;
                session.RestoreCut();
                results.BlockMetrics.Add(BlockMetrics.From(session.Probes.Attribution.Last, results.WaitLabel, results.RenderLabel));
            }
            Summarize(results);
        }

        /// <summary>Category gains from the measured blocks (a category without a complete block keeps NaN gains).</summary>
        public static void Summarize(BenchResults results)
        {
            if (results.Categories == null || results.BlockMetrics == null) return;
            var blocks = results.Blocks.Take(results.BlockMetrics.Count).ToList();
            results.ReferenceSigma = CutStats.ReferenceSigma(blocks, results.BlockMetrics);
            for (int c = 0; c < results.Categories.Count; c++)
                results.Categories[c].Gains = CutStats.Compute(blocks, results.BlockMetrics, c, results.ReferenceSigma);
        }
    }
}
