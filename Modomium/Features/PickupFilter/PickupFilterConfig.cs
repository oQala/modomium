using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.PickupFilter
{
    /// <summary>Auto-pickup filter settings.</summary>
    internal static class PickupFilterConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        /// <summary>Not shown in the settings window (no <see cref="SettingLabel"/>): .cfg only.</summary>
        public static ConfigEntry<string> LegacyKey { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("PickupFilter", "Enabled", true,
                new ConfigDescription("With the inventory open, hovering over an item (inventory or chest) and "
                    + "pressing the auto-pickup key (V) stops that type of item from being picked up automatically; "
                    + "press again to allow it again. Each character has its own list. "
                    + "Picking up by hand (E) still works.",
                    null, new SettingLabel("Enabled")));
            LegacyKey = config.Bind("PickupFilter", "LegacyKey", "",
                "Key used by a previous version of the data for the character's list, read when the current one is "
                + "absent; replaced by the current key at the first change of the list (empty: none).");
        }
    }
}
