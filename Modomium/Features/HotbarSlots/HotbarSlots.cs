using BepInEx.Configuration;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.HotbarSlots
{
    /// <summary>
    /// Two more hotbar slots without changing the inventory: slots 9 and 10 of the hotbar are two chosen cells of the
    /// grid (outside the first row). For the hotbar, their position is projected to (8,0) and (9,0) for the duration
    /// of <c>UpdateIcons</c>, which then draws 10 slots as if the first row had 10.
    /// </summary>
    internal static class HotbarSlots
    {
        public const int VanillaCount = 8;
        public const int ExtraCount = 2;

        public static bool Active => HotbarSlotsConfig.Enabled.Value;

        private static ConfigEntry<string> CellEntry(int slot) => slot == 0 ? HotbarSlotsConfig.Slot9Cell : HotbarSlotsConfig.Slot10Cell;

        /// <summary>Grid cell of the extra slot <paramref name="slot"/> (0 or 1).</summary>
        public static Vector2i Cell(int slot)
        {
            var parts = CellEntry(slot).Value.Split(',');
            if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out int x) && int.TryParse(parts[1].Trim(), out int y) && y > 0)
                return new Vector2i(x, y);
            return new Vector2i(slot, 1);
        }

        /// <summary>Extra slot targeting the cell, or -1.</summary>
        public static int SlotOf(Vector2i cell)
        {
            for (int slot = 0; slot < ExtraCount; slot++)
                if (Cell(slot) == cell)
                    return slot;
            return -1;
        }

        /// <summary>
        /// New target for a slot; if the other slot already targeted this cell, they swap.
        /// Refused on the first row, already served by keys 1 to 8.
        /// </summary>
        public static void Rebind(Player player, int slot, Vector2i cell)
        {
            if (cell.y == 0)
            {
                // i18n: shown when trying to bind the extra hotbar key (9 or 0) to a slot of the inventory's first row.
                player.Message(MessageHud.MessageType.Center, L.T("The first row already has keys 1 to 8"));
                return;
            }
            int other = SlotOf(cell);
            if (other >= 0 && other != slot)
                CellEntry(other).Value = CellEntry(slot).Value;
            CellEntry(slot).Value = cell.x + "," + cell.y;
            // i18n: confirmation after binding a hotbar key to an inventory slot. {0} = key (e.g. 9), {1} = column number, {2} = row number.
            string text = L.T("Key {0}: slot {1} of row {2}", Label(VanillaCount + slot), cell.x + 1, cell.y + 1);
            player.Message(MessageHud.MessageType.Center, text);
        }

        /// <summary>Item in the extra slot <paramref name="slot"/> (0 or 1), or null.</summary>
        public static ItemDrop.ItemData ItemIn(Inventory inventory, int slot)
        {
            var cell = Cell(slot);
            return inventory.GetItemAt(cell.x, cell.y);
        }

        /// <summary>Key pressed this frame for an added slot (1 = 9th slot, 2 = 10th); 0 otherwise.</summary>
        public static int PressedSlot()
        {
            if (IsPressed(HotbarSlotsConfig.Slot9Key.Value))
                return 1;
            if (IsPressed(HotbarSlotsConfig.Slot10Key.Value))
                return 2;
            return 0;
        }

        /// <summary>Read through <c>ZInput</c> rather than <c>KeyboardShortcut.IsDown</c> (Input System since 1.0).</summary>
        private static bool IsPressed(KeyboardShortcut shortcut)
        {
            if (shortcut.MainKey == KeyCode.None || !ZInput.GetKeyDown(shortcut.MainKey))
                return false;
            foreach (var modifier in shortcut.Modifiers)
                if (!ZInput.GetKey(modifier))
                    return false;
            return true;
        }

        /// <summary>Label of hotbar slot <paramref name="index"/>: "1" to "8", then the configured key.</summary>
        public static string Label(int index)
        {
            if (index < VanillaCount)
                return (index + 1).ToString();
            var key = (index == VanillaCount ? HotbarSlotsConfig.Slot9Key : HotbarSlotsConfig.Slot10Key).Value.MainKey;
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9)
                return ((int)(key - KeyCode.Alpha0)).ToString();
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9)
                return "N" + (int)(key - KeyCode.Keypad0);
            return key.ToString();
        }
    }
}
