using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.UtilitySlots
{
    /// <summary>Settings of the "several utility items worn together" feature.</summary>
    internal static class UtilitySlotsConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<int> MaxItems { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("UtilitySlots", "Enabled", true,
                new ConfigDescription("Lets you wear several utility items at once (Megingjord, Wishbone, Wisplight).",
                    null, new SettingLabel("Enabled")));
            MaxItems = config.Bind("UtilitySlots", "MaxItems", 3,
                new ConfigDescription("Number of utility items worn together (vanilla: 1). Beyond that, equipping an item removes the one equipped the longest.",
                    new AcceptableValueRange<int>(1, 3), new SettingLabel("Utility items worn")));
        }
    }
}
