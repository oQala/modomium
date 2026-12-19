using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Modomium.Features.PerfBench
{
    /// <summary>Text report of a bench run (readable, ms per frame in invariant culture). Sections of phases not done
    /// are left out; the limits of each measurement are recalled at the end of the report.</summary>
    internal static class BenchReport
    {
        public static string Text(BenchResults r)
        {
            var s = new StringBuilder();
            s.Append($"Modomium performance bench — {r.Started.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} — {F(r.Seconds, "0")} s — ")
                .AppendLine(r.Aborted == null ? "complete run" : "ABORTED: " + r.Aborted);
            s.AppendLine("All durations are means in ms per frame on the main thread, unless stated otherwise.");
            if (r.Warnings.Count > 0)
            {
                Title(s, "Warnings");
                foreach (string w in r.Warnings) s.AppendLine("- " + w);
            }
            Title(s, "Context");
            foreach (var kv in r.Context) s.AppendLine($"{kv.Key}: {kv.Value}");
            if (r.Split != null) Split(s, r);
            if (r.Counters != null) Counters(s, r.Counters);
            if (r.Census != null) Census(s, r.Census);
            if (r.Categories != null) Categories(s, r);
            if (r.Scripts != null) BenchReportScripts.Append(s, r.Scripts);
            Title(s, "What these measurements prove or not");
            s.Append(Limits);
            return s.ToString();
        }

        private static void Split(StringBuilder s, BenchResults r)
        {
            var w = r.Split;
            Title(s, $"Main thread split ({w.Frames} frames)");
            double frame = w.FrameMean, wait = w.Ms(r.WaitLabel);
            s.AppendLine($"frame: mean {F(frame)} ({F(1000 / frame, "0")} fps), p50 {F(w.FrameMs.Percentile(0.5))}, "
                + $"p95 {F(w.FrameMs.Percentile(0.95))}, p99 {F(w.FrameMs.Percentile(0.99))}, max {F(w.FrameMs.Max)}");
            s.AppendLine($"wait for the previous present: {F(wait)}; main thread busy (frame − wait): {F(frame - wait)}");
            s.AppendLine("verdict (inferred): " + Verdict(frame, wait));
            s.AppendLine();
            s.AppendLine("per phase:");
            foreach (var group in r.Labels.Select((label, i) => (label, i)).GroupBy(x => LoopLabels.Phase(x.label)))
                s.AppendLine($"  {group.Key,-28} {F(group.Sum(x => w.Ms(x.i)), "0.00"),8}");
            s.AppendLine($"  {"bench probes and cuts",-28} {F(w.BenchMs),8}");
            s.AppendLine();
            s.AppendLine("detail (≥ 0.02 ms; passes per frame if not 1):");
            double attributed = 0, unattributed = 0;
            for (int i = 0; i < r.Labels.Count; i++)
            {
                double ms = w.Ms(i);
                string label = r.Labels[i];
                if (label == LoopLabels.BetweenFrames || label.StartsWith(LoopLabels.AfterPrefix, StringComparison.Ordinal)) unattributed += ms;
                else attributed += ms;
                if (ms < 0.02) continue;
                double hits = w.HitsPerFrame(i);
                string times = Math.Abs(hits - 1) > 0.01 ? $" ×{F(hits, "0.##")}" : "";
                s.AppendLine($"  {label,-58} {F(ms),8}{times}  {LoopLabels.Gloss(label)}");
            }
            s.AppendLine($"sum: subsystems {F(attributed)} + transitions and between frames (unattributed) {F(unattributed)} "
                + $"+ bench {F(w.BenchMs)} = {F(attributed + unattributed + w.BenchMs)} (frame {F(frame)})");
            s.AppendLine($"cuts applied around: {r.RenderWindow}");
            Cameras(s, r);
        }

        private static string Verdict(double frame, double wait)
        {
            if (wait > 0.15 * frame)
                return $"the main thread waits {F(wait)} ms per frame: render thread or GPU bound (~{F(frame)} ms per frame on their side)";
            if (wait > 0.5)
                return "short wait: both threads are close, the main thread limits by a small margin";
            return "the main thread limits (almost no wait for the present)";
        }

        private static void Cameras(StringBuilder s, BenchResults r)
        {
            if (r.Cameras == null || r.Cameras.Count == 0) return;
            int frames = Math.Max(1, r.Split.Frames);
            s.AppendLine();
            s.AppendLine("cameras (culling, submit including shadows, image effects; effects only during FinishFrameRendering):");
            s.AppendLine($"  {"camera",-28} {"renders",7} {"culling",8} {"submit",8} {"effects",8} {"total",8}  where");
            foreach (var c in r.Cameras.OrderByDescending(c => c.Cull + c.Draw + c.Post))
            {
                double k = r.MsPerTick / frames;
                string where = c.Where >= 0 && c.Where < r.Labels.Count ? r.Labels[c.Where] : "?";
                s.AppendLine($"  {Cut(c.Name, 28),-28} {F((double)c.Renders / frames, "0.##"),7} {F(c.Cull * k),8} {F(c.Draw * k),8} "
                    + $"{F(c.Post * k),8} {F((c.Cull + c.Draw + c.Post) * k),8}  {where}");
            }
        }

        private static void Counters(StringBuilder s, List<CounterResult> counters)
        {
            Title(s, "Unity counters (ProfilerRecorder, mean per frame of the split)");
            foreach (var c in counters)
            {
                string value = !c.Valid ? "not in this build"
                    : c.NonZero == 0 ? $"always 0 over {c.Samples} frames (not fed in this build?)"
                    : $"{F(c.Mean, "0.##")} {c.Unit} (max {F(c.Max, "0.##")}, {c.NonZero}/{c.Samples} nonzero frames)";
                s.AppendLine($"  {c.Name,-36} {value}");
            }
        }

        private static void Census(StringBuilder s, List<CensusRow> rows)
        {
            Title(s, "Scene census (at the start of the bench; visible = seen by a camera or its shadows on the last frame)");
            foreach (var group in rows.GroupBy(row => row.Category))
                s.AppendLine($"  {group.Key,-20} " + string.Join(", ", group.Select(row => $"{row.Measure} {F(row.Value, "0")}")));
        }

        private static void Categories(StringBuilder s, BenchResults r)
        {
            Title(s, "Categories cut in turn (gain = mean of the two neighbouring references − cut)");
            s.AppendLine($"block noise (successive references): {F(r.ReferenceSigma)} ms; blocks redone (focus, console): {r.Retries}");
            s.AppendLine("frame gain ± margin at ~95 %; main = main thread busy, wait = wait for the present "
                + "(less wait = work taken off the render thread or the GPU), render = FinishFrameRendering.");
            s.AppendLine($"  {"category",-44} {"objects",7} {"frame",14} {"main",9} {"wait",8} {"render",8} {"spread",8} {"drift",7}");
            foreach (var c in r.Categories)
            {
                var g = c.Gains;
                if (g == null) continue;
                string frame = $"{F(g.Frame.Mean)}±{F(g.Margin)}{(g.Significant ? "" : "?")}";
                s.AppendLine($"  {Cut(c.Label, 44),-44} {c.Count,7} {frame,14} {F(g.Busy.Mean),9} {F(g.Wait.Mean),8} "
                    + $"{F(g.Render.Mean),8} {F(g.Frame.Spread),8} {F(g.Drift),7}");
            }
            s.AppendLine("\"?\": gain below the margin, not significant. How each cut is made:");
            foreach (var c in r.Categories) s.AppendLine($"  {c.Key}: {c.Means}");
        }

        public static void Title(StringBuilder s, string title)
        {
            s.AppendLine();
            s.AppendLine("== " + title + " ==");
        }

        public static string F(double value, string format = "0.00")
            => double.IsNaN(value) || double.IsInfinity(value) ? "n/a" : value.ToString(format, CultureInfo.InvariantCulture);

        private static string Cut(string text, int width) => text.Length <= width ? text : text.Substring(0, width - 1) + "…";

        private const string Limits =
            "- Split: main thread wall time between two PlayerLoop probes. A wait for the render thread in the middle "
            + "of a subsystem (command queue full during FinishFrameRendering) stays counted there: only the wait for "
            + "the previous present is isolated. The render thread and the GPU are not measured (Frame Timing Stats "
            + "missing from the build): their load is inferred from that wait.\n"
            + "- Cameras: submit = preparing and sending commands on the main thread, shadows included; execution on "
            + "the render thread and the GPU is not included.\n"
            + "- Categories: effect of a display cut on the frame, not additive (cuts overlap, e.g. shadows). Simulation "
            + "(particles, animation, AI, physics) goes on: only rendering is removed. Objects that appeared after the "
            + "census are not cut.\n"
            + "- Scripts: inclusive times, inflated by the timing overhead (see that section); a Modomium patch also "
            + "counts in the method that carries it; a transpiler cannot be separated from its method.\n";
    }
}
