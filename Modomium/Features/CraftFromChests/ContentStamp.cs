namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Stored content (serialized items) the copy in memory was last known to match, with the data revision that copy was
    /// loaded from or saved as (<c>Container.m_lastRevision</c>). Spares a reload when the revision rose without the items
    /// changing (chest moved or damaged: cart, ship), only while the copy is still that very one: any load or save in
    /// between changes its revision and the stamp no longer says anything. In doubt, reload. Items are compared by
    /// reference first (the game stores a new array for each write and each reception). Pure logic (tested in
    /// Modomium.Tests).
    /// </summary>
    internal struct ContentStamp
    {
        private bool m_known;
        private uint m_revision;
        private byte[] m_items;

        /// <summary>Copy and storage at the same revision, already recorded: nothing to look at.</summary>
        public bool IsCurrent(uint storedRevision, uint copyRevision) =>
            m_known && storedRevision == copyRevision && m_revision == copyRevision;

        /// <summary>The copy matches these stored items; to call only when both are at <paramref name="revision"/>.</summary>
        public void Record(uint revision, byte[] items)
        {
            m_known = true;
            m_revision = revision;
            m_items = items;
        }

        /// <summary>True if the copy may differ from the stored items; records them when both are at the same revision.</summary>
        public bool NeedsReload(uint storedRevision, uint copyRevision, byte[] items)
        {
            if (storedRevision == copyRevision)
            {
                Record(storedRevision, items);
                return false;
            }
            if (!m_known || m_revision != copyRevision || !Same(m_items, items)) return true;
            m_items = items;  // equal: the next comparison is by reference
            return false;
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
