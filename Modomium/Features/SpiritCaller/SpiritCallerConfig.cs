using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.SpiritCaller
{
    /// <summary>Settings of the Spirit Caller's summons: dismissal, distance kept, walking through them.</summary>
    internal static class SpiritCallerConfig
    {
        public static ConfigEntry<bool> Dismiss { get; private set; }
        public static ConfigEntry<bool> KeepDistance { get; private set; }
        public static ConfigEntry<float> Distance { get; private set; }
        public static ConfigEntry<bool> WalkThrough { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Dismiss = config.Bind("SpiritCaller", "Dismiss", true,
                new ConfigDescription("With the Spirit Caller in hand, the sit key (X) dismisses the summon you are aiming at, if it is yours.",
                    null, new SettingLabel("Dismiss with the sit key")));
            KeepDistance = config.Bind("SpiritCaller", "KeepDistance", true,
                new ConfigDescription("Outside combat, the summons of the Spirit Caller keep their distance from the player they follow, "
                    + "and step aside when any player walks into them.",
                    null, new SettingLabel("Summons keep their distance")));
            Distance = config.Bind("SpiritCaller", "Distance", 3f,
                new ConfigDescription("Distance kept by the summons, in metres, measured from the edge of their body.",
                    new AcceptableValueRange<float>(2f, 8f), new SettingLabel("Distance kept (m)")));
            WalkThrough = config.Bind("SpiritCaller", "WalkThrough", true,
                new ConfigDescription("When a summon, yours or another player's, blocks your way and cannot move aside, you walk through it.",
                    null, new SettingLabel("Walk through a summon in the way")));
        }
    }
}
