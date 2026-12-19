using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.FastPortal
{
    /// <summary>Fast portals settings.</summary>
    internal static class FastPortalConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> FadeSeconds { get; private set; }
        public static ConfigEntry<float> SettleSeconds { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("FastPortal", "Enabled", true,
                new ConfigDescription("Portals teleport you as soon as the screen is black and the arrival area is loaded, without the fixed 8 s wait.",
                    null, new SettingLabel("Enabled")));
            FadeSeconds = config.Bind("FastPortal", "FadeSeconds", 0.5f,
                new ConfigDescription("Duration of each fade to black during a teleport, in seconds (vanilla: 1).",
                    new AcceptableValueRange<float>(0f, 3f), new SettingLabel("Fade duration (s)")));
            SettleSeconds = config.Bind("FastPortal", "SettleSeconds", 1f,
                new ConfigDescription("When the destination was not already loaded on departure: extra delay, in seconds, after the "
                    + "arrival area is fully loaded (neighbouring zones and distant objects included).",
                    new AcceptableValueRange<float>(0f, 5f), new SettingLabel("Delay after loading (s)")));
        }
    }
}
