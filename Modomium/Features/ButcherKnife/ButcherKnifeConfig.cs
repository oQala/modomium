using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.ButcherKnife
{
    /// <summary>Butcher knife settings.</summary>
    internal static class ButcherKnifeConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ButcherKnife", "Enabled", true,
                new ConfigDescription("The butcher knife (and any weapon meant only for tamed animals) only hits the creature "
                    + "you are aiming at; with no creature aimed at, it hits nothing.",
                    null, new SettingLabel("Enabled")));
        }
    }
}
