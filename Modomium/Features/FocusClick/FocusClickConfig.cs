using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.FocusClick
{
    /// <summary>Settings of the "ignore the click that brings the window back into focus" feature.</summary>
    internal static class FocusClickConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> IgnoreSeconds { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("FocusClick", "Enabled", true,
                new ConfigDescription("When you click the game window to bring it back into focus, that click "
                    + "does not attack, block, interact or place a building piece.",
                    null, new SettingLabel("Enabled")));
            IgnoreSeconds = config.Bind("FocusClick", "IgnoreSeconds", 0.3f,
                new ConfigDescription("How long clicks are ignored after the window regains focus, in seconds.",
                    new AcceptableValueRange<float>(0.1f, 1f), new SettingLabel("Ignore duration (s)")));
        }
    }
}
