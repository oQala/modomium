using System;

namespace Modomium.Perf
{
    /// <summary>
    /// Durations (ms) in a preallocated array: mean over all of them, percentiles and maximum over the first
    /// <c>capacity</c> (beyond that, they only count in the mean), sorted only when read. No allocation per sample.
    /// Pure logic (tested in Modomium.Tests).
    /// </summary>
    internal sealed class DurationSamples
    {
        private readonly float[] m_samples;
        private int m_stored;
        private bool m_sorted = true;

        public DurationSamples(int capacity = 16384) => m_samples = new float[capacity];

        public int Count { get; private set; }
        public double Sum { get; private set; }
        public double Mean => Count == 0 ? 0 : Sum / Count;

        public void Add(double ms)
        {
            Count++;
            Sum += ms;
            if (m_stored == m_samples.Length) return;
            m_samples[m_stored++] = (float)ms;
            m_sorted = false;
        }

        /// <summary>Nearest rank over the kept durations; 0 without samples.</summary>
        public double Percentile(double p)
        {
            if (m_stored == 0) return 0;
            Sort();
            return m_samples[Math.Min(m_stored - 1, Math.Max(0, (int)Math.Ceiling(p * m_stored) - 1))];
        }

        public double Max
        {
            get
            {
                if (m_stored == 0) return 0;
                Sort();
                return m_samples[m_stored - 1];
            }
        }

        public void Clear()
        {
            Count = 0;
            Sum = 0;
            m_stored = 0;
            m_sorted = true;
        }

        private void Sort()
        {
            if (m_sorted) return;
            Array.Sort(m_samples, 0, m_stored);
            m_sorted = true;
        }
    }
}
