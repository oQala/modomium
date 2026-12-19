using Modomium.Perf;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Attribution of main thread time between the probes installed in the PlayerLoop (<see cref="LoopProbes"/>): the
    /// time between the arrival at a probe and the departure from the previous one goes to the previous one's label
    /// (the subsystem that follows it), the time spent in the probes themselves (bench work included) to the "bench"
    /// account. Probe 0 opens each frame. Measured in windows aligned on frames: after <c>skip</c> frame starts,
    /// <c>frames</c> complete frames, frozen in <see cref="Last"/>; sum of labels + bench = sum of frame durations, by
    /// construction. Pure logic (timestamps supplied), tested in Modomium.Tests.
    /// </summary>
    internal sealed class LoopAttribution
    {
        public enum Signal { None, WindowStarted, WindowEnded }

        private readonly int m_markers;
        private readonly double m_msPerTick;
        private long[] m_ticks;
        private int[] m_hits;
        private long m_bench, m_total, m_lastT, m_frameStart = -1;
        private int m_last = -1, m_skip, m_target, m_frames;
        private bool m_pending, m_active;
        private DurationSamples m_frameMs;

        public LoopAttribution(int markers, long ticksPerSecond)
        {
            m_markers = markers;
            m_msPerTick = 1000.0 / ticksPerSecond;
        }

        /// <summary>Last window finished since <see cref="Request"/>, otherwise null.</summary>
        public LoopWindow Last { get; private set; }
        public bool Active => m_active;
        /// <summary>Label of the current interval (last probe passed), -1 before the first.</summary>
        public int Current => m_last;

        public void Request(int skip, int frames)
        {
            m_skip = skip;
            m_target = frames;
            m_pending = true;
            m_active = false;
            Last = null;
        }

        public void Cancel()
        {
            m_pending = m_active = false;
            Last = null;
        }

        /// <summary>Arrival at probe <paramref name="k"/> at <paramref name="t"/> (timestamp).</summary>
        public Signal Arrive(int k, long t)
        {
            if (m_active && m_last >= 0)
            {
                m_ticks[m_last] += t - m_lastT;
                m_hits[m_last]++;
            }
            m_last = k;
            m_lastT = t;
            return k == 0 ? FrameBoundary(t) : Signal.None;
        }

        /// <summary>Departure from the probe at <paramref name="t"/>: the time since the arrival goes to the bench.</summary>
        public void Leave(long t)
        {
            if (m_active) m_bench += t - m_lastT;
            m_lastT = t;
        }

        private Signal FrameBoundary(long t)
        {
            if (m_active && m_frameStart >= 0)
            {
                m_frameMs.Add((t - m_frameStart) * m_msPerTick);
                m_total += t - m_frameStart;
                m_frames++;
            }
            m_frameStart = t;
            if (m_active && m_frames >= m_target)
            {
                m_active = false;
                Last = new LoopWindow(m_frames, m_ticks, m_hits, m_bench, m_total, m_frameMs, m_msPerTick);
                return Signal.WindowEnded;
            }
            if (!m_pending) return Signal.None;
            if (m_skip-- > 0) return Signal.None;
            m_pending = false;
            m_active = true;
            m_ticks = new long[m_markers];
            m_hits = new int[m_markers];
            m_bench = m_total = 0;
            m_frames = 0;
            m_frameMs = new DurationSamples(4096);
            return Signal.WindowStarted;
        }
    }

    /// <summary>Frozen measurement window: time per label, bench, frame durations.</summary>
    internal sealed class LoopWindow
    {
        private readonly long[] m_ticks;
        private readonly int[] m_hits;
        private readonly long m_bench, m_total;
        private readonly double m_msPerTick;

        public LoopWindow(int frames, long[] ticks, int[] hits, long bench, long total, DurationSamples frameMs, double msPerTick)
        {
            Frames = frames;
            m_ticks = ticks;
            m_hits = hits;
            m_bench = bench;
            m_total = total;
            FrameMs = frameMs;
            m_msPerTick = msPerTick;
        }

        public int Frames { get; }
        public DurationSamples FrameMs { get; }
        public int Labels => m_ticks.Length;

        /// <summary>Mean time per frame (ms) of label <paramref name="k"/>; 0 if out of range.</summary>
        public double Ms(int k) => k < 0 || k >= m_ticks.Length || Frames == 0 ? 0 : m_ticks[k] * m_msPerTick / Frames;

        /// <summary>Passes per frame through interval <paramref name="k"/> (more than 1: repeated FixedUpdate).</summary>
        public double HitsPerFrame(int k) => k < 0 || k >= m_hits.Length || Frames == 0 ? 0 : (double)m_hits[k] / Frames;

        public double BenchMs => Frames == 0 ? 0 : m_bench * m_msPerTick / Frames;
        public double FrameMean => Frames == 0 ? 0 : m_total * m_msPerTick / Frames;
    }
}
