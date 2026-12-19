using BepInEx.Configuration;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>Settings of the Modomium window feature (button in the menus, mod settings in game).</summary>
    internal static class SettingsMenuConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<bool> DumpHierarchy { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("SettingsMenu", "Enabled", true,
                "\"Modomium\" button in the main menu and the Esc menu, opening the mod settings in a window styled "
                + "like the Settings menu.");
            DumpHierarchy = config.Bind("SettingsMenu", "DumpHierarchy", false,
                "Write the hierarchy of the Settings prefab to the BepInEx log when the window opens. For debugging.");
        }
    }
}
