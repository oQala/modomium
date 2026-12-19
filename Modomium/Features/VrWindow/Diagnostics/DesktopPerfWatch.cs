using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Frame rate of the flat screen after a session stops (VR no longer running): one summary per
    /// <c>StatsInterval</c>, for <see cref="Intervals"/> intervals, with video memory, to compare successive stops
    /// (a lasting slowdown after each switch would otherwise go unmeasured outside a session).
    /// </summary>
    internal sealed class DesktopPerfWatch
    {
        private const int Intervals = 4;

        private readonly FrameTimeStats m_times = new FrameTimeStats();
        private int m_left, m_stop;
        private float m_next = -1f;

        /// <summary>After stop number <paramref name="stop"/>.</summary>
        public void Start(int stop)
        {
            m_stop = stop;
            m_left = Intervals;
            m_next = -1f;
            m_times.TakeFrames();
        }

        public void Stop() => m_left = 0;

        /// <summary>Every frame outside a session.</summary>
        public void Tick()
        {
            float interval = VrWindowConfig.StatsInterval.Value;
            if (m_left <= 0 || interval <= 0f)
                return;
            m_times.Frame(Time.unscaledDeltaTime * 1000f);
            float now = Time.unscaledTime;
            if (m_next < 0f)
                m_next = now + interval;
            if (now < m_next)
                return;
            m_next = now + interval;
            m_left--;
            Plugin.Log.LogInfo($"VrWindow: flat screen after stop {m_stop} ({Intervals - m_left}/{Intervals}): "
                + $"{m_times.TakeFrames()}; vSyncCount {QualitySettings.vSyncCount}, targetFrameRate "
                + $"{Application.targetFrameRate}; {SessionAudit.VideoMemoryText()}");
        }
    }
}
