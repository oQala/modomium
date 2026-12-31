using System.Collections.Generic;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Open requests sent for one chest, ours and the player's clicks, to tell what an answer answers: it carries nothing
    /// but its sender and granted / refused. The window may only open for a click, however late an answer to one of our
    /// requests comes; a click must always open it.
    /// <list type="bullet">
    /// <item>A click is waiting for this sender: the answer goes to the game. Even if it answers an earlier request of
    /// ours: having given the chest up, its owner will not answer the click.</item>
    /// <item>Otherwise, as long as one of our requests to this sender has no answer, the answer is ours.</item>
    /// <item>Otherwise it goes to the game (another mod's request).</item>
    /// </list>
    /// Nothing is requested right after a click, itself a request. Times in seconds. Pure logic (tested in
    /// Modomium.Tests).
    /// </summary>
    internal sealed class RequestLedger
    {
        /// <summary>Beyond, the owner is said silent and the chest may be requested again.</summary>
        public const float PendingSeconds = 1f;
        /// <summary>After a click, time left to its answer before we request the chest ourselves.</summary>
        public const float ClickPriority = 2f;
        /// <summary>A click left unanswered that long no longer opens the window on an answer that may be ours.</summary>
        public const float ClickSeconds = 15f;
        /// <summary>No answer can come that late: the game cuts a connection silent for 30 s (90 s while loading).</summary>
        public const float ForgetSeconds = 300f;

        internal readonly struct Request
        {
            public readonly float Time;
            /// <summary>Owner at the time, the only one the request went to; 0: nobody known, sent to everyone.</summary>
            public readonly long Owner;

            public Request(float time, long owner)
            {
                Time = time;
                Owner = owner;
            }
        }

        /// <summary>Ours, still without an answer, oldest first.</summary>
        private readonly List<Request> m_ours = new List<Request>();
        private Request m_click = new Request(float.NegativeInfinity, 0L);
        private bool m_clickWaiting;

        /// <summary>Our last request is waiting for its answer, for less than <see cref="PendingSeconds"/> unless not checked yet.</summary>
        public bool Pending { get; private set; }

        /// <summary>Our last request; only while <see cref="Pending"/>.</summary>
        public Request Last => m_ours[m_ours.Count - 1];

        public bool CanRequest(float now) => !Pending && now - m_click.Time >= ClickPriority;

        public void Sent(float now, long owner)
        {
            m_ours.Add(new Request(now, owner));
            Pending = true;
        }

        /// <summary>Our last request is given up (silence, other owner): a late answer is still ours.</summary>
        public void StopWaiting() => Pending = false;

        public void Clicked(float now, long owner)
        {
            m_click = new Request(now, owner);
            m_clickWaiting = true;
            Pending = false;
        }

        /// <summary>
        /// Answer of <paramref name="sender"/>: true if it is ours, to <paramref name="request"/>
        /// (<paramref name="late"/>: no longer waited for); false if the game must handle it.
        /// </summary>
        public bool TakeAnswer(float now, long sender, out Request request, out bool late)
        {
            request = default;
            late = false;
            if (m_clickWaiting && now - m_click.Time <= ClickSeconds && (m_click.Owner == 0L || m_click.Owner == sender))
            {
                m_clickWaiting = false;
                // Requests reach an owner in order: those before the click are settled. A later one may still be answered
                m_ours.RemoveAll(r => r.Owner == sender && r.Time <= m_click.Time);
                return false;
            }
            bool awaited = Pending && Last.Owner == sender;
            int index = awaited ? m_ours.Count - 1 : m_ours.FindIndex(r => r.Owner == sender);
            if (index < 0) return false;
            request = m_ours[index];
            late = !awaited;
            m_ours.RemoveAt(index);
            if (awaited) Pending = false;
            return true;
        }

        /// <summary>Forgets what can no longer be answered; true if nothing is left to remember.</summary>
        public bool Expire(float now)
        {
            if (!Pending) m_ours.RemoveAll(r => now - r.Time > ForgetSeconds);
            return m_ours.Count == 0 && now - m_click.Time > ClickSeconds;
        }
    }
}
