using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Usable chests around a point: every <c>Container</c> carried by a <c>Piece</c> (chests, carts, ships; excludes
    /// tombstones and dungeon chests), accessible (private, ward), not in use by another player, and not marked manual
    /// (<see cref="ManualChest.ManualChest"/>). Their inventory is refreshed by the game every second even without
    /// ownership (reliable reads); writing requires owning them, obtained only through <see cref="ChestReservation"/>
    /// (never taken by force).
    /// </summary>
    internal static class NearbyChests
    {
        private const float CacheMoveTolerance = 0.5f;
        private const float CacheSeconds = 0.5f;

        private static readonly List<Container> s_cache = new List<Container>();
        private static Vector3 s_cacheCenter;
        private static float s_cacheTime = -1f;
        private static float s_cacheRange;

        /// <summary>Usable chests, nearest first (shared list: do not modify it).</summary>
        public static List<Container> Find(Vector3 center)
        {
            float range = CraftFromChestsConfig.Range.Value;
            if (s_cacheTime >= 0f && Time.time - s_cacheTime < CacheSeconds && range == s_cacheRange
                && Vector3.Distance(center, s_cacheCenter) < CacheMoveTolerance)
                return s_cache;
            s_cache.Clear();
            var pieces = new List<Piece>();
            Piece.GetAllPiecesInRadius(center, range, pieces);
            long playerId = Game.instance.GetPlayerProfile().GetPlayerID();
            foreach (var piece in pieces)
            {
                var container = piece.GetComponentInChildren<Container>();
                if (container != null && IsUsable(container, playerId) && !s_cache.Contains(container))
                    s_cache.Add(container);
            }
            s_cache.Sort((a, b) => Vector3.Distance(center, a.transform.position)
                .CompareTo(Vector3.Distance(center, b.transform.position)));
            s_cacheCenter = center;
            s_cacheTime = Time.time;
            s_cacheRange = range;
            return s_cache;
        }

        private static bool IsUsable(Container container, long playerId)
        {
            var nview = container.m_nview;
            if (nview == null || !nview.IsValid() || container.GetInventory() == null) return false;
            if (container.m_privacy != Container.PrivacySetting.Public
                && (container.m_piece == null || !container.CheckAccess(playerId))) return false;
            if (container.m_checkGuardStone && !PrivateArea.CheckAccess(container.transform.position, 0f, false, false))
                return false;
            if (container.IsInUse() || nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1) return false;
            if (container.m_wagon != null && container.m_wagon.InUse()) return false;
            if (ManualChest.ManualChest.IsManual(container)) return false;
            return true;
        }

        /// <summary>Number of <paramref name="name"/> in the chests (quality -1: all).</summary>
        public static int Count(Vector3 center, string name, int quality)
        {
            int total = 0;
            foreach (var container in Find(center))
                total += container.GetInventory().CountItems(name, quality);
            return total;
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
        /// actual withdrawals to <paramref name="taken"/> (optional). A chest that is not ours is skipped (counted in the
        /// remainder): callers check ownership beforehand (<see cref="ChestReservation.EnsureOwned"/>).
        /// </summary>
        public static int Remove(Vector3 center, ItemDrop item, int amount, int itemQuality, List<Pull> taken = null)
        {
            var pulls = new List<Pull>();
            int missing = Plan(center, item, amount, itemQuality, pulls);
            string name = item.m_itemData.m_shared.m_name;
            foreach (var pull in pulls)
            {
                var container = pull.Chest;
                if (!container.m_nview.IsOwner())
                {
                    Plugin.Log.LogWarning($"CraftFromChests: {container.m_name} not ours at withdrawal, skipped");
                    missing += pull.Amount;
                    continue;
                }
                int n = RemoveFrom(container.GetInventory(), name, pull.Amount, itemQuality);
                missing += pull.Amount - n;
                if (n > 0) taken?.Add(new Pull(container, item, n));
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
