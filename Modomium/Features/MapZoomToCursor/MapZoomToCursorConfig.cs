using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.MapZoomToCursor
{
    /// <summary>Settings of zooming the large map towards the cursor.</summary>
    internal static class MapZoomToCursorConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("MapZoomToCursor", "Enabled", true,
                new ConfigDescription("On the large map, zooming (mouse wheel, zoom keys) zooms towards the point under the cursor "
                    + "instead of the centre of the screen. No effect with a gamepad or a touch screen.",
                    null, new SettingLabel("Enabled")));
        }
    }
}
