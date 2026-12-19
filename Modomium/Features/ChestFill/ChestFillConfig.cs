using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.ChestFill
{
    /// <summary>Settings of the top-down filling of chests and of the inventory.</summary>
    internal static class ChestFillConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<bool> PlayerInventory { get; private set; }
        public static ConfigEntry<bool> GroupStacks { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ChestFill", "Enabled", true,
                new ConfigDescription("Items put in a chest (Ctrl + click, E held, Place stacks…) take the first free slot "
                    + "starting from the top left, instead of the bottom; the stack to top up is the one furthest up and left.",
                    null, new SettingLabel("Enabled")));
            PlayerInventory = config.Bind("ChestFill", "PlayerInventory", true,
                new ConfigDescription("Same in the player's inventory: materials, food, armour… fill rows 2 to 4 "
                    + "from top to bottom, the hotbar (and slots 9 and 0) last. Weapons and tools always go to the top, as in the game.",
                    null, new SettingLabel("Also in the inventory")));
            GroupStacks = config.Bind("ChestFill", "GroupStacks", true,
                new ConfigDescription("A new stack of an item already present (full stacks) is placed next to the existing stacks: "
                    + "at the end of the longest horizontal run (otherwise vertical); full row → the row below, then above. "
                    + "A chest sorted in columns (more vertical than horizontal neighbours) is treated in columns: at the end of the "
                    + "column, otherwise the column to the right. Independent of the top-down filling. In the inventory, the hotbar "
                    + "and slots 9 and 0 are ignored.",
                    null, new SettingLabel("Group stacks")));
        }
    }
}
