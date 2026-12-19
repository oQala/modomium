using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Course of a run, one step per frame (iterator driven by <see cref="BenchRunner"/>): wait for the console to
    /// close, countdown, census and probe installation, warm-up, main thread split with the counters, then categories
    /// (<see cref="CategoryPhase"/>) and scripts (<see cref="ScriptPhase"/>).
    /// </summary>
    internal static class BenchSequence
    {
        public static IEnumerable<object> Steps(BenchSession session)
        {
            bool told = false;
            while (Console.IsVisible())
            {
                if (!told) PerfBenchCommand.Say("Bench ready: close the console to start", false);
                told = true;
                yield return null;
            }
            foreach (var step in Countdown(session)) yield return step;
            Prepare(session);
            yield return null;
            for (int i = 0; i < BenchPlan.WarmupFrames; i++) yield return null;
            foreach (var step in Split(session)) yield return step;
            foreach (var step in CategoryPhase.Run(session)) yield return step;
            foreach (var step in ScriptPhase.Run(session)) yield return step;
        }

        private static IEnumerable<object> Countdown(BenchSession session)
        {
            const int maxCategories = 18;  // before the census: upper bound
            float frameMs = Mathf.Max(5f, Time.smoothDeltaTime * 1000f);
            int minutes = Mathf.CeilToInt(BenchPlan.TotalFrames(maxCategories) * frameMs / 60000f);
            PerfBenchCommand.Say($"Modomium bench in {BenchPlan.CountdownSeconds:0} s: stop moving (about {minutes} min, "
                + "a few hitches at the start and near the end)", true);
            float end = Time.unscaledTime + BenchPlan.CountdownSeconds;
            while (Time.unscaledTime < end) yield return null;
            session.Results.Started = System.DateTime.Now;
        }

        private static void Prepare(BenchSession session)
        {
            session.Phase = "census";
            session.Census = SceneCensus.Take();
            session.Cuts = BenchCategories.Build(session.Census);
            session.Results.Census = BenchCategories.Rows(session.Census);
            session.Results.Context.AddRange(BenchContext.Capture(session.Census.MainCamera));
            session.InstallProbes();
            session.Counters = new BenchCounters();
            session.Counters.Start();
            session.Results.AvailableCounters = session.Counters.Available;
        }

        private static IEnumerable<object> Split(BenchSession session)
        {
            session.Phase = "split";
            PerfBenchCommand.Say("Bench: main thread split", false);
            session.SampleCounters = true;
            foreach (var step in session.Measure(0, BenchPlan.SplitFrames)) yield return step;
            session.SampleCounters = false;
            var results = session.Results;
            results.Split = session.Probes.Attribution.Last;
            results.Cameras = session.Probes.Cameras.Snapshot();
            results.Counters = session.Counters.Results();
            session.Counters.Dispose();
        }
    }
}
