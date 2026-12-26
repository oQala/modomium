namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>One of our recent writes to a chest, as stored: revisions around it and content after it.</summary>
    internal readonly struct WriteMemo
    {
        public readonly uint RevisionBefore;
        public readonly uint RevisionAfter;
        public readonly ushort OwnerRevision;
        public readonly byte[] Items;

        public WriteMemo(uint revisionBefore, uint revisionAfter, ushort ownerRevision, byte[] items)
        {
            RevisionBefore = revisionBefore;
            RevisionAfter = revisionAfter;
            OwnerRevision = ownerRevision;
            Items = items;
        }
    }

    /// <summary>
    /// Two writers on the same chest, recognised on a received version of it. The game silently drops a version whose data
    /// revision it already has, so this is the only moment where the other write can be seen. Pure logic (tested in
    /// Modomium.Tests).
    /// </summary>
    internal static class WriteConflict
    {
        /// <summary>
        /// The received version, whose content is not the one we wrote, competes with our write: it carries a revision we
        /// already used, or a later one from someone who was not given the chest after our write.
        /// </summary>
        public static bool IsConflict(in WriteMemo ours, uint revision, ushort ownerRevision)
        {
            if (revision <= ours.RevisionBefore) return false;
            return revision <= ours.RevisionAfter || ownerRevision <= ours.OwnerRevision;
        }

        /// <summary>The serialized object holds these items as they are (the game writes byte arrays raw).</summary>
        public static bool Contains(byte[] data, byte[] items)
        {
            if (items == null || items.Length == 0) return true;
            for (int start = 0; start <= data.Length - items.Length; start++)
            {
                int i = 0;
                while (i < items.Length && data[start + i] == items[i]) i++;
                if (i == items.Length) return true;
            }
            return false;
        }
    }
}
