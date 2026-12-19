using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.SmoothShading
{
    /// <summary>Smooth shading settings.</summary>
    internal static class SmoothShadingConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("SmoothShading", "Enabled", false,
                new ConfigDescription("Lighting in the game's style, without the colour bands its stepped shading leaves "
                    + "on scenery, buildings and characters.",
                    null, new SettingLabel("Enabled")));
        }
    }
}
