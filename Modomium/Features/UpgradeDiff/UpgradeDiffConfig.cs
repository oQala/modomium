using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.UpgradeDiff
{
    /// <summary>Upgrade stat differences settings.</summary>
    internal static class UpgradeDiffConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("UpgradeDiff", "Enabled", true,
                new ConfigDescription("Upgrade tab: next to each value that changes (armour, durability, damage, block…), "
                    + "the difference with the current item in green (+) or red (−).",
                    null, new SettingLabel("Enabled")));
        }
    }
}
