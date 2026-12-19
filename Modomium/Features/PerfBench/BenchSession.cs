using System;
using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.PerfBench
{
    /// <summary>Bench stop requested by a phase (message for the player and the report).</summary>
    internal sealed class BenchAbort : Exception
    {
        public BenchAbort(string message) : base(message) { }
    }

    /// <summary>
    /// State of a bench run shared by the phases: probes, counters, census, cuts, results, and the current cut.
    /// <see cref="Cleanup"/> gives back everything the bench installed (cut, script timers, probes, recorders), even
    /// when called several times.
    /// </summary>
    internal sealed class BenchSession
    {
        public readonly BenchResults Results = new BenchResults();
        public LoopProbes Probes;
        public BenchCounters Counters;
        public SceneCensus Census;
        public List<BenchCut> Cuts;
        public bool SampleCounters;
        /// <summary>Current phase (messages, warnings).</summary>
        public string Phase = "preparation";
        /// <summary>Measurement suspended (focus lost, console open, frame rate limited): the current window is redone.</summary>
        public Func<bool> Paused = () => false;

        private BenchCut m_active;

        public void ApplyCut(BenchCut cut)
        {
            RestoreCut();
            m_active = cut;
            cut?.Apply();
        }

        public void RestoreCut()
        {
            var cut = m_active;
            m_active = null;
            cut?.Restore();
        }

        public void InstallProbes()
        {
            Probes = new LoopProbes();
            Probes.BeforeRender = () => m_active?.BeforeRender();
            Probes.AfterRender = () => m_active?.AfterRender();
            Probes.Install();
            Results.Labels = Probes.Labels;
            Results.WaitLabel = Probes.WaitLabel;
            Results.RenderLabel = Probes.RenderLabel;
            Results.RenderWindow = Probes.RenderWindow;
        }

        /// <summary>
        /// Measures a window of <paramref name="frames"/> frames after <paramref name="settle"/> settling frames; redone
        /// (after <paramref name="pause"/> then <paramref name="resume"/>) if the measurement is suspended midway.
        /// Result: <c>Probes.Attribution.Last</c>.
        /// </summary>
        public IEnumerable<object> Measure(int settle, int frames, Action pause = null, Action resume = null)
        {
            var attribution = Probes.Attribution;
            attribution.Request(settle, frames);
            int retries = 0;
            while (attribution.Last == null)
            {
                if (Paused())
                {
                    attribution.Cancel();
                    pause?.Invoke();
                    if (++retries > BenchPlan.MaxRetries)
                        throw new BenchAbort($"measurement interrupted {retries} times in a row (focus, console or frame rate limit)");
                    PerfBenchCommand.Say("Bench paused: back to the game, console closed, no frame rate limit", false);
                    while (Paused()) yield return null;
                    resume?.Invoke();
                    Results.Retries++;
                    attribution.Request(settle, frames);
                }
                yield return null;
            }
        }

        public void Cleanup()
        {
            try { RestoreCut(); }
            catch (Exception e) { Plugin.Log.LogError($"PerfBench: restoring the cut failed: {e}"); }
            try { ScriptTimer.UnpatchAll(); }
            catch (Exception e) { Plugin.Log.LogError($"PerfBench: removing the timers failed: {e}"); }
            try { Probes?.Remove(); }
            catch (Exception e) { Plugin.Log.LogError($"PerfBench: removing the probes failed: {e}"); }
            Counters?.Dispose();
            Counters = null;
            SampleCounters = false;
        }
    }
}
