using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.ManualChest
{
    /// <summary>Manual chests settings ("Auto chest" button of the chest panel, E held with a chest open).</summary>
    internal static class ManualChestConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        /// <summary>Not shown in the settings window (no <see cref="SettingLabel"/>): .cfg only.</summary>
        public static ConfigEntry<string> LegacyKey { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ManualChest", "Enabled", true,
                new ConfigDescription("The \"Place stacks\" button of the chest panel becomes \"Auto chest: yes / no\": "
                    + "a manual chest is ignored by quick stash, crafting and fuel from chests (the setting is stored on "
                    + "the chest). Stacks are then placed by holding E with the chest open, without closing it; a short "
                    + "press closes it as usual. Disabled: vanilla button and E, a chest already set to manual stays manual.",
                    null, new SettingLabel("Enabled")));
            LegacyKey = config.Bind("ManualChest", "LegacyKey", "",
                "Key used by a previous version of the data for the manual flag of a chest, read when a chest has no "
                + "current flag (empty: none).");
        }
    }
}
