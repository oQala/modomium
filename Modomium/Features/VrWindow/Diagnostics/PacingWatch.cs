using Modomium.Perf;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Logs the pacing imposed on the game (<see cref="PacingSnapshot"/>) at the start of the session, then at each
    /// change. Read every frame, logged only on change.
    /// </summary>
    internal sealed class PacingWatch
    {
        private bool m_logged;
        private PacingSnapshot m_last;

        public void Tick()
        {
            var pacing = PacingSnapshot.Read();
            if (m_logged && pacing.Equals(m_last))
                return;
            m_logged = true;
            m_last = pacing;
            Plugin.Log.LogInfo("VrWindow: pacing: " + pacing.Describe());
        }
    }
}
