using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.Grappling
{
    /// <summary>Grappling hook settings: fixed field of view, pull on click.</summary>
    internal static class GrapplingConfig
    {
        public static ConfigEntry<bool> FixedFov { get; private set; }
        public static ConfigEntry<bool> ClickPull { get; private set; }

        public static void Bind(ConfigFile config)
        {
            FixedFov = config.Bind("Grappling", "FixedFov", true,
                new ConfigDescription("The field of view no longer changes while you pull yourself with the grappling hook.",
                    null, new SettingLabel("Fixed field of view")));
            ClickPull = config.Bind("Grappling", "ClickPull", true,
                new ConfigDescription("With the grappling hook attached, left click (attack) pulls you towards the anchor point again, "
                    + "even on the ground, for the same stamina cost as a jump.",
                    null, new SettingLabel("Pull on click")));
        }
    }
}
