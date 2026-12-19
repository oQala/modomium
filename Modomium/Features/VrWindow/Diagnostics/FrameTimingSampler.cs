using System;
using static System.FormattableString;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Frame times measured by Unity (<see cref="FrameTimingManager"/>): main thread, its wait for presentation (render
    /// thread or GPU running late), render thread, GPU. Available only if the game build has "Frame Timing Stats"
    /// (otherwise logged once, summary "unavailable"); GPU at 0 if the driver does not measure it.
    /// One read per frame into a preallocated array (measures arrive a few frames late).
    /// </summary>
    internal sealed class FrameTimingSampler
    {
        private static bool s_offLogged;

        private readonly FrameTiming[] m_buffer = new FrameTiming[1];
        private bool m_enabled;
        private int m_count, m_gpuCount;
        private double m_main, m_mainMax, m_present, m_presentMax, m_render, m_renderMax, m_gpu, m_gpuMax;

        public FrameTimingSampler()
        {
            try { m_enabled = FrameTimingManager.IsFeatureEnabled(); }
            catch (Exception e) { Disable("IsFeatureEnabled failed: " + e.Message); return; }
            if (!m_enabled) Disable("disabled in this game build (Frame Timing Stats)");
        }

        private void Disable(string reason)
        {
            m_enabled = false;
            if (s_offLogged) return;
            s_offLogged = true;
            Plugin.Log.LogInfo("VrWindow: FrameTimingManager unavailable: " + reason);
        }

        /// <summary>Every frame.</summary>
        public void Sample()
        {
            if (!m_enabled) return;
            try
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, m_buffer) == 0) return;
            }
            catch (Exception e)
            {
                Disable("read failed: " + e.Message);
                return;
            }
            var t = m_buffer[0];
            m_count++;
            Add(t.cpuMainThreadFrameTime, ref m_main, ref m_mainMax);
            Add(t.cpuMainThreadPresentWaitTime, ref m_present, ref m_presentMax);
            Add(t.cpuRenderThreadFrameTime, ref m_render, ref m_renderMax);
            if (t.gpuFrameTime > 0)
            {
                m_gpuCount++;
                Add(t.gpuFrameTime, ref m_gpu, ref m_gpuMax);
            }
        }

        private static void Add(double ms, ref double sum, ref double max)
        {
            sum += ms;
            if (ms > max) max = ms;
        }

        /// <summary>Means and maxima (ms) since the last call, reset.</summary>
        public string Take()
        {
            if (!m_enabled) return "ftm unavailable";
            string text = m_count == 0 ? "ftm no measure"
                : Invariant($"ftm mean/max main={m_main / m_count:0.0}/{m_mainMax:0.0} ")
                  + Invariant($"present_wait={m_present / m_count:0.0}/{m_presentMax:0.0} ")
                  + Invariant($"render={m_render / m_count:0.0}/{m_renderMax:0.0} ") + Gpu() + $" n={m_count}";
            m_count = m_gpuCount = 0;
            m_main = m_mainMax = m_present = m_presentMax = m_render = m_renderMax = m_gpu = m_gpuMax = 0;
            return text;
        }

        private string Gpu() => m_gpuCount == 0 ? "gpu=not_measured"
            : Invariant($"gpu={m_gpu / m_gpuCount:0.0}/{m_gpuMax:0.0}");
    }
}
