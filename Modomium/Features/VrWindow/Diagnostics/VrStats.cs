using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>Periodic summary in the log, to diagnose without a headset: images rendered, CPU time of the eye
    /// rendering, eye position (Δ) and world scale; then a "perf" line (frame times,
    /// main thread breakdown <see cref="FrameTimeStats"/>, Unity timings <see cref="FrameTimingSampler"/>). Pacing
    /// imposed on the game logged at each change (<see cref="PacingWatch"/>).</summary>
    internal sealed class VrStats
    {
        private readonly FrameTimingSampler m_timings = new FrameTimingSampler();
        private readonly PacingWatch m_pacing = new PacingWatch();
        private float m_next = -1f;
        private int m_frames, m_rendered;
        private double m_sumMs, m_maxMs, m_sigma;

        /// <summary>Main thread breakdown, fed by the session every frame.</summary>
        public FrameTimeStats Times { get; } = new FrameTimeStats();

        public void Rendered(double ms, double skyMs, double sigma)
        {
            m_rendered++;
            m_sumMs += ms;
            if (ms > m_maxMs) m_maxMs = ms;
            m_sigma = sigma;
            Times.Eyes(ms, skyMs);
        }

        /// <param name="extra">Backend-specific measures, read (and reset) at each summary, or null.</param>
        public void Tick(float interval, Vec3[] deltas, double frameWidth, System.Func<string> extra = null)
        {
            m_frames++;
            if (interval <= 0f)
                return;
            Times.Frame(Time.unscaledDeltaTime * 1000f);
            m_timings.Sample();
            m_pacing.Tick();
            float now = Time.unscaledTime;
            if (m_next < 0f)
                m_next = now + interval;
            if (now < m_next)
                return;
            m_next = now + interval;
            string render = m_rendered == 0 ? "no world rendering"
                : $"eyes rendered {m_rendered}× in {m_sumMs / m_rendered:0.0} ms on average (max {m_maxMs:0.0}, CPU)";
            Plugin.Log.LogInfo($"VrWindow: {m_frames} frames, {render}, Δ left {deltas[0]} "
                + $"right {deltas[1]} m, σ {m_sigma:0.00}, frame {frameWidth:0.00} m{(extra == null ? "" : "; " + extra())}");
            Plugin.Log.LogInfo($"VrWindow: perf (ms): {Times.Take()}; {m_timings.Take()}; eye shadows {EyeShadows.Short()}; {SessionAudit.VideoMemoryText()}");
            m_frames = m_rendered = 0;
            m_sumMs = m_maxMs = 0;
        }
    }
}
