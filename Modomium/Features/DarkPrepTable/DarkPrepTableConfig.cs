using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.DarkPrepTable
{
    /// <summary>Settings of the dark wood Food Preparation Table.</summary>
    internal static class DarkPrepTableConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> Brightness { get; private set; }
        public static ConfigEntry<float> Saturation { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("DarkPrepTable", "Enabled", true,
                new ConfigDescription("Food Preparation Table in dark wood: same texture, darkened (only visible to you).",
                    null, new SettingLabel("Enabled")));
            Brightness = config.Bind("DarkPrepTable", "Brightness", 0.25f,
                new ConfigDescription("Brightness of the Food Preparation Table's wood (1: game unchanged, 0.25 by default).",
                    new AcceptableValueRange<float>(0.05f, 1f), new SettingLabel("Wood brightness", livePreview: true)));
            Saturation = config.Bind("DarkPrepTable", "Saturation", 1.3f,
                new ConfigDescription("Saturation of the Food Preparation Table's wood (1: game unchanged, 1.3 by default).",
                    new AcceptableValueRange<float>(0.5f, 2f), new SettingLabel("Wood saturation", livePreview: true)));
        }
    }
}
