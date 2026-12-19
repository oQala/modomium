using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.TooltipStyle
{
    /// <summary>Tooltip style settings.</summary>
    internal static class TooltipStyleConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> BackgroundOpacity { get; private set; }
        public static ConfigEntry<int> CornerRadius { get; private set; }
        public static ConfigEntry<float> BorderOpacity { get; private set; }
        public static ConfigEntry<bool> LogHierarchy { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("TooltipStyle", "Enabled", true,
                new ConfigDescription("Framed tooltips (items, crafting, skills): more opaque background, rounded corners, "
                    + "subtle border.",
                    null, new SettingLabel("Enabled")));
            BackgroundOpacity = config.Bind("TooltipStyle", "BackgroundOpacity", 1f,
                new ConfigDescription("Background opacity (0: invisible, 1: opaque; the game tints its background to 0.95 on "
                    + "a sprite that is itself translucent).",
                    new AcceptableValueRange<float>(0f, 1f), new SettingLabel("Background opacity")));
            CornerRadius = config.Bind("TooltipStyle", "CornerRadius", 14,
                new ConfigDescription("Corner radius in pixels (0: vanilla shape, no border).",
                    new AcceptableValueRange<int>(0, 32), new SettingLabel("Corner radius (px)")));
            BorderOpacity = config.Bind("TooltipStyle", "BorderOpacity", 0.35f,
                new ConfigDescription("Opacity of the 1 px light border (0: no border).",
                    new AcceptableValueRange<float>(0f, 1f), new SettingLabel("Border opacity")));
            LogHierarchy = config.Bind("TooltipStyle", "LogHierarchy", false,
                "Diagnostics: writes to the log the hierarchy of each tooltip created (objects, images, sizes).");
        }
    }
}
