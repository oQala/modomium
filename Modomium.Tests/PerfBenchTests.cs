using System;
using System.Collections.Generic;
using Modomium.Features.PerfBench;
using Modomium.Perf;

namespace Modomium.Tests
{
    /// <summary>Pure logic of the bench (PerfBench): durations, PlayerLoop attribution, cameras, block plan, cut gains,
    /// CSV, labels.</summary>
    internal static class PerfBenchTests
    {
        private static int s_failures;

        public static int Run()
        {
            Durations();
            Attribution();
            AttributionCancel();
            Cameras();
            Plan();
            Gains();
            Csv();
            Labels();
            Console.WriteLine(s_failures == 0 ? "PerfBench: all tests pass" : $"PerfBench: {s_failures} failure(s)");
            return s_failures;
        }

        private static void Durations()
        {
            var d = new DurationSamples();
            for (int i = 1; i <= 100; i++) d.Add(i);
            Near("mean 1..100", 50.5, d.Mean);
            Near("p50 1..100", 50, d.Percentile(0.5));
            Near("p95 1..100", 95, d.Percentile(0.95));
            Near("max 1..100", 100, d.Max);
            var small = new DurationSamples(10);
            for (int i = 20; i >= 1; i--) small.Add(i);
            Check("beyond capacity: counted", 20, small.Count);
            Near("beyond capacity: mean over all", 10.5, small.Mean);
            Near("beyond capacity: max of the kept ones", 20, small.Max);
            small.Clear();
            Near("cleared: 0", 0, small.Percentile(0.5));
        }

        /// <summary>Three probes, 1 tick = 1 ms; per frame: 2 ms, 1 ms of bench in probe 1, 2 ms, 5 ms.</summary>
        private static long Frame(LoopAttribution a, long t)
        {
            a.Arrive(0, t);
            a.Leave(t);
            a.Arrive(1, t + 2);
            a.Leave(t + 3);
            a.Arrive(2, t + 5);
            a.Leave(t + 5);
            return t + 10;
        }

        private static void Attribution()
        {
            var a = new LoopAttribution(3, 1000);
            a.Request(1, 2);
            long t = 0;
            for (int i = 0; i < 3; i++) t = Frame(a, t);
            Check("window not finished", true, a.Last == null);
            Check("end of window signalled", LoopAttribution.Signal.WindowEnded, a.Arrive(0, t));
            var w = a.Last;
            Check("window: frames", 2, w?.Frames ?? -1);
            if (w == null) return;
            Near("probe 0", 2, w.Ms(0));
            Near("probe 1 (bench excluded)", 2, w.Ms(1));
            Near("probe 2 (up to the next frame)", 5, w.Ms(2));
            Near("bench", 1, w.BenchMs);
            Near("mean frame", 10, w.FrameMean);
            Near("sum = frame", w.FrameMean, w.Ms(0) + w.Ms(1) + w.Ms(2) + w.BenchMs);
            Near("passes", 1, w.HitsPerFrame(1));
            Near("frame p95", 10, w.FrameMs.Percentile(0.95));
            Near("out of range", 0, w.Ms(7));
        }

        private static void AttributionCancel()
        {
            var a = new LoopAttribution(3, 1000);
            a.Request(0, 1);
            long t = Frame(a, 0);
            a.Cancel();
            t = Frame(a, t);
            t = Frame(a, t);
            Check("cancelled: nothing", true, a.Last == null);
            a.Request(0, 1);
            t = Frame(a, t);
            t = Frame(a, t);
            Check("requested again: finished", 1, a.Last?.Frames ?? -1);
        }

