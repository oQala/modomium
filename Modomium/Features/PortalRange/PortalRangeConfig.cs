using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.PortalRange
{
    /// <summary>Portal activation range settings.</summary>
    internal static class PortalRangeConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> ActivationRange { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("PortalRange", "Enabled", true,
                new ConfigDescription("Shortens the distance at which a portal lights up when a player comes near.",
                    null, new SettingLabel("Enabled")));
            ActivationRange = config.Bind("PortalRange", "ActivationRange", 2f,
                new ConfigDescription("Distance, in metres, at which a player lights up the glow and hum of the portal (vanilla: 5).",
                    new AcceptableValueRange<float>(0.5f, 10f), new SettingLabel("Activation range (m)")));
        }
    }
}
