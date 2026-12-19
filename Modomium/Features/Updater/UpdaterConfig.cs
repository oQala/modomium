using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.Updater
{
    /// <summary>Settings of the "update the mod from the game" feature.</summary>
    internal static class UpdaterConfig
    {
        // Must stay the same as the release scripts and installer/Installer-Modomium.bat (repository name).
        private const string DefaultReleasesApiUrl = "https://api.github.com/repos/oQala/modomium/releases";

        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<string> ReleasesApiUrl { get; private set; }
        public static ConfigEntry<float> PopupScale { get; private set; }
        public static ConfigEntry<int> PopupFontSize { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Updater", "Enabled", true,
                new ConfigDescription("At the main menu, checks whether a new version of Modomium is published, then "
                    + "downloads and installs it without restarting the game; a window shows what changed.",
                    null, new SettingLabel("Enabled")));
            ReleasesApiUrl = config.Bind("Updater", "ReleasesApiUrl", DefaultReleasesApiUrl,
                "URL of the GitHub API listing the releases to check (empty = no check; a \".../releases/latest\" URL "
                + "is brought back to the list, to cumulate the changelog of the missed versions).");
            PopupScale = config.Bind("Updater", "PopupScale", 1.6f,
                new ConfigDescription("Width of the update window compared with the vanilla window (the height follows "
                    + "the text), so that the changelog fits without shrinking the text.",
                    new AcceptableValueRange<float>(1f, 3f), new SettingLabel("Window size (×)")));
            PopupFontSize = config.Bind("Updater", "PopupFontSize", 15,
                new ConfigDescription("Fixed size of the changelog text in the update window (otherwise the game "
                    + "shrinks it to make it fit).",
                    new AcceptableValueRange<int>(12, 40), new SettingLabel("Text size")));
        }
    }
}
