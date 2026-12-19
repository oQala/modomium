using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;
using UnityEngine;

namespace Modomium.Features.HotbarSlots
{
    /// <summary>Settings of the "hotbar slots 9 and 0" feature.</summary>
    internal static class HotbarSlotsConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<bool> RecenterBar { get; private set; }
        public static ConfigEntry<KeyboardShortcut> Slot9Key { get; private set; }
        public static ConfigEntry<KeyboardShortcut> Slot10Key { get; private set; }
        /// <summary>Grid cell of each slot, "column,row" from 0 (row 0 = vanilla hotbar, excluded).</summary>
        public static ConfigEntry<string> Slot9Cell { get; private set; }
        public static ConfigEntry<string> Slot10Cell { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("HotbarSlots", "Enabled", true,
                new ConfigDescription("Two more hotbar slots: two inventory slots (by default the first two of the 2nd row) "
                    + "are used with keys 9 and 0 and shown in the hotbar. "
                    + "With the inventory open, hovering over a slot and pressing the key makes it the new target.",
                    null, new SettingLabel("Enabled")));
            RecenterBar = config.Bind("HotbarSlots", "RecenterBar", true,
                new ConfigDescription("Shifts the hotbar one slot to the left so that it stays centred with 10 slots.",
                    null, new SettingLabel("Recentred hotbar")));
            Slot9Key = config.Bind("HotbarSlots", "Slot9Key", new KeyboardShortcut(KeyCode.Alpha9),
                "Key of the 9th hotbar slot.");
            Slot10Key = config.Bind("HotbarSlots", "Slot10Key", new KeyboardShortcut(KeyCode.Alpha0),
                "Key of the 10th hotbar slot.");
            Slot9Cell = config.Bind("HotbarSlots", "Slot9Cell", "0,1",
                "Inventory slot of the 9th hotbar slot, \"column,row\" from 0 (set in game: hover + key).");
            Slot10Cell = config.Bind("HotbarSlots", "Slot10Cell", "1,1",
                "Inventory slot of the 10th hotbar slot, \"column,row\" from 0 (set in game: hover + key).");
        }
    }
}
