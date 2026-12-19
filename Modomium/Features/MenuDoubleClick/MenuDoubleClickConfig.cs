using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.MenuDoubleClick
{
    /// <summary>Settings of the "double-click in the main menu lists" feature.</summary>
    internal static class MenuDoubleClickConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> DoubleClickSeconds { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("MenuDoubleClick", "Enabled", true,
                new ConfigDescription("Main menu: double-clicking a world starts it, double-clicking a server joins it "
                    + "(same effect as the Start / Connect button, only if that button is active).",
                    null, new SettingLabel("Enabled")));
            DoubleClickSeconds = config.Bind("MenuDoubleClick", "DoubleClickSeconds", 0.4f,
                new ConfigDescription("Longest time between the two clicks of a double-click, in seconds.",
                    new AcceptableValueRange<float>(0.1f, 1f))); // cfg only, not in the settings window
        }
    }
}
