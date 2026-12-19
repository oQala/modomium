using Modomium.Perf;
using static System.FormattableString;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Unity frame durations (<c>Time.unscaledDeltaTime</c>) and breakdown of the main thread for the periodic summary:
    /// wait for the headset, eye rendering (sky included), HUD (update + rendering of its camera), submission to the
    /// headset, and the rest (game, game camera, sync with the render thread) by difference. Durations in a
    /// preallocated array, sorted only at summary time; beyond its capacity, frames count in the means only.
    /// </summary>
    internal sealed class FrameTimeStats
    {
        private readonly DurationSamples m_frames = new DurationSamples();
        private double m_wait, m_waitMax, m_eyes, m_sky, m_hud, m_submit;

        /// <summary>Every frame: duration of the previous frame (ms).</summary>
        public void Frame(float ms) => m_frames.Add(ms);

        /// <summary>Main thread blocked by the headset (e.g. <c>xrWaitFrame</c>), ms.</summary>
        public void Waited(double ms)
        {
            m_wait += ms;
            if (ms > m_waitMax) m_waitMax = ms;
        }

        /// <summary>Rendering of both eyes (ms), including that of their sky cameras.</summary>
        public void Eyes(double ms, double skyMs)
        {
            m_eyes += ms;
            m_sky += skyMs;
        }

        public void Hud(double ms) => m_hud += ms;

        public void Submitted(double ms) => m_submit += ms;

        /// <summary>Summary line (ms, invariant culture), counters reset.</summary>
        public string Take()
        {
            if (m_frames.Count == 0) return "frame none";
            double n = m_frames.Count;
            double other = m_frames.Mean - (m_wait + m_eyes + m_hud + m_submit) / n;
            string parts = Invariant($"; main/frame headset_wait={m_wait / n:0.0} (max {m_waitMax:0.0}) ")
                + Invariant($"eyes={m_eyes / n:0.0} (sky {m_sky / n:0.0}) hud={m_hud / n:0.0} submit={m_submit / n:0.0} rest={other:0.0}");
            m_wait = m_waitMax = m_eyes = m_sky = m_hud = m_submit = 0;
            return TakeFrames() + parts;
        }

        /// <summary>Frame durations alone (percentiles, mean, frames per second) since the last call, reset.</summary>
        public string TakeFrames()
        {
            if (m_frames.Count == 0) return "frame none";
            double mean = m_frames.Mean;
            string text = Invariant($"frame p50={m_frames.Percentile(0.50):0.0} p95={m_frames.Percentile(0.95):0.0} ")
                + Invariant($"p99={m_frames.Percentile(0.99):0.0} max={m_frames.Max:0.0} mean={mean:0.0} n={m_frames.Count} ({1000 / mean:0} fps)");
            m_frames.Clear();
            return text;
        }
    }
}
