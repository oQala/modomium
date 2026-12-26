using System.Runtime.CompilerServices;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>What we remember of a chest between two uses.</summary>
    internal sealed class ChestTrack
    {
        /// <summary>Container of an Obliterator: never used, whatever is in it gets destroyed.</summary>
        public readonly bool Incinerator;
        public ContentStamp Stamp;

        // For the audit
        /// <summary>Time of the last check by the game itself (every second), -1 if not seen.</summary>
        public float GameCheck = -1f;
        /// <summary>Without our last refresh, the content would have stayed stale until then.</summary>
        public float StaleUntil = -1f;
        private bool m_ours;
        private float m_oursSince;
        private bool m_transitionSeen;
        private bool m_known;

        public ChestTrack(Container chest) => Incinerator = chest.GetComponentInParent<Incinerator>() != null;

        public void NoteOwner(bool ours)
        {
            if (m_known && ours == m_ours) return;
            m_transitionSeen = m_known;
            m_known = true;
            m_ours = ours;
            m_oursSince = Time.time;
        }

        /// <summary>Milliseconds since we got ownership; ">" when it was already ours the first time we looked.</summary>
        public string OwnedFor => (m_transitionSeen ? "" : ">") + Mathf.RoundToInt((Time.time - m_oursSince) * 1000f);
    }

    /// <summary>
    /// Fresh chest contents. The game copies the stored items (ZDO) into <c>Container.m_inventory</c> only once a second
    /// (<c>CheckForChanges</c>), while ownership may arrive at any moment along with the other player's changes: writing in
    /// between would save the old content over hers (stack lost or duplicated). Every count and every write therefore goes
    /// through <see cref="Refresh(Container, string)"/> first.
    /// </summary>
    internal static class ChestContent
    {
        private static ConditionalWeakTable<Container, ChestTrack> s_tracks = new ConditionalWeakTable<Container, ChestTrack>();
        private static bool s_checking;

        /// <summary>
        /// Brings back the defect this class removes: only for the negative control of <c>modomium_chesttest</c>, on its
        /// own chests, within one frame.
        /// </summary>
        public static bool Bypassed;

        public static ChestTrack Track(Container chest) => s_tracks.GetValue(chest, c => new ChestTrack(c));

        public static bool IsAlive(Container chest) =>
            chest != null && chest.m_nview != null && chest.m_nview.IsValid() && chest.m_inventory != null;

        /// <summary>
        /// Loads the stored items unless the copy in memory is known to match them; false if the chest no longer exists
        /// (the check may also destroy it, <c>m_autoDestroyEmpty</c>). A chest open on our side is left alone: its window
        /// is the reference, as in the game.
        /// </summary>
        public static bool Refresh(Container chest, string reason) => IsAlive(chest) && Refresh(chest, Track(chest), reason);

        public static bool Refresh(Container chest, ChestTrack track, string reason)
        {
            if (!IsAlive(chest)) return false;
            ZDO zdo = chest.m_nview.GetZDO();
            track.NoteOwner(zdo.IsOwner());
            uint revision = zdo.DataRevision;
            if (Bypassed || chest.m_inUse || track.Stamp.IsCurrent(revision, chest.m_lastRevision)) return true;
            if (!track.Stamp.NeedsReload(revision, chest.m_lastRevision, zdo.GetByteArray(ZDOVars.s_items))) return true;
            Reload(chest, track, reason);
            return IsAlive(chest);
        }

        /// <summary>By <c>CheckForChanges</c> and not <c>Load</c>: the lid and the "in use" mark follow the content.</summary>
        private static void Reload(Container chest, ChestTrack track, string reason)
        {
            ItemCounts before = ChestAudit.Active ? ChestAudit.Contents(chest.m_inventory) : null;
            s_checking = true;
            try { chest.CheckForChanges(); }
            finally { s_checking = false; }
            if (before != null && IsAlive(chest)) ChestAudit.Refreshed(chest, track, before, reason);
        }

        /// <summary>
        /// After a check, by the game itself (once a second for each container) or by <see cref="Reload"/>: what was
        /// loaded is recorded at once, before a moving cart changes the revision again. Chests never looked at are skipped
        /// (except for the audit): their first look reloads.
        /// </summary>
        public static void OnChecked(Container chest)
        {
            if (!IsAlive(chest)) return;
            if (!s_tracks.TryGetValue(chest, out ChestTrack track))
            {
                if (!ChestAudit.Active) return;
                track = Track(chest);
            }
            if (!s_checking) track.GameCheck = Time.time;
            ZDO zdo = chest.m_nview.GetZDO();
            if (zdo.DataRevision == chest.m_lastRevision) track.Stamp.Record(chest.m_lastRevision, zdo.GetByteArray(ZDOVars.s_items));
        }

        /// <summary>Hot reload.</summary>
        public static void Unload() => s_tracks = new ConditionalWeakTable<Container, ChestTrack>();
    }
}
