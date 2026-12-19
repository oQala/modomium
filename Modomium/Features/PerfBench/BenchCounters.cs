using System;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;

namespace Modomium.Features.PerfBench
{
    /// <summary>Mean of a counter over the split window.</summary>
    internal sealed class CounterResult
    {
        public string Name, Unit;
        /// <summary>False if Unity does not provide it in this build.</summary>
        public bool Valid;
        public double Mean, Max;
        public int Samples, NonZero;
    }

    /// <summary>
    /// Unity counters through <c>ProfilerRecorder</c> (draw calls, SetPass, batches, triangles, etc., and a few time
    /// markers) sampled every frame of the split. Only those this build publishes exist (non-development build: many
    /// markers are missing); a counter that is absent or always zero is written as such, no value made up. The full
    /// list of published counters is written separately.
    /// </summary>
    internal sealed class BenchCounters : IDisposable
    {
        private static readonly string[] s_wanted =
        {
            "SetPass Calls Count", "Draw Calls Count", "Batches Count", "Total Batches Count", "Triangles Count",
            "Vertices Count", "Shadow Casters Count", "Visible Skinned Meshes Count", "Render Textures Count",
            "Used Textures Count", "Dynamic Batched Draw Calls Count", "Static Batched Draw Calls Count",
            "Instanced Batched Draw Calls Count", "GC Allocated In Frame", "GC Used Memory", "System Used Memory",
            "Gfx Used Memory", "Main Thread", "Render Thread", "PlayerLoop", "Gfx.WaitForPresentOnGfxThread",
            "Gfx.WaitForRenderThread", "Gfx.PresentFrame", "Camera.Render", "Culling", "Shadows.RenderShadowMap",
        };

        private readonly List<(ProfilerRecorder Recorder, CounterResult Result, double Scale)> m_recorders =
            new List<(ProfilerRecorder, CounterResult, double)>();
        private readonly List<CounterResult> m_missing = new List<CounterResult>();

        /// <summary>Description of every counter this build publishes (one line per counter).</summary>
        public string Available { get; private set; } = "";

        /// <summary>Opens the recorders; an API failure (optional counters) does not stop the bench.</summary>
        public void Start()
        {
            try { OpenAll(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"PerfBench: Unity counters unreadable: {e}");
                Available = "cannot be read: " + e.Message;
            }
        }

        private void OpenAll()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            var byName = new Dictionary<string, ProfilerRecorderDescription>();
            var text = new StringBuilder();
            foreach (var handle in handles)
            {
                var description = ProfilerRecorderHandle.GetDescription(handle);
                byName[description.Name] = description;
                text.Append(description.Name).Append(" | ").Append(description.Category.Name).Append(" | ")
                    .Append(description.UnitType).Append(" | ").Append(description.Flags).Append('\n');
            }
            Available = text.ToString();
            foreach (string name in s_wanted)
                Open(name, byName);
        }

        private void Open(string name, Dictionary<string, ProfilerRecorderDescription> available)
        {
            var result = new CounterResult { Name = name, Unit = "?" };
            if (!available.TryGetValue(name, out var description))
            {
                m_missing.Add(result);
                return;
            }
            bool time = description.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds;
            result.Unit = time ? "ms" : description.UnitType == ProfilerMarkerDataUnit.Bytes ? "MB" : "count";
            double scale = time ? 1e-6 : description.UnitType == ProfilerMarkerDataUnit.Bytes ? 1.0 / (1024 * 1024) : 1;
            var recorder = ProfilerRecorder.StartNew(description.Category, name);
            result.Valid = recorder.Valid;
            if (!recorder.Valid)
            {
                recorder.Dispose();
                m_missing.Add(result);
                return;
            }
            m_recorders.Add((recorder, result, scale));
        }

        /// <summary>Every frame of the window: value of the previous frame.</summary>
        public void Sample()
        {
            foreach (var (recorder, result, scale) in m_recorders)
            {
                double value = recorder.LastValueAsDouble * scale;
                result.Samples++;
                result.Mean += (value - result.Mean) / result.Samples;
                if (value > result.Max) result.Max = value;
                if (value != 0) result.NonZero++;
            }
        }

        public List<CounterResult> Results()
        {
            var list = new List<CounterResult>();
            foreach (var entry in m_recorders) list.Add(entry.Result);
            list.AddRange(m_missing);
            return list;
        }

        public void Dispose()
        {
            foreach (var entry in m_recorders) entry.Recorder.Dispose();
            m_recorders.Clear();
        }
    }
}
