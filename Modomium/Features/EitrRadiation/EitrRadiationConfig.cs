using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.EitrRadiation
{
    /// <summary>Harmless eitr radiation settings.</summary>
    internal static class EitrRadiationConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("EitrRadiation", "Enabled", true,
                new ConfigDescription("The particles given off by a running Eitr Refinery and by refined Eitr on the ground "
                    + "or on an item stand no longer damage buildings or hurt anyone (they stay visible).",
                    null, new SettingLabel("Enabled")));
        }
    }
}
