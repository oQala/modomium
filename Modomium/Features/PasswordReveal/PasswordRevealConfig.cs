using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.PasswordReveal
{
    /// <summary>Settings of the "show the server password" feature.</summary>
    internal static class PasswordRevealConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<bool> ShowPassword { get; private set; }
        public static ConfigEntry<string> ShowLabel { get; private set; }
        public static ConfigEntry<string> HideLabel { get; private set; }
        public static ConfigEntry<string> RememberLabel { get; private set; }
        public static ConfigEntry<string> OkLabel { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("PasswordReveal", "Enabled", true,
                new ConfigDescription("A button on the right of the server password field (when joining a server) shows "
                    + "or hides the typed password, a \"Remember\" box under the field fills it in on the next connection "
                    + "to this server (stored obfuscated in config/oqala.modomium.passwords.txt), and an \"OK\" button "
                    + "confirms with the mouse.",
                    null, new SettingLabel("Enabled")));
            ShowPassword = config.Bind("PasswordReveal", "ShowPassword", false,
                new ConfigDescription("Password shown in clear text (kept from one connection to the next; the button "
                    + "toggles this value).",
                    null)); // state of the eye button, not an option of the settings window
            ShowLabel = config.Bind("PasswordReveal", "ShowLabel", "",
                "Label of the button while the password is hidden (empty: translated text).");
            HideLabel = config.Bind("PasswordReveal", "HideLabel", "",
                "Label of the button while the password is shown (empty: translated text).");
            RememberLabel = config.Bind("PasswordReveal", "RememberLabel", "",
                "Label of the \"remember the password for this server\" box (empty: translated text).");
            OkLabel = config.Bind("PasswordReveal", "OkLabel", "",
                "Label of the confirm button, same effect as the Enter key (empty: translated text).");
        }

        /// <summary>The label set in the cfg, or <paramref name="translated"/> when it is empty.</summary>
        internal static string Label(ConfigEntry<string> entry, string translated)
            => string.IsNullOrEmpty(entry.Value) ? translated : entry.Value;
    }
}
