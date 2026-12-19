using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.StackDrag
{
    /// <summary>
    /// Shift + click with a stack in hand: the game's split dialog, limited to the amount in hand, places N units in the
    /// clicked slot and leaves the rest in hand. The game calls OnSplitOk either through the SplitAccepted event (OK
    /// button) or directly (Enter key): so OnSplitOk itself is intercepted rather than the event.
    /// </summary>
    internal static class StackDragSplit
    {
        private static InventoryGui s_gui;
        private static InventoryGrid s_grid;
        private static Vector2i s_pos;

        internal static void Open(InventoryGui gui, InventoryGrid grid, Vector2i pos)
        {
            gui.ShowSplitDialog(gui.m_dragItem, gui.m_dragInventory);
            bool altMode = ZInput.GetKey(KeyCode.LeftControl) || ZInput.GetKey(KeyCode.RightControl);
            gui.m_splitDialog.UpdateLimits(gui.m_dragAmount, altMode);
            s_gui = gui;
            s_grid = grid;
            s_pos = pos;
        }

        private static void Clear()
        {
            s_gui = null;
            s_grid = null;
        }

        /// <summary>Any split opened by the game itself (empty hands) cancels a pending split toward a slot.</summary>
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.ShowSplitDialog),
            new System.Type[] { typeof(ItemDrop.ItemData), typeof(Inventory) })]
        private static class ShowSplitDialogPatch
        {
            private static void Prefix()
            {
                Clear();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.OnSplitCancel), new System.Type[0])]
        private static class OnSplitCancelPatch
        {
            private static void Prefix()
            {
                Clear();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.OnSplitOk), new System.Type[0])]
        private static class OnSplitOkPatch
        {
            private static bool Prefix(InventoryGui __instance)
            {
                if (s_gui != __instance)
                    return true;
                // A click on a slot during the dialog may have placed the stack (vanilla): the hand is then empty.
                if (__instance.m_dragGo != null && __instance.m_dragItem == __instance.m_splitItem)
                {
                    int amount = (int)__instance.m_splitDialog.m_splitSlider.value;
                    StackDragPatch.MoveToCell(__instance, s_grid, s_pos, amount, emptyOnly: false);
                    // End of the action: the rest goes back to the original stack (it never left it).
                    __instance.SetupDragItem(null, null, 1);
                }
                __instance.m_splitItem = null;
                __instance.m_splitInventory = null;
                __instance.HideSplitDialog();
                Clear();
                return false;
            }
        }
    }
}
