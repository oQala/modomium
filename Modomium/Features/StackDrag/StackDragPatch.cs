using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.StackDrag
{
    /// <summary>
    /// Fine stack handling with the mouse. Alt + click takes 1 unit (and 1 more on each Alt + click on the same item).
    /// Stack in hand: Ctrl + click places 1 (the rest stays in hand), Shift + click opens the split dialog toward the
    /// clicked slot (<see cref="StackDragSplit"/>), and dragging with the button held places 1 unit on each empty slot
    /// passed over. A simple click places the whole stack as in the game, but on release: that is what allows starting a
    /// drag from the chosen slot with a stack already in hand. Double-click: <see cref="StackDragGather"/>.
    /// </summary>
    internal static class StackDragPatch
    {
        /// <summary>Last slot visited (click or drag): nothing is placed there a second time during the same drag.</summary>
        private static InventoryGrid s_lastGrid;
        private static Vector2i s_lastPos;

        /// <summary>Simple click with a stack in hand, pending: drag (spread) or release (vanilla drop).</summary>
        private static InventoryGrid s_pressGrid;
        private static Vector2i s_pressPos;
        private static bool s_spreading;
        private static bool s_forwarding;

        internal static bool IsActive(InventoryGui gui)
        {
            return StackDragConfig.Enabled.Value && !ZInput.IsTouchActive() && !gui.m_splitDialog.IsActive;
        }

        private static bool IsAltHeld()
        {
            return ZInput.GetKey(KeyCode.LeftAlt) || ZInput.GetKey(KeyCode.RightAlt);
        }

        /// <summary>Quest items and equipped items: left to the game (unequipping, swapping stacks…).</summary>
        private static bool CanSpreadDrag(InventoryGui gui)
        {
            return gui.m_dragGo != null
                && !gui.m_dragItem.m_shared.m_questItem
                && !Player.m_localPlayer.IsItemEquiped(gui.m_dragItem);
        }

        private static void Remember(InventoryGrid grid, Vector2i pos)
        {
            s_lastGrid = grid;
            s_lastPos = pos;
        }

        private static bool IsLast(InventoryGrid grid, Vector2i pos)
        {
            return s_lastGrid == grid && s_lastPos.x == pos.x && s_lastPos.y == pos.y;
        }

        private static void Reset()
        {
            s_lastGrid = null;
            s_pressGrid = null;
            s_spreading = false;
        }

        /// <summary>
        /// Places up to <paramref name="amount"/> units of the stack in hand in the slot, never swapping stacks (unlike
        /// InventoryGrid.DropItem). Returns the number of units actually placed.
        /// </summary>
        internal static int MoveToCell(InventoryGui gui, InventoryGrid grid, Vector2i pos, int amount, bool emptyOnly)
        {
            ItemDrop.ItemData item = gui.m_dragItem;
            if (!gui.m_dragInventory.ContainsItem(item))
            {
                gui.SetupDragItem(null, null, 1);
                return 0;
            }
            Inventory target = grid.GetInventory();
            ItemDrop.ItemData itemAt = target.GetItemAt(pos.x, pos.y);
            if (itemAt == item || (emptyOnly && itemAt != null))
                return 0;

            // AddItem may place only part of it (target stack almost full) and return false: the difference is counted.
            int before = item.m_stack;
            target.MoveItemToThis(gui.m_dragInventory, item, amount, pos.x, pos.y);
            int moved = before - item.m_stack;
            if (moved == 0)
                return 0;

            gui.m_moveItemEffects.Create(gui.transform.position, Quaternion.identity);
            gui.m_dragAmount = Mathf.Min(gui.m_dragAmount - moved, item.m_stack);
            if (gui.m_dragAmount <= 0)
                gui.SetupDragItem(null, null, 1);
            gui.UpdateCraftingPanel();
            return moved;
        }

        /// <summary>
        /// Alt + click on a stack of the same item as the one in hand: 1 more unit in hand. If it is another stack, the
        /// unit is first moved to the drag's original stack (the hand references a single stack only).
        /// </summary>
        private static void TakeOneMore(InventoryGui gui, InventoryGrid grid, ItemDrop.ItemData item)
        {
            ItemDrop.ItemData drag = gui.m_dragItem;
            if (item != drag)
            {
                if (drag.GetSpaceLeftInStack() <= 0)
                    return;
                gui.m_dragInventory.MoveItemToThis(grid.GetInventory(), item, 1, drag.m_gridPos.x, drag.m_gridPos.y);
            }
            if (gui.m_dragAmount >= drag.m_stack)
                return;
            gui.m_dragAmount++;
            gui.m_moveItemEffects.Create(gui.transform.position, Quaternion.identity);
        }

        /// <summary>Slot under the mouse in the player grid, otherwise in the chest's grid if it is open.</summary>
        private static InventoryElement GetHovered(InventoryGui gui, out InventoryGrid grid)
        {
            grid = gui.m_playerGrid;
            InventoryElement element = grid.GetHoveredElement();
            if (element == null && gui.m_containerGrid.gameObject.activeInHierarchy)
            {
                grid = gui.m_containerGrid;
                element = grid.GetHoveredElement();
            }
            return element;
        }

        /// <summary>Simple click released without dragging: the game drops the whole stack on the clicked slot.</summary>
        private static void ForwardPendingClick(InventoryGui gui)
        {
            InventoryGrid grid = s_pressGrid;
            Vector2i pos = s_pressPos;
            s_pressGrid = null;
            if (gui.m_dragGo == null)
                return;
            s_forwarding = true;
            try
            {
                gui.OnSelectedItem(grid, grid.GetInventory().GetItemAt(pos.x, pos.y), pos, InventoryGrid.Modifier.Select);
            }
            finally
            {
                s_forwarding = false;
            }
        }

        /// <summary>Click on a slot: take 1 (Alt), place 1 (Ctrl), split toward the slot (Shift), or deferred click.</summary>
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.OnSelectedItem),
            new System.Type[] { typeof(InventoryGrid), typeof(ItemDrop.ItemData), typeof(Vector2i), typeof(InventoryGrid.Modifier) })]
        private static class OnSelectedItemPatch
        {
            private static bool Prefix(InventoryGui __instance, InventoryGrid grid, ItemDrop.ItemData item,
                Vector2i pos, InventoryGrid.Modifier mod)
            {
                if (s_forwarding || !IsActive(__instance) || Player.m_localPlayer == null || Player.m_localPlayer.IsTeleporting())
                    return true;
                bool alt = IsAltHeld();
                if (__instance.m_dragGo == null)
                {
                    if (!alt || item == null || item.m_stack <= 1)
                        return true;
                    __instance.SetupDragItem(item, grid.GetInventory(), 1);
                    return false;
                }
                if (!CanSpreadDrag(__instance))
                    return true;
                if (alt && item != null && item.IsSameType(__instance.m_dragItem))
                    TakeOneMore(__instance, grid, item);
                else if (alt || mod == InventoryGrid.Modifier.Move)
                    MoveToCell(__instance, grid, pos, 1, emptyOnly: false);
                else if (mod == InventoryGrid.Modifier.Split)
                    StackDragSplit.Open(__instance, grid, pos);
                else if (!StackDragGather.TryGather(__instance, grid, pos))
                {
                    s_pressGrid = grid;
                    s_pressPos = pos;
                }
                return false;
            }

            /// <summary>The clicked slot (take or drop) must not be sprinkled by the drag that follows.</summary>
            private static void Postfix(InventoryGrid grid, Vector2i pos)
            {
                Remember(grid, pos);
                StackDragGather.NoteClick(grid, pos);
            }
        }

        /// <summary>Dragging with the left button held and a stack in hand: 1 unit on each new empty slot passed over.</summary>
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.UpdateItemDrag), new System.Type[0])]
        private static class UpdateItemDragPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (!IsActive(__instance) || !ZInput.GetMouseButton(0) || !CanSpreadDrag(__instance))
                {
                    if (s_pressGrid != null && !s_spreading && IsActive(__instance))
                        ForwardPendingClick(__instance);
                    Reset();
                    return;
                }
                InventoryElement element = GetHovered(__instance, out InventoryGrid grid);
                if (element == null || IsLast(grid, element.Position))
                    return;
                Remember(grid, element.Position);
                // Frame of the click: OnSelectedItem handles the slot (the order relative to the EventSystem is not guaranteed).
                if (ZInput.GetMouseButtonDown(0))
                    return;
                if (s_pressGrid != null && !s_spreading)
                {
                    s_spreading = true;
                    MoveToCell(__instance, s_pressGrid, s_pressPos, 1, emptyOnly: true);
                }
                MoveToCell(__instance, grid, element.Position, 1, emptyOnly: true);
            }
        }
    }
}
