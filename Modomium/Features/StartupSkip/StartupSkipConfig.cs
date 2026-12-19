using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.StartupSkip
{
    /// <summary>Settings of the "quick start" feature.</summary>
    internal static class StartupSkipConfig
    {
        public static ConfigEntry<bool> SkipLogos { get; private set; }

        public static void Bind(ConfigFile config)
        {
            SkipLogos = config.Bind("StartupSkip", "SkipLogos", true,
                new ConfigDescription("Skips the Coffee Stain and Iron Gate logos when the game starts (2 s each).",
                    null, new SettingLabel("Skip the logos", restartRequired: true)));
        }
    }
}
