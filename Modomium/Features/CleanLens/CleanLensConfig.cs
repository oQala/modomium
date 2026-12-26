using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.CleanLens
{
    /// <summary>Lens stains settings.</summary>
    internal static class CleanLensConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("CleanLens", "Enabled", true,
                new ConfigDescription("Removes the stains that show on the screen over bright lights, as on a dirty camera "
                    + "lens. The glow around the lights stays.",
                    null, new SettingLabel("Enabled")));
        }
    }
}
