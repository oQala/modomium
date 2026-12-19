using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.QuickStash
{
    /// <summary>Settings of the "quick stash" feature, to nearby chests.</summary>
    internal static class QuickStashConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("QuickStash", "Enabled", true,
                new ConfigDescription("With the inventory open, Ctrl + click on an item stores it in the nearest chest "
                    + "that already holds some (CraftFromChests range); what does not fit goes to the next chests "
                    + "holding some, the rest stays in the inventory (\"It's full\"). Without a suitable chest, "
                    + "the item is dropped as usual. Dragging an item out of the inventory always drops it, as in the game.",
                    null, new SettingLabel("Enabled")));
        }
    }
}
