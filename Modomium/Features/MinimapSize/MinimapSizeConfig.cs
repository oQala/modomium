using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.MinimapSize
{
    /// <summary>Minimap size settings.</summary>
    internal static class MinimapSizeConfig
    {
        public const float MinScale = 0.5f;
        public const float MaxScale = 3f;

        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> Scale { get; private set; }
        public static ConfigEntry<float> Step { get; private set; }
        public static ConfigEntry<float> MinZoom { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("MinimapSize", "Enabled", true,
                new ConfigDescription("Shift + map zoom keys (numpad + / - by default) enlarges / shrinks the HUD minimap "
                    + "(holding the key repeats), with the same terrain per pixel and icons at the same size; the status "
                    + "effect icons are pushed to the left.",
                    null, new SettingLabel("Enabled")));
            Scale = config.Bind("MinimapSize", "Scale", 1f,
                new ConfigDescription("Scale factor of the minimap, changed in game with Shift + map zoom keys.",
                    new AcceptableValueRange<float>(MinScale, MaxScale), new SettingLabel("Scale", livePreview: true)));
            Step = config.Bind("MinimapSize", "Step", 0.1f,
                new ConfigDescription("Change of the scale factor at each step (press, or repeat while holding the key).",
                    new AcceptableValueRange<float>(0.05f, 0.5f), new SettingLabel("Scale step", advanced: true)));
            MinZoom = config.Bind("MinimapSize", "MinZoom", 0.0025f,
                new ConfigDescription("Maximum zoom in of the minimap (fraction of the map shown, at scale 1). "
                    + "Vanilla: 0.01, which is also the starting zoom; each zoom step divides by 2 (0.0025 = 2 more steps).",
                    new AcceptableValueRange<float>(0.001f, 0.01f), new SettingLabel("Maximum zoom in", advanced: true)));
        }
    }
}
