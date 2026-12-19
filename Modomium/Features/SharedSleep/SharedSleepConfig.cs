using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.SharedSleep
{
    /// <summary>Settings of skipping the night when half the group is in bed (fixed threshold, intended).</summary>
    internal static class SharedSleepConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("SharedSleep", "Enabled", true,
                new ConfigDescription("The night passes as soon as half of the connected players (rounded up) sleep in a bed. "
                    + "Awake players need the mod: an awake player without it keeps the night from passing, "
                    + "as in the base game.",
                    null, new SettingLabel("Enabled")));
        }
    }
}
