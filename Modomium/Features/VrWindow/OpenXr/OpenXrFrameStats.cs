using System;
using System.Diagnostics;
using System.Threading;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Frame loop measurements for the periodic summary: pacing (does the game follow the headset?) and consistency
    /// of the two eyes sent (safeguard: the eyes have been seen out of sync). Main thread: headset
    /// period (<c>predictedDisplayPeriod</c>) and its changes, headset frames waited, headset periods skipped (game
    /// slower than the headset) or display time repeated, render thread lag. Render thread: frames ended, with the
    /// eyes, with a single eye copied, image indices differing between the two eyes' swapchains, longest image wait
    /// and <c>xrEndFrame</c>, margin before the predicted display time at <c>xrEndFrame</c> (if the runtime can
    /// convert the clock, <see cref="XrClock"/>). Counters reset at each read (<see cref="Take"/>).
    /// </summary>
    internal sealed class OpenXrFrameStats
    {
        // Main thread
        private int m_waited, m_skippedPeriods, m_repeatedTimes, m_maxLag, m_periodChanges;
        private long m_lastDisplay, m_period;
        // Render thread (Interlocked)
        private int m_ended, m_withEyes, m_projection, m_oneEye, m_indexMismatch;
        private long m_maxWaitTicks, m_maxEndTicks;
        private long m_marginSum, m_marginCount, m_marginLate, m_marginMin = long.MaxValue;
        private volatile int m_lastEndedFrame = -1;

        /// <summary>The runtime can convert the clock: the display margin is measured.</summary>
        public bool MarginMeasured;

        /// <summary>Main thread, after each <c>xrWaitFrame</c>.</summary>
        public void Waited(long displayTime, long period)
        {
            m_waited++;
            if (period > 0 && period != m_period)
            {
                if (m_period > 0) m_periodChanges++;
                m_period = period;
            }
            if (m_lastDisplay > 0 && period > 0)
            {
                long steps = (long)Math.Round((displayTime - m_lastDisplay) / (double)period);
                if (steps <= 0) m_repeatedTimes++;
                else m_skippedPeriods += (int)(steps - 1);
            }
            m_lastDisplay = displayTime;
        }

        /// <summary>Main thread, every frame: Unity frames between the current one and the last one ended in the headset.</summary>
        public void SampleLag(int unityFrame)
        {
            int ended = m_lastEndedFrame;
            if (ended >= 0 && unityFrame - ended > m_maxLag) m_maxLag = unityFrame - ended;
        }

        /// <summary>Render thread, after a successful <c>xrEndFrame</c>. <paramref name="eyesCopied"/>: 0, 1 or 2.</summary>
        public void Ended(int unityFrame, int eyesCopied, bool indexMismatch, bool projection, long endTicks)
        {
            Interlocked.Increment(ref m_ended);
            if (eyesCopied == 2) Interlocked.Increment(ref m_withEyes);
            if (projection) Interlocked.Increment(ref m_projection);
            if (eyesCopied == 1) Interlocked.Increment(ref m_oneEye);
            if (indexMismatch) Interlocked.Increment(ref m_indexMismatch);
            Max(ref m_maxEndTicks, endTicks);
            if (unityFrame >= 0) m_lastEndedFrame = unityFrame;
        }

        /// <summary>Render thread: duration of acquiring + waiting for a swapchain image.</summary>
        public void ImageWait(long ticks) => Max(ref m_maxWaitTicks, ticks);

        /// <summary>Render thread: predicted display time minus the time of <c>xrEndFrame</c> (ns, negative: late).</summary>
        public void Margin(long ns)
        {
            Interlocked.Add(ref m_marginSum, ns);
            Interlocked.Increment(ref m_marginCount);
            if (ns < 0) Interlocked.Increment(ref m_marginLate);
            long min;
            while (ns < (min = Interlocked.Read(ref m_marginMin)) && Interlocked.CompareExchange(ref m_marginMin, ns, min) != min) { }
        }

        private static void Max(ref long field, long value)
        {
            if (value > Interlocked.Read(ref field)) Interlocked.Exchange(ref field, value);
        }

        /// <summary>Main thread: one summary line, counters reset.</summary>
        public string Take()
        {
            string period = m_period <= 0 ? "period unknown"
                : FormattableString.Invariant($"period {m_period / 1e6:0.00} ms ({1e9 / m_period:0.0} Hz), changed {m_periodChanges}×");
            string text = $"headset: {period}, {m_waited} frames waited, {m_skippedPeriods} periods skipped, "
                + $"{m_repeatedTimes} display times repeated; render thread: {Interlocked.Exchange(ref m_ended, 0)} "
                + $"ended, {Interlocked.Exchange(ref m_withEyes, 0)} of them with both eyes "
                + $"({Interlocked.Exchange(ref m_projection, 0)} in a projection layer), "
                + $"{Interlocked.Exchange(ref m_oneEye, 0)} with a single eye copied, {Interlocked.Exchange(ref m_indexMismatch, 0)} "
                + $"with different image indices between the eyes, max image wait {Ms(ref m_maxWaitTicks):0.0} ms, "
                + $"max xrEndFrame {Ms(ref m_maxEndTicks):0.0} ms, max lag {m_maxLag} frames, {TakeMargin()}";
            m_waited = m_skippedPeriods = m_repeatedTimes = m_maxLag = m_periodChanges = 0;
            return text;
        }

        /// <summary>Display margin at <c>xrEndFrame</c>: mean, minimum, frames already late.</summary>
        private string TakeMargin()
        {
            if (!MarginMeasured) return "display margin not measured (runtime lacks clock conversion)";
            long count = Interlocked.Exchange(ref m_marginCount, 0);
            long sum = Interlocked.Exchange(ref m_marginSum, 0);
            long min = Interlocked.Exchange(ref m_marginMin, long.MaxValue);
            long late = Interlocked.Exchange(ref m_marginLate, 0);
            if (count == 0) return "display margin: no measurement";
            return FormattableString.Invariant(
                $"display margin at xrEndFrame mean {sum / 1e6 / count:0.0} ms, min {min / 1e6:0.0} ms, {late}/{count} already late");
        }

        private static double Ms(ref long ticks) => Interlocked.Exchange(ref ticks, 0) * 1000.0 / Stopwatch.Frequency;
    }
}
