using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.MapExplore
{
    /// <summary>Map discovery radius settings.</summary>
    internal static class MapExploreConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> LandFactor { get; private set; }
        public static ConfigEntry<float> BoatFactor { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("MapExplore", "Enabled", true,
                new ConfigDescription("Multiplies the map discovery radius around the player (vanilla: 100 m).",
                    null, new SettingLabel("Enabled")));
            LandFactor = config.Bind("MapExplore", "LandFactor", 3f,
                new ConfigDescription("Discovery radius factor on foot.",
                    new AcceptableValueRange<float>(1f, 10f), new SettingLabel("Factor on foot")));
            BoatFactor = config.Bind("MapExplore", "BoatFactor", 5f,
                new ConfigDescription("Discovery radius factor aboard a ship.",
                    new AcceptableValueRange<float>(1f, 10f), new SettingLabel("Factor on a ship")));
        }
    }
}
