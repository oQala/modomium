using System;
using System.Collections.Generic;

namespace Modomium.Features.PerfBench
{
    /// <summary>Results of a bench run, filled phase by phase (a phase not done stays null), then written by
    /// <see cref="BenchReport"/> and <see cref="BenchCsv"/>.</summary>
    internal sealed class BenchResults
    {
        public DateTime Started = DateTime.Now;
        public double Seconds;
        /// <summary>Why the run stopped before the end, otherwise null.</summary>
        public string Aborted;
        public readonly List<KeyValuePair<string, string>> Context = new List<KeyValuePair<string, string>>();
        public readonly List<string> Warnings = new List<string>();

        public IReadOnlyList<string> Labels;
        public int WaitLabel = -1, RenderLabel = -1;
        public string RenderWindow;
        public LoopWindow Split;
        /// <summary>Conversion of the camera timestamps (<see cref="CameraTimes"/>).</summary>
        public double MsPerTick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        public List<CameraTimes> Cameras;
        public List<CounterResult> Counters;
        public string AvailableCounters;

        public List<CensusRow> Census;

        public List<int> Blocks;
        public List<BlockMetrics> BlockMetrics;
        public List<CategoryResult> Categories;
        public double ReferenceSigma = double.NaN;
        public int Retries;

        public ScriptResult Scripts;
    }

    internal sealed class CategoryResult
    {
        public string Key, Label, Means;
        public int Count;
        public CutGains Gains;
    }

    internal sealed class ScriptRow
    {
        public string Name, Owner, Role;
        /// <summary>Inclusive time (ms per frame) and calls per frame.</summary>
        public double Ms, Calls;
    }

    internal sealed class ScriptResult
    {
        public readonly List<ScriptRow> Methods = new List<ScriptRow>();
        public readonly List<ScriptRow> Scopes = new List<ScriptRow>();
        public readonly List<string> Transpiled = new List<string>();
        public readonly List<string> Failures = new List<string>();
        public int Targets, Patched, Frames;
        public long Unmatched;
        /// <summary>Calibrated overhead of one timed call (µs).</summary>
        public double CallCostUs = double.NaN;
        /// <summary>Mean frame (ms): references without timers before and after, and timed frame.</summary>
        public double RefBefore = double.NaN, Instrumented = double.NaN, RefAfter = double.NaN;

        public double CallsPerFrame
        {
            get
            {
                double calls = 0;
                foreach (var row in Methods) calls += row.Calls;
                foreach (var row in Scopes) calls += row.Calls;
                return calls;
            }
        }

        public double MeasuredOverhead => CutStats.Overhead(RefBefore, Instrumented, RefAfter);
        public double EstimatedOverhead => CallsPerFrame * CallCostUs / 1000.0;
    }
}
