using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.FoodMarker
{
    /// <summary>Settings of the colored marker in front of dishes.</summary>
    internal static class FoodMarkerConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<string> Glyph { get; private set; }
        public static ConfigEntry<int> GlyphScale { get; private set; }

        public static void Bind(ConfigFile config)
        {
            const string section = "FoodMarker";
            Enabled = config.Bind(section, "Enabled", true,
                new ConfigDescription("Puts a coloured dot for each main stat in front of dish names: red health, " +
                    "yellow stamina, blue Eitr (several dots for a mixed dish). " +
                    "A raw dish is marked after its cooked version.",
                    null, new SettingLabel("Enabled")));
            Glyph = config.Bind(section, "Glyph", "●",
                "Character of the marker. Change it if the game's font shows it as a square (e.g. • or ■).");
            GlyphScale = config.Bind(section, "GlyphScale", 70,
                new ConfigDescription("Size of the marker as a percentage of the text size.",
                    new AcceptableValueRange<int>(20, 200), new SettingLabel("Marker size (%)")));
        }
    }
}
