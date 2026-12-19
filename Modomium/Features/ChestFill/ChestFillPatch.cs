using System.Collections.Generic;
using HarmonyLib;

namespace Modomium.Features.ChestFill
{
    /// <summary>
    /// Every automatic placement into an empty slot (Ctrl + click, E held, Place stacks, demolition loot, Take all
    /// fallback…) goes through <c>Inventory.FindEmptySlot(topFirst)</c>, where <c>topFirst</c> only depends on the item
    /// type (<c>Inventory.TopFirst</c>: weapons, tools, shields, utility items… at the top, the rest at the bottom): the
    /// "bottom first" of chests is only a side effect of the rule that keeps the player's hotbar free of materials.
    /// Chest: top is forced. Player: "bottom first" items take rows 2+ from top to bottom, then the hotbar, then the
    /// HotbarSlots slots; the others stay vanilla.
    /// </summary>
    [HarmonyPatch(typeof(Inventory), "FindEmptySlot", new System.Type[] { typeof(bool) })]
    internal static class ChestFillSlotPatch
    {
        private static bool Prefix(Inventory __instance, ref bool topFirst, ref Vector2i __result)
        {
            if (ChestFillConfig.GroupStacks.Value && ChestFill.TryGroup(__instance, topFirst, out var grouped))
            {
                __result = grouped;
                return false;
            }
            if (!ChestFillConfig.Enabled.Value)
                return true;
            if (!ChestFill.IsLocalPlayer(__instance))
            {
                topFirst = true;
                return true;
            }
            if (!ChestFillConfig.PlayerInventory.Value || topFirst)
                return true;
            __result = ChestFill.FindPlayerSlot(__instance);
            return false;
        }
    }

    /// <summary>
    /// In vanilla, the stack to top up is the first non-full one in the list's insertion order, whatever its position:
    /// the one furthest up and left is taken instead (for the player, the hotbar first: a stack kept there is refilled
    /// on pickup).
    /// </summary>
    [HarmonyPatch(typeof(Inventory), "FindFreeStackItem", new System.Type[] { typeof(string), typeof(int), typeof(float) })]
    internal static class ChestFillStackPatch
    {
        private static bool Prefix(Inventory __instance, string name, int quality, float worldLevel, ref ItemDrop.ItemData __result)
        {
            if (!ChestFillConfig.Enabled.Value)
                return true;
            if (ChestFill.IsLocalPlayer(__instance) && !ChestFillConfig.PlayerInventory.Value)
                return true;
            __result = ChestFill.FindTopLeftStack(__instance, name, quality, worldLevel);
            return false;
        }
    }

    /// <summary>
    /// <c>FindEmptySlot</c> does not receive the item: it is captured for the duration of <c>Inventory.AddItem(item)</c>,
    /// the only overload without a position (pickup, E held, Place stacks, 2nd pass of Take all, drop by click).
    /// When it gets to looking for an empty slot, every stack of the same item is full.
    /// </summary>
    [HarmonyPatch(typeof(Inventory), "AddItem", new System.Type[] { typeof(ItemDrop.ItemData) })]
    internal static class ChestFillAddItemPatch
    {
        private static void Prefix(ItemDrop.ItemData item) => ChestFill.Adding = item;
        private static void Finalizer() => ChestFill.Adding = null;
    }

    internal static class ChestFill
    {
        /// <summary>Item being added automatically (see <see cref="ChestFillAddItemPatch"/>), otherwise null.</summary>
        public static ItemDrop.ItemData Adding;

        public static bool IsLocalPlayer(Inventory inventory) =>
            Player.m_localPlayer != null && inventory == Player.m_localPlayer.GetInventory();

        /// <summary>
        /// Grouping: slot next to the existing stacks of the same item (<see cref="StackGrouping"/>). Player inventory:
        /// hotbar and HotbarSlots slots excluded, "top first" items (weapons, tools…) not grouped. Ties in ChestFill's
        /// reading order if active here, otherwise in vanilla order.
        /// </summary>
        public static bool TryGroup(Inventory inventory, bool topFirst, out Vector2i cell)
        {
            cell = new Vector2i(-1, -1);
            var item = Adding;
            if (item == null)
                return false;
            bool player = IsLocalPlayer(inventory);
            if (player && topFirst)
                return false;
            bool fillActive = ChestFillConfig.Enabled.Value && (!player || ChestFillConfig.PlayerInventory.Value);
            var chosen = StackGrouping.Choose(BuildGrid(inventory, item.m_shared.m_name, player), fillActive || topFirst, out string trace);
            Plugin.Log.LogDebug($"Grouping {item.m_shared.m_name}: {trace}");
            if (chosen.IsNone)
                return false;
            cell = new Vector2i(chosen.X, chosen.Y);
            return true;
        }

        /// <summary>Grid of item ids (by name), the item being added being <see cref="StackGrouping.Self"/>.</summary>
        private static int[,] BuildGrid(Inventory inventory, string name, bool player)
        {
            var grid = new int[inventory.m_width, inventory.m_height];
            var ids = new Dictionary<string, int> { { name, StackGrouping.Self } };
            for (int y = 0; y < inventory.m_height; y++)
                for (int x = 0; x < inventory.m_width; x++)
                {
                    var at = inventory.GetItemAt(x, y);
                    if (player && (y == 0 || IsHotbarCell(new Vector2i(x, y))))
                        grid[x, y] = StackGrouping.Excluded;
                    else if (at == null)
                        grid[x, y] = StackGrouping.Free;
                    else if (ids.TryGetValue(at.m_shared.m_name, out int id))
                        grid[x, y] = id;
                    else
                        grid[x, y] = ids[at.m_shared.m_name] = ids.Count + 1;
                }
            return grid;
        }

        /// <summary>Rows 2+ from top to bottom (HotbarSlots slots excluded), then the hotbar, then the HotbarSlots slots.</summary>
        public static Vector2i FindPlayerSlot(Inventory inventory)
        {
            for (int y = 1; y < inventory.m_height; y++)
                for (int x = 0; x < inventory.m_width; x++)
                {
                    var cell = new Vector2i(x, y);
                    if (!IsHotbarCell(cell) && inventory.GetItemAt(x, y) == null)
                        return cell;
                }
            for (int x = 0; x < inventory.m_width; x++)
                if (inventory.GetItemAt(x, 0) == null)
                    return new Vector2i(x, 0);
            for (int slot = 0; slot < HotbarSlots.HotbarSlots.ExtraCount; slot++)
            {
                var cell = HotbarSlots.HotbarSlots.Cell(slot);
                if (IsHotbarCell(cell) && inventory.GetItemAt(cell.x, cell.y) == null)
                    return cell;
            }
            return new Vector2i(-1, -1);
        }

        private static bool IsHotbarCell(Vector2i cell) =>
            HotbarSlots.HotbarSlots.Active && HotbarSlots.HotbarSlots.SlotOf(cell) >= 0;

        public static ItemDrop.ItemData FindTopLeftStack(Inventory inventory, string name, int quality, float worldLevel)
        {
            ItemDrop.ItemData best = null;
            foreach (var item in inventory.m_inventory)
            {
                if (item.m_shared.m_name != name || item.m_quality != quality || item.m_stack >= item.m_shared.m_maxStackSize
                    || (float)item.m_worldLevel != worldLevel)
                    continue;
                if (best == null || item.m_gridPos.y < best.m_gridPos.y
                    || (item.m_gridPos.y == best.m_gridPos.y && item.m_gridPos.x < best.m_gridPos.x))
                    best = item;
            }
            return best;
        }
    }
}
