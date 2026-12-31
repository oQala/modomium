using System.Collections.Generic;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Usable chests around a point (<see cref="ChestSearch"/>) and what they hold: counting, planning, removing. The same
    /// list serves for taking and for stashing. Contents are fresh on every call (<see cref="ChestContent"/>), even without
    /// ownership; writing requires owning the chest, obtained only through <see cref="ChestReservation"/> (never taken by
    /// force).
    /// </summary>
    internal static class NearbyChests
    {
        private const float CacheMoveTolerance = 0.5f;
        private const float CacheSeconds = 0.5f;

        private static readonly List<Container> s_cache = new List<Container>();
        /// <summary>Same order as <see cref="s_cache"/>: spares a lookup per chest on every call.</summary>
        private static readonly List<ChestTrack> s_tracks = new List<ChestTrack>();
        private static readonly List<Container> s_found = new List<Container>();
        /// <summary>Contents of <see cref="s_cache"/> added up, for <see cref="Count"/> only.</summary>
        private static readonly StockIndex s_index = new StockIndex();
        private static Vector3 s_cacheCenter;
        private static float s_cacheTime = -1f;
        private static float s_cacheRange;

        /// <summary>
        /// Usable chests, nearest first (shared list: do not modify it). The list itself lasts 0.5 s, but the contents are
        /// checked on every call: another player's changes may arrive between two frames.
        /// </summary>
        public static List<Container> Find(Vector3 center)
        {
            long start = SearchTimings.Start();
            float range = CraftFromChestsConfig.Range.Value;
            if (s_cacheTime < 0f || Time.time - s_cacheTime >= CacheSeconds || range != s_cacheRange
                || Vector3.Distance(center, s_cacheCenter) >= CacheMoveTolerance)
                Rebuild(center, range);
            for (int i = s_cache.Count - 1; i >= 0; i--)
            {
                if (ChestContent.Refresh(s_cache[i], s_tracks[i], ChestAudit.FindReason)) continue;
                s_cache.RemoveAt(i);
                s_tracks.RemoveAt(i);
                s_index.Invalidate();
            }
            SearchTimings.Found(start);
            return s_cache;
        }

        private static void Rebuild(Vector3 center, float range)
        {
            long start = SearchTimings.Start();
            int inRange = ChestSearch.Find(center, range, s_found);
            if (!SameAsCache(s_found))
            {
                s_cache.Clear();
                s_cache.AddRange(s_found);
                s_tracks.Clear();
                foreach (var container in s_cache) s_tracks.Add(ChestContent.Track(container));
                s_index.Invalidate();
            }
            s_cacheCenter = center;
            s_cacheTime = Time.time;
            s_cacheRange = range;
            long spent = SearchTimings.Rebuilt(start, ContainerRegistry.Count, inRange, s_cache.Count);
            SearchCheck.Scan(center, range, s_cache, spent);
        }

        private static bool SameAsCache(List<Container> chests)
        {
            if (chests.Count != s_cache.Count) return false;
            for (int i = 0; i < chests.Count; i++)
                if (!ReferenceEquals(chests[i], s_cache[i])) return false;
            return true;
        }

        /// <summary>
        /// Chests a stash may go to, nearest first, contents fresh. Searched again on each call (a click is rare, and the list
        /// of <see cref="Find"/> may be 0.5 s old); includes those without an owner, which the stash waits for: otherwise the
        /// click would drop the item on the ground just after arriving in a base another player has left.
        /// </summary>
        public static List<Container> FindToStash(Vector3 center)
        {
            var chests = new List<Container>();
            ChestSearch.Find(center, CraftFromChestsConfig.Range.Value, chests, canWait: true);
            chests.RemoveAll(chest => !ChestContent.Refresh(chest, ChestAudit.StashReason));
            return chests;
        }

        /// <summary>Whether a chest chosen earlier can still be used, as of this very frame (<see cref="ChestSearch.Check"/>).</summary>
        public static ChestUse Check(Container chest, Vector3 center) => ChestSearch.Check(chest, center, CraftFromChestsConfig.Range.Value);

        /// <summary>The next <see cref="Find"/> searches again.</summary>
        public static void ForgetList() => s_cacheTime = -1f;

        /// <summary>An inventory changed (<c>Container.OnContainerChanged</c>): written here, or loaded.</summary>
        public static void OnContentChanged() => s_index.Invalidate();

        /// <summary>Number of <paramref name="name"/> in the chests (quality -1: all), as <c>Inventory.CountItems</c>.</summary>
        public static int Count(Vector3 center, string name, int quality)
        {
            long start = SearchTimings.Start();
            List<Container> chests = Find(center);
            if (!s_index.IsValid(Game.m_worldLevel)) Index(chests);
            int total = s_index.Count(name, quality);
            SearchTimings.Counted(start);
            SearchCheck.Count(chests, s_index, name, quality);
            return total;
        }

        private static void Index(List<Container> chests)
        {
            long start = SearchTimings.Start();
            s_index.Begin(Game.m_worldLevel);
            foreach (var container in chests)
                foreach (ItemDrop.ItemData item in container.GetInventory().GetAllItems())
                    s_index.Add(item.m_shared.m_name, item.m_quality, item.m_worldLevel, item.m_stack);
            s_index.End();
            SearchTimings.Indexed(start);
        }

        /// <summary>
        /// Plans, without removing anything, where up to <paramref name="amount"/> items would come from (nearest chest
        /// first); adds the planned withdrawals to <paramref name="pulls"/> and returns the remainder not found.
        /// </summary>
        public static int Plan(Vector3 center, ItemDrop item, int amount, int itemQuality, List<Pull> pulls)
        {
            string name = item.m_itemData.m_shared.m_name;
            foreach (var container in Find(center))
            {
                if (amount <= 0) break;
                int n = Mathf.Min(container.GetInventory().CountItems(name, itemQuality), amount);
                if (n <= 0) continue;
                pulls.Add(new Pull(container, item, n));
                amount -= n;
            }
            return amount;
        }

        /// <summary>
        /// Removes up to <paramref name="amount"/> items following <see cref="Plan"/>; returns the remainder and adds the
        /// actual withdrawals to <paramref name="taken"/>. A chest that is not ours is skipped (counted in the remainder):
        /// callers check ownership beforehand (<see cref="ChestReservation.CanConsume"/>).
        /// <paramref name="action"/>: <see cref="ChestAction"/>.
        /// </summary>
        public static int Remove(Player player, ItemDrop item, int amount, int itemQuality, string action, List<Pull> taken)
        {
            Vector3 center = player.transform.position;
            var pulls = new List<Pull>();
            int missing = Plan(center, item, amount, itemQuality, pulls);
            string name = item.m_itemData.m_shared.m_name;
            foreach (var pull in pulls)
            {
                var container = pull.Chest;
                if (!container.m_nview.IsOwner())
                {
                    Plugin.Log.LogWarning($"CraftFromChests: {container.m_name} not ours at withdrawal, skipped");
                    ChestAudit.Cancelled(action, "not-ours-at-withdrawal", container, new ItemNeed(name, pull.Amount).ToString());
                    missing += pull.Amount;
                    continue;
                }
                var write = new ChestWrite(action, container, player.m_inventory);
                int n = RemoveFrom(container.GetInventory(), name, pull.Amount, itemQuality);
                write.End(name, -n, 0);
                missing += pull.Amount - n;
                if (n > 0) taken.Add(new Pull(container, item, n));
                if (CraftFromChestsConfig.LogPulls.Value)
                    Plugin.Log.LogInfo($"CraftFromChests: {n} × {Localization.instance.Localize(name)} taken from "
                        + $"{container.m_name} at {Vector3.Distance(center, container.transform.position):0.0} m");
            }
            return missing;
        }

        /// <summary>
        /// Same filter as <c>Inventory.RemoveItem(string, int, int, bool)</c>, but stack by stack from right to left and
        /// bottom to top: the first slots stay stable. Returns the amount removed.
        /// </summary>
        private static int RemoveFrom(Inventory inventory, string name, int amount, int itemQuality)
        {
            var stacks = new List<ItemDrop.ItemData>();
            foreach (var item in inventory.GetAllItems())
            {
                if (item.m_shared.m_name == name && (itemQuality < 0 || item.m_quality == itemQuality)
                    && item.m_worldLevel >= Game.m_worldLevel)
                    stacks.Add(item);
            }
            stacks.Sort((a, b) => a.m_gridPos.y != b.m_gridPos.y
                ? b.m_gridPos.y.CompareTo(a.m_gridPos.y)
                : b.m_gridPos.x.CompareTo(a.m_gridPos.x));
            int taken = 0;
            foreach (var stack in stacks)
            {
                int n = Mathf.Min(stack.m_stack, amount - taken);
                stack.m_stack -= n;
                taken += n;
                if (taken >= amount) break;
            }
            if (taken > 0)
            {
                inventory.m_inventory.RemoveAll(x => x.m_stack <= 0);
                inventory.Changed();
            }
            return taken;
        }
    }
}
