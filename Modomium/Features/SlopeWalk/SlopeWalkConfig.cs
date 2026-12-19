using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.SlopeWalk
{
    /// <summary>Settings of slopes without sliding.</summary>
    internal static class SlopeWalkConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<int> MaxAngle { get; private set; }
        public static ConfigEntry<int> MaxSlowdownPercent { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("SlopeWalk", "Enabled", true,
                new ConfigDescription("Removes sliding on slopes, replaced by a slight slowdown when going uphill.",
                    null, new SettingLabel("Enabled")));
            MaxAngle = config.Bind("SlopeWalk", "MaxAngle", 60,
                new ConfigDescription("Slope, in degrees, up to which you no longer slide (the game slides from 38°). Beyond it, the game's behaviour: "
                    + "you get through by running, using stamina.",
                    new AcceptableValueRange<int>(38, 85), new SettingLabel("Maximum slope (°)")));
            MaxSlowdownPercent = config.Bind("SlopeWalk", "MaxSlowdownPercent", 30,
                new ConfigDescription("Slowdown reached at the maximum slope when walking straight up, as a percentage of the speed. "
                    + "Gradual from 20°, none across the slope or downhill.",
                    new AcceptableValueRange<int>(0, 75), new SettingLabel("Maximum uphill slowdown (%)")));
        }
    }
}
