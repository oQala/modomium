using System;
using System.Collections.Generic;

namespace Modomium.Features.PerfBench
{
    /// <summary>Measurements of a block (ms per frame, means): frame, main thread busy (frame − wait for the previous
    /// present), that wait, camera rendering on the main thread, 95th percentile of the frame.</summary>
    internal struct BlockMetrics
    {
        public double Frame, Busy, Wait, Render, P95;

        public static BlockMetrics From(LoopWindow window, int waitLabel, int renderLabel)
        {
            double wait = window.Ms(waitLabel);
            return new BlockMetrics
            {
                Frame = window.FrameMean, Wait = wait, Busy = window.FrameMean - wait,
                Render = window.Ms(renderLabel), P95 = window.FrameMs.Percentile(0.95),
            };
        }
    }

    /// <summary>Gain of a measurement: mean over the cycles, half-spread between cycles.</summary>
    internal struct Gain
    {
        public double Mean, Spread;
    }

    /// <summary>Gains of a cut category (mean reference of the two neighbouring blocks − cut).</summary>
    internal sealed class CutGains
    {
        public Gain Frame, Busy, Wait, Render;
        public int Cycles;
        /// <summary>Mean difference between the references framing a cut (ms, frame).</summary>
        public double Drift;
        /// <summary>Margin at about 95 % on the frame gain, from the reference noise.</summary>
        public double Margin;
        public bool Significant => Math.Abs(Frame.Mean) > Margin;
    }

    /// <summary>Statistics of the category phase and of the instrumentation overhead. Pure logic, tested.</summary>
    internal static class CutStats
    {
        /// <param name="blocks">Category of each block (<see cref="BenchPlan.Reference"/> for a reference).</param>
        /// <param name="sigma">Noise of a block (<see cref="ReferenceSigma"/>).</param>
        public static CutGains Compute(IReadOnlyList<int> blocks, IReadOnlyList<BlockMetrics> metrics, int category, double sigma)
        {
            var frame = new List<double>();
            var busy = new List<double>();
            var wait = new List<double>();
            var render = new List<double>();
            double drift = 0;
            for (int i = 1; i + 1 < blocks.Count; i++)
            {
                if (blocks[i] != category || blocks[i - 1] != BenchPlan.Reference || blocks[i + 1] != BenchPlan.Reference) continue;
                BlockMetrics before = metrics[i - 1], after = metrics[i + 1], cut = metrics[i];
                frame.Add((before.Frame + after.Frame) / 2 - cut.Frame);
                busy.Add((before.Busy + after.Busy) / 2 - cut.Busy);
                wait.Add((before.Wait + after.Wait) / 2 - cut.Wait);
                render.Add((before.Render + after.Render) / 2 - cut.Render);
                drift += Math.Abs(after.Frame - before.Frame);
            }
            int n = frame.Count;
            return new CutGains
            {
                Frame = Summarize(frame), Busy = Summarize(busy), Wait = Summarize(wait), Render = Summarize(render),
                Cycles = n, Drift = n == 0 ? 0 : drift / n, Margin = n == 0 ? double.NaN : 2 * sigma * Math.Sqrt(1.5 / n),
            };
        }

        /// <summary>
        /// Noise of a block mean (ms, frame): root mean square of the differences between successive references,
        /// divided by √2 (drift included, hence a cautious estimate). NaN with fewer than two references.
        /// </summary>
        public static double ReferenceSigma(IReadOnlyList<int> blocks, IReadOnlyList<BlockMetrics> metrics)
        {
            double sum = 0;
            int n = 0, previous = -1;
            for (int i = 0; i < blocks.Count; i++)
            {
                if (blocks[i] != BenchPlan.Reference) continue;
                if (previous >= 0)
                {
                    double d = metrics[i].Frame - metrics[previous].Frame;
                    sum += d * d;
                    n++;
                }
                previous = i;
            }
            return n == 0 ? double.NaN : Math.Sqrt(sum / n) / Math.Sqrt(2);
        }

        /// <summary>Measured overhead of an instrumentation: instrumented frame − mean of the references framing it.</summary>
        public static double Overhead(double before, double instrumented, double after) => instrumented - (before + after) / 2;

        private static Gain Summarize(List<double> values)
        {
            if (values.Count == 0) return new Gain { Mean = double.NaN, Spread = double.NaN };
            double sum = 0, min = double.MaxValue, max = double.MinValue;
            foreach (double v in values)
            {
                sum += v;
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }
            return new Gain { Mean = sum / values.Count, Spread = (max - min) / 2 };
        }
    }
}
