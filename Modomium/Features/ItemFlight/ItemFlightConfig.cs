using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.ItemFlight
{
    /// <summary>Settings of the animation of ingredients flying from chests to the station.</summary>
    internal static class ItemFlightConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<bool> ShowOthers { get; private set; }
        public static ConfigEntry<float> MinDuration { get; private set; }
        public static ConfigEntry<float> MaxDuration { get; private set; }
        public static ConfigEntry<int> MaxPerType { get; private set; }
        public static ConfigEntry<float> TrailLinger { get; private set; }
        public static ConfigEntry<float> TrailDensity { get; private set; }
        public static ConfigEntry<float> TrailSize { get; private set; }
        public static ConfigEntry<float> TrailSpread { get; private set; }
        public static ConfigEntry<int> MaxInFlight { get; private set; }
        public static ConfigEntry<string> TrailItem { get; private set; }
        public static ConfigEntry<string> TrailSystem { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ItemFlight", "Enabled", true,
                new ConfigDescription("Ingredients taken from chests fly to the station, the piece being built or the "
                    + "player, with a particle trail.",
                    null, new SettingLabel("Enabled")));
            ShowOthers = config.Bind("ItemFlight", "ShowOthers", true,
                new ConfigDescription("Also shows the items of other players who have Modomium (crafting, building, fires, "
                    + "quick stash), when their chests are loaded on your side.",
                    null, new SettingLabel("Other players' flights")));
            MinDuration = config.Bind("ItemFlight", "MinDuration", 1.5f,
                new ConfigDescription("Flight duration, in seconds, for a chest close by.",
                    new AcceptableValueRange<float>(0.5f, 10f), new SettingLabel("Minimum duration (s)")));
            MaxDuration = config.Bind("ItemFlight", "MaxDuration", 3f,
                new ConfigDescription("Flight duration, in seconds, for a chest at the edge of the CraftFromChests range.",
                    new AcceptableValueRange<float>(0.5f, 15f), new SettingLabel("Maximum duration (s)")));
            MaxPerType = config.Bind("ItemFlight", "MaxPerType", 10,
                new ConfigDescription("Maximum number of animated copies of the same ingredient: they fly in a line "
                    + "along the same path, and only one carries the trail.",
                    new AcceptableValueRange<int>(1, 20), new SettingLabel("Copies per ingredient", advanced: true)));
            TrailLinger = config.Bind("ItemFlight", "TrailLinger", 10f,
                new ConfigDescription("Lifetime, in seconds, of each trail particle (the trail fades behind the item at this rate).",
                    new AcceptableValueRange<float>(1f, 30f), new SettingLabel("Trail persistence (s)", advanced: true)));
            TrailDensity = config.Bind("ItemFlight", "TrailDensity", 23f,
                new ConfigDescription("Trail particles emitted per metre travelled.",
                    new AcceptableValueRange<float>(1f, 60f), new SettingLabel("Trail density (per m)", advanced: true)));
            TrailSize = config.Bind("ItemFlight", "TrailSize", 0.22f,
                new ConfigDescription("Size of the trail particles, relative to their original size in the projectile.",
                    new AcceptableValueRange<float>(0.05f, 2f), new SettingLabel("Particle size", advanced: true)));
            TrailSpread = config.Bind("ItemFlight", "TrailSpread", 0.04f,
                new ConfigDescription("Radius, in metres, around the flight line within which particles appear.",
                    new AcceptableValueRange<float>(0f, 0.5f), new SettingLabel("Particle spread (m)", advanced: true)));
            MaxInFlight = config.Bind("ItemFlight", "MaxInFlight", 60,
                new ConfigDescription("Maximum number of items in flight at the same time (further ones are not animated).",
                    new AcceptableValueRange<int>(1, 200), new SettingLabel("Maximum items in flight", advanced: true)));
            TrailItem = config.Bind("ItemFlight", "TrailItem", "ArrowFire",
                "Prefab name of the arrow or bolt whose projectile trail is reused "
                + "(ArrowFire, ArrowFrost, ArrowPoison, ArrowSilver, BoltIron, etc.). cfg file only.");
            TrailSystem = config.Bind("ItemFlight", "TrailSystem", "flames",
                "Name of the particle system kept in this projectile (fire arrow: trail, flames, flames_local, flare). "
                + "cfg file only.");
        }
    }
}
