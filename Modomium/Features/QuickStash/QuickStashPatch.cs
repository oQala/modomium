using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.QuickStash
{
    /// <summary>
    /// Inventory open, Ctrl + click on an item with no chest open and no stack in hand: stored in the suitable nearby
    /// chest (vanilla effect played, vanilla skipped), possibly deferred until its ownership is received; otherwise the
    /// game keeps control. Dragging still means "drop". On an item already waiting for its chest: cancelled, a chest open
    /// or not.
    /// </summary>
    internal static class QuickStashPatch
    {
        [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem",
            new System.Type[] { typeof(InventoryGrid), typeof(ItemDrop.ItemData), typeof(Vector2i), typeof(InventoryGrid.Modifier) })]
        private static class OnSelectedItemPatch
        {
            private static bool Prefix(InventoryGui __instance, InventoryGrid grid, ItemDrop.ItemData item, InventoryGrid.Modifier mod)
            {
                if (mod != InventoryGrid.Modifier.Move || !QuickStash.Active()) return true;
                if (item == null || item.m_shared.m_questItem || __instance.m_dragGo != null) return true;
                if (__instance.m_currentContainer != null) return !QuickStashQueue.CancelByClick(item);
                return !QuickStash.TryStash(__instance, grid.GetInventory(), item, item.m_stack);
            }
        }

        /// <summary>Stashes waiting for ownership: <c>InventoryGui.Update</c> runs every frame, inventory open or not.</summary>
        [HarmonyPatch(typeof(InventoryGui), "Update", new System.Type[0])]
        private static class QueuePatch
        {
            private static void Postfix(InventoryGui __instance) => QuickStashQueue.Tick(__instance);
        }
    }
}
