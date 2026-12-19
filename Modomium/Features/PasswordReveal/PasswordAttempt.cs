namespace Modomium.Features.PasswordReveal
{
    /// <summary>
    /// A submitted password waiting for the server's answer (pure logic, tested in Modomium.Tests): remembered only once
    /// the connection is accepted, forgotten if refused. "Remember" unchecked: forgotten on submission (explicit choice,
    /// nothing to wait for).
    /// </summary>
    internal sealed class PasswordAttempt
    {
        public enum Outcome { None, Store, Forget }

        private string m_server, m_password;
        private bool m_remember;

        /// <summary>Server of the current attempt, null without one.</summary>
        public string Server => m_server;

        /// <summary>Submission: <see cref="Outcome.Forget"/> right away if the box is unchecked.</summary>
        public Outcome Submit(string server, string password, bool remember)
        {
            m_server = server;
            m_password = password;
            m_remember = remember;
            return remember ? Outcome.None : Outcome.Forget;
        }

        /// <summary>Connection accepted: password to remember (<paramref name="password"/>) if the box was checked.</summary>
        public Outcome Accepted(out string password)
        {
            password = m_remember ? m_password : null;
            var outcome = m_server != null && m_remember ? Outcome.Store : Outcome.None;
            Clear();
            return outcome;
        }

        /// <summary>
        /// Password refused: the remembered one (<paramref name="stored"/>) is forgotten if it is the one refused.
        /// Another one, typed in its place, proves nothing against it.
        /// </summary>
        public Outcome Refused(string stored)
        {
            var outcome = m_server != null && stored != null && stored == m_password ? Outcome.Forget : Outcome.None;
            Clear();
            return outcome;
        }

        public void Clear()
        {
            m_server = m_password = null;
            m_remember = false;
        }
    }
}