        private static void Cameras()
        {
            var c = new CameraTimeline { Active = true };
            c.Add(1, "game");
            c.Event(1, CameraTimeline.Kind.PreCull, 100, true, 5);
            c.Event(1, CameraTimeline.Kind.PreRender, 103, true, 5);
            c.Event(1, CameraTimeline.Kind.PostRender, 110, true, 5);
            c.Boundary(112);
            c.Add(2, "script");
            c.Event(2, CameraTimeline.Kind.PreCull, 200, false, 3);
            c.Event(2, CameraTimeline.Kind.PreRender, 201, false, 3);
            c.Event(2, CameraTimeline.Kind.PostRender, 205, false, 3);
            c.Boundary(250);
            var list = c.Snapshot();
            Check("cameras rendered", 2, list.Count);
            var game = list.Find(x => x.Name == "game");
            var script = list.Find(x => x.Name == "script");
            Check("culling", 3L, game.Cull);
            Check("submit", 7L, game.Draw);
            Check("image effects", 2L, game.Post);
            Check("where", 5, game.Where);
            Check("outside end-of-frame rendering: no effects", 0L, script.Post);
            Check("outside rendering: submit", 4L, script.Draw);
            c.Reset();
            c.Active = false;
            c.Event(1, CameraTimeline.Kind.PreCull, 300, true, 5);
            c.Boundary(310);
            Check("inactive: nothing", 0, c.Snapshot().Count);
        }

        private static void Plan()
        {
            var blocks = BenchPlan.CategoryBlocks(2, 2);
            Check("blocks", "-1,0,-1,0,-1,1,-1,1,-1", string.Join(",", blocks));
            Check("no category", 1, BenchPlan.CategoryBlocks(0).Count);
        }

        private static void Gains()
        {
            var blocks = new List<int> { -1, 0, -1, 0, -1 };
            var m = new List<BlockMetrics>
            {
                B(10, 3), B(8, 1), B(10.4, 3.2), B(8.2, 1.1), B(10, 3),
            };
            double sigma = CutStats.ReferenceSigma(blocks, m);
            Near("noise", 0.4 / Math.Sqrt(2), sigma);
            var g = CutStats.Compute(blocks, m, 0, sigma);
            Check("cycles", 2, g.Cycles);
            Near("frame gain", 2.1, g.Frame.Mean);
            Near("spread", 0.1, g.Frame.Spread);
            Near("wait gain", 2.05, g.Wait.Mean);
            Near("main thread gain", 0.05, g.Busy.Mean);
            Near("drift", 0.4, g.Drift);
            Near("margin", 2 * sigma * Math.Sqrt(0.75), g.Margin);
            Check("significant", true, g.Significant);
            Check("missing category", true, double.IsNaN(CutStats.Compute(blocks, m, 1, sigma).Frame.Mean));
            Near("overhead", 1.5, CutStats.Overhead(10, 11.6, 10.2));
            Check("noise without reference", true, double.IsNaN(CutStats.ReferenceSigma(new List<int> { -1 }, new List<BlockMetrics> { B(1, 0) })));
        }

        private static BlockMetrics B(double frame, double wait) => new BlockMetrics { Frame = frame, Wait = wait, Busy = frame - wait };

        private static void Csv()
        {
            Check("plain field", "abc", CsvTable.Field("abc"));
            Check("field with a comma", "\"a,b\"", CsvTable.Field("a,b"));
            Check("field with a quote", "\"x\"\"y\"", CsvTable.Field("x\"y"));
            Check("invariant number", "1.5", CsvTable.Number(1.5));
            Check("non-finite number", "", CsvTable.Number(double.NaN));
            var t = new CsvTable();
            t.Add("s", "e", "m", 2.25, "ms");
            Check("line", CsvTable.Header + "\ns,e,m,2.25,ms\n", t.ToString());
            Check("lines", 1, t.Rows);
        }

        private static void Labels()
        {
            Check("gloss", "Update scripts", LoopLabels.Gloss("Update.ScriptRunBehaviourUpdate"));
            Check("unknown gloss", "", LoopLabels.Gloss("Update.Unknown"));
            Check("phase", "PostLateUpdate", LoopLabels.Phase(LoopLabels.Render));
            Check("phase of a transition", "Update", LoopLabels.Phase(LoopLabels.AfterPrefix + "Update"));
            Check("index", 1, LoopLabels.IndexOf(new[] { "a", LoopLabels.Wait }, LoopLabels.Wait));
        }

        private static void Near(string name, double expected, double actual)
        {
            if (Math.Abs(expected - actual) < 1e-6) return;
            s_failures++;
            Console.WriteLine($"FAIL {name}: expected {expected}, got {actual}");
        }

        private static void Check<T>(string name, T expected, T actual)
        {
            if (Equals(expected, actual)) return;
            s_failures++;
            Console.WriteLine($"FAIL {name}: expected {expected}, got {actual}");
        }
    }
}
