using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.StackDrag
{
    /// <summary>
    /// Double-click on a stack: the other stacks of the same item in this inventory are poured into it (scanning from the
    /// bottom right, leftwards then upwards) until it is full, and it stays in hand.
    /// On the second click, the double-clicked stack is already in hand (the first click took it): it is m_dragItem.
    /// </summary>
    internal static class StackDragGather
    {
        private static InventoryGrid s_clickGrid;
        private static Vector2i s_clickPos;
        private static float s_clickTime = -1f;

        /// <summary>To call after each handled click: remembers the slot to detect the next double-click.</summary>
        internal static void NoteClick(InventoryGrid grid, Vector2i pos)
        {
            s_clickGrid = grid;
            s_clickPos = pos;
            s_clickTime = Time.unscaledTime;
        }

        private static bool IsDoubleClick(InventoryGrid grid, Vector2i pos)
        {
            return s_clickGrid == grid && s_clickPos.x == pos.x && s_clickPos.y == pos.y
                && Time.unscaledTime - s_clickTime <= StackDragConfig.DoubleClickSeconds.Value;
        }

        /// <summary>Second click of a double-click on the stack in hand: gathers. False if it is not one or there is nothing to do.</summary>
        internal static bool TryGather(InventoryGui gui, InventoryGrid grid, Vector2i pos)
        {
            if (!IsDoubleClick(grid, pos))
                return false;
            ItemDrop.ItemData receiver = gui.m_dragItem;
            Inventory inventory = grid.GetInventory();
            if (gui.m_dragInventory != inventory || receiver.m_shared.m_maxStackSize <= 1
                || inventory.GetItemAt(pos.x, pos.y) != receiver)
                return false;
            List<ItemDrop.ItemData> others = OtherPiles(inventory, receiver);
            if (others.Count == 0)
                return false;

            for (int i = 0; i < others.Count && receiver.GetSpaceLeftInStack() > 0; i++)
            {
                int amount = Mathf.Min(others[i].m_stack, receiver.GetSpaceLeftInStack());
                inventory.MoveItemToThis(inventory, others[i], amount, receiver.m_gridPos.x, receiver.m_gridPos.y);
            }
            // Same stack in hand, amount updated.
            gui.SetupDragItem(receiver, inventory, receiver.m_stack);
            gui.UpdateCraftingPanel();
            return true;
        }

        /// <summary>Other stacks of the same item, bottom to top then right to left (the first one is at the bottom right).</summary>
        private static List<ItemDrop.ItemData> OtherPiles(Inventory inventory, ItemDrop.ItemData reference)
        {
            List<ItemDrop.ItemData> piles = new List<ItemDrop.ItemData>();
            foreach (ItemDrop.ItemData item in inventory.GetAllItems())
            {
                if (item != reference && item.IsSameType(reference))
                    piles.Add(item);
            }
            piles.Sort((a, b) => a.m_gridPos.y != b.m_gridPos.y
                ? b.m_gridPos.y.CompareTo(a.m_gridPos.y)
                : b.m_gridPos.x.CompareTo(a.m_gridPos.x));
            return piles;
        }
    }
}
