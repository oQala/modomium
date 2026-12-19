using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Script phase: reference without timers, calibration, timers installed over several frames (<see cref="ScriptTimer"/>),
    /// measurement (counters read at the exact bounds of the window, inside the probes), removal over several frames,
    /// reference after. The measured overhead is the timed frame minus the mean of the two references.
    /// </summary>
    internal static class ScriptPhase
    {
        public static IEnumerable<object> Run(BenchSession session)
        {
            var result = new ScriptResult();
            session.Results.Scripts = result;
            session.Phase = "scripts (reference)";
            PerfBenchCommand.Say("Bench: scripts, reference", false);
            foreach (var step in session.Measure(BenchPlan.ScriptSettleFrames, BenchPlan.ScriptRefFrames)) yield return step;
            result.RefBefore = session.Probes.Attribution.Last.FrameMean;

            session.Phase = "scripts (installing timers)";
            var targets = ScriptTargets.Find(typeof(Plugin).Assembly.GetName().Name, result.Transpiled);
            result.Targets = targets.Count;
            ScriptTimer.Prepare(targets);
            try { result.CallCostUs = ScriptTimer.CalibrateMicroseconds(); }
            catch (Exception e) { result.Failures.Add($"calibration: {e.GetType().Name} {e.Message}"); }
            PerfBenchCommand.Say($"Bench: timing {targets.Count} methods (hitches)", false);
            int next = 0;
            while (next < targets.Count)
            {
                next = ScriptTimer.PatchSome(targets, next, BenchPlan.PatchesPerFrame);
                yield return null;
            }
            ScriptTimer.PatchScopes();
            result.Patched = ScriptTimer.Patched;

            foreach (var step in Instrumented(session, targets, result)) yield return step;

            session.Phase = "scripts (removing timers)";
            while (!ScriptTimer.UnpatchSome(BenchPlan.PatchesPerFrame)) yield return null;
            session.Phase = "scripts (reference after)";
            foreach (var step in session.Measure(BenchPlan.ScriptSettleFrames, BenchPlan.ScriptRefFrames)) yield return step;
            result.RefAfter = session.Probes.Attribution.Last.FrameMean;
        }

        private static IEnumerable<object> Instrumented(BenchSession session, List<ScriptTarget> targets, ScriptResult result)
        {
            session.Phase = "scripts (measurement)";
            ScriptSnapshot start = null, end = null;
            session.Probes.WindowStarted = () => start = ScriptTimer.Snapshot();
            session.Probes.WindowEnded = () => end = ScriptTimer.Snapshot();
            try
            {
                foreach (var step in session.Measure(BenchPlan.ScriptSettleFrames, BenchPlan.ScriptFrames)) yield return step;
            }
            finally
            {
                session.Probes.WindowStarted = session.Probes.WindowEnded = null;
            }
            var window = session.Probes.Attribution.Last;
            result.Instrumented = window.FrameMean;
            result.Frames = window.Frames;
            result.Unmatched = ScriptTimer.Unmatched;
            result.Failures.AddRange(ScriptTimer.Failures);
            Fill(result, targets, start, end, window.Frames);
        }

        private static void Fill(ScriptResult result, List<ScriptTarget> targets, ScriptSnapshot start, ScriptSnapshot end, int frames)
        {
            double k = 1000.0 / Stopwatch.Frequency / Math.Max(1, frames);
            for (int i = 0; i < targets.Count; i++)
                result.Methods.Add(new ScriptRow
                {
                    Name = targets[i].Name, Owner = targets[i].Owner, Role = targets[i].Role,
                    Ms = (end.Ticks[i] - start.Ticks[i]) * k, Calls = (double)(end.Calls[i] - start.Calls[i]) / Math.Max(1, frames),
                });
            for (int i = 0; i < end.Scopes.Length; i++)
            {
                bool before = i < start.Scopes.Length;
                result.Scopes.Add(new ScriptRow
                {
                    Name = end.Scopes[i], Owner = ScriptTarget.GameOwner, Role = "MonoUpdaters loop",
                    Ms = (end.ScopeTicks[i] - (before ? start.ScopeTicks[i] : 0)) * k,
                    Calls = (double)(end.ScopeCalls[i] - (before ? start.ScopeCalls[i] : 0)) / Math.Max(1, frames),
                });
            }
        }
    }
}
