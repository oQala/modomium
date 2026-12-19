namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Decides whether the window mode runs (pure logic, tested in Modomium.Tests). With <c>AutoStart</c>, the session
    /// follows the headset: present (SteamVR started, headset on) → run, absent → stop. The manual toggle (F8) forces
    /// the opposite of the current state and holds until the headset's state next changes (present ↔ absent). A
    /// session that fails or gets lost without being stopped blocks the automatic start until the next state change
    /// (no start/failure loop). Without <c>AutoStart</c>, only the manual toggle counts (the headset state is unknown).
    /// </summary>
    internal sealed class VrAutoStart
    {
        public enum Headset { Unknown, Absent, Present }

        private enum Override { None, On, Off }

        /// <summary>A session that has shown nothing in the headset (runtime waiting, headset asleep) for this long: lost.</summary>
        public const float StallSeconds = 15f;

        private Headset m_headset = Headset.Unknown;
        private Override m_override;
        private bool m_blocked;
        private float m_lastShown = float.NaN;

        public Headset Current => m_headset;

        /// <summary>New headset state; true if it changed (manual override and block lifted).</summary>
        public bool SetHeadset(Headset headset)
        {
            if (headset == m_headset)
                return false;
            m_headset = headset;
            m_override = Override.None;
            m_blocked = false;
            return true;
        }

        /// <summary>Manual toggle: forces the opposite of the session's current state.</summary>
        public void Toggle(bool running)
        {
            m_override = running ? Override.Off : Override.On;
            m_blocked = false;
        }

        /// <summary>The session failed or got lost without being stopped: no more automatic or forced start until the
        /// headset's state next changes or the next manual toggle.</summary>
        public void Failed()
        {
            m_override = Override.None;
            m_blocked = true;
        }

        /// <summary>Session wanted right now.</summary>
        public bool Wanted(bool autoStart)
        {
            if (m_override != Override.None)
                return m_override == Override.On;
            return autoStart && !m_blocked && m_headset == Headset.Present;
        }

        /// <summary>Session started at <paramref name="now"/> (seconds): the no-image delay restarts.</summary>
        public void Started(float now) => m_lastShown = now;

        /// <summary>Every frame of a session: true if it has shown nothing in the headset for <see cref="StallSeconds"/>.</summary>
        public bool Stalled(bool showing, float now)
        {
            if (showing || float.IsNaN(m_lastShown))
                m_lastShown = now;
            return now - m_lastShown >= StallSeconds;
        }
    }
}
