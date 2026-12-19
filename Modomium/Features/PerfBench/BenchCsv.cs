namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Results in long CSV format (<see cref="CsvTable"/>) for scripts and agents. Sections: <c>run</c>,
    /// <c>context</c>, <c>loop</c> (per PlayerLoop label), <c>frame</c>, <c>camera</c>, <c>counter</c>,
    /// <c>census</c>, <c>block</c> (each block of the category phase), <c>category</c>, <c>scripts</c>,
    /// <c>method</c>, <c>monoupdaters</c>. Durations in ms per frame.
    /// </summary>
    internal static class BenchCsv
    {
        public static string Write(BenchResults r)
        {
            var t = new CsvTable();
            t.Add("run", "", "start", r.Started.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), "");
            t.Add("run", "", "duration", r.Seconds, "s");
            t.Add("run", "", "aborted", r.Aborted ?? "", "");
            foreach (string w in r.Warnings) t.Add("run", "", "warning", w, "");
            foreach (var kv in r.Context) t.Add("context", kv.Key, "value", kv.Value, "");
            if (r.Split != null) Split(t, r);
            if (r.Counters != null)
                foreach (var c in r.Counters)
                {
                    t.Add("counter", c.Name, "available", c.Valid ? "yes" : "no", "");
                    if (!c.Valid) continue;
                    t.Add("counter", c.Name, "mean", c.Mean, c.Unit);
                    t.Add("counter", c.Name, "max", c.Max, c.Unit);
                    t.Add("counter", c.Name, "nonzero_frames", c.NonZero, "frames");
                }
            if (r.Census != null)
                foreach (var row in r.Census) t.Add("census", row.Category, row.Measure, row.Value, "count");
            if (r.Categories != null) Categories(t, r);
            if (r.Scripts != null) Scripts(t, r.Scripts);
            return t.ToString();
        }

        private static void Split(CsvTable t, BenchResults r)
        {
            var w = r.Split;
            t.Add("frame", "", "frames", w.Frames, "frames");
            t.Add("frame", "", "mean", w.FrameMean, "ms");
            t.Add("frame", "", "p50", w.FrameMs.Percentile(0.5), "ms");
            t.Add("frame", "", "p95", w.FrameMs.Percentile(0.95), "ms");
            t.Add("frame", "", "p99", w.FrameMs.Percentile(0.99), "ms");
            t.Add("frame", "", "max", w.FrameMs.Max, "ms");
            t.Add("frame", "", "present_wait", w.Ms(r.WaitLabel), "ms");
            t.Add("frame", "", "main_busy", w.FrameMean - w.Ms(r.WaitLabel), "ms");
            t.Add("frame", "", "bench", w.BenchMs, "ms");
            for (int i = 0; i < r.Labels.Count; i++)
            {
                t.Add("loop", r.Labels[i], "ms", w.Ms(i), "ms");
                t.Add("loop", r.Labels[i], "passes", w.HitsPerFrame(i), "per_frame");
            }
            if (r.Cameras == null) return;
            double k = r.MsPerTick / System.Math.Max(1, w.Frames);
            foreach (var c in r.Cameras)
            {
                t.Add("camera", c.Name, "renders", (double)c.Renders / System.Math.Max(1, w.Frames), "per_frame");
                t.Add("camera", c.Name, "culling", c.Cull * k, "ms");
                t.Add("camera", c.Name, "submit", c.Draw * k, "ms");
                t.Add("camera", c.Name, "image_effects", c.Post * k, "ms");
                t.Add("camera", c.Name, "where", c.Where >= 0 && c.Where < r.Labels.Count ? r.Labels[c.Where] : "", "");
            }
        }

        private static void Categories(CsvTable t, BenchResults r)
        {
            t.Add("category", "", "block_noise", r.ReferenceSigma, "ms");
            t.Add("category", "", "blocks_redone", r.Retries, "blocks");
            for (int i = 0; r.Blocks != null && i < r.BlockMetrics.Count; i++)
            {
                int c = r.Blocks[i];
                string name = $"{i}:{(c == BenchPlan.Reference ? "reference" : r.Categories[c].Key)}";
                var m = r.BlockMetrics[i];
                t.Add("block", name, "frame", m.Frame, "ms");
                t.Add("block", name, "main_busy", m.Busy, "ms");
                t.Add("block", name, "wait", m.Wait, "ms");
                t.Add("block", name, "render", m.Render, "ms");
                t.Add("block", name, "p95", m.P95, "ms");
            }
            foreach (var c in r.Categories)
            {
                t.Add("category", c.Key, "label", c.Label, "");
                t.Add("category", c.Key, "means", c.Means, "");
                t.Add("category", c.Key, "objects", c.Count, "count");
                if (c.Gains == null) continue;
                t.Add("category", c.Key, "frame_gain", c.Gains.Frame.Mean, "ms");
                t.Add("category", c.Key, "margin_95", c.Gains.Margin, "ms");
                t.Add("category", c.Key, "main_busy_gain", c.Gains.Busy.Mean, "ms");
                t.Add("category", c.Key, "wait_gain", c.Gains.Wait.Mean, "ms");
                t.Add("category", c.Key, "render_gain", c.Gains.Render.Mean, "ms");
                t.Add("category", c.Key, "frame_spread", c.Gains.Frame.Spread, "ms");
                t.Add("category", c.Key, "reference_drift", c.Gains.Drift, "ms");
                t.Add("category", c.Key, "cycles", c.Gains.Cycles, "count");
            }
        }

        private static void Scripts(CsvTable t, ScriptResult s)
        {
            t.Add("scripts", "", "frames", s.Frames, "frames");
            t.Add("scripts", "", "timed_methods", s.Patched, "count");
            t.Add("scripts", "", "reference_before", s.RefBefore, "ms");
            t.Add("scripts", "", "timed_frame", s.Instrumented, "ms");
            t.Add("scripts", "", "reference_after", s.RefAfter, "ms");
            t.Add("scripts", "", "measured_overhead", s.MeasuredOverhead, "ms");
            t.Add("scripts", "", "call_overhead", s.CallCostUs, "us");
            t.Add("scripts", "", "calls", s.CallsPerFrame, "per_frame");
            t.Add("scripts", "", "estimated_overhead", s.EstimatedOverhead, "ms");
            foreach (var m in s.Methods)
            {
                string name = $"{m.Owner}|{m.Role}|{m.Name}";
                t.Add("method", name, "ms", m.Ms, "ms");
                t.Add("method", name, "calls", m.Calls, "per_frame");
            }
            foreach (var m in s.Scopes)
            {
                t.Add("monoupdaters", m.Name, "ms", m.Ms, "ms");
                t.Add("monoupdaters", m.Name, "calls", m.Calls, "per_frame");
            }
            foreach (string name in s.Transpiled) t.Add("scripts", name, "modomium_transpiler", "yes", "");
            foreach (string failure in s.Failures) t.Add("scripts", failure, "failed", "yes", "");
        }
    }
}
