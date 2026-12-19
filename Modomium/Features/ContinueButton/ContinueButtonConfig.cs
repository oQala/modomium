using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.ContinueButton
{
    /// <summary>Settings of the "Continue button in the main menu" feature.</summary>
    internal static class ContinueButtonConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ContinueButton", "Enabled", true,
                new ConfigDescription("Main menu: a \"Continue\" button that starts the last game again (server or local "
                    + "world) with the last character, without going through the menus.",
                    null, new SettingLabel("Enabled")));
        }
    }
}
