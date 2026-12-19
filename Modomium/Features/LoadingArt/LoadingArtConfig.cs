using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.LoadingArt
{
    /// <summary>Settings of the loading screen artworks.</summary>
    internal static class LoadingArtConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<string> Folder { get; private set; }
        public static ConfigEntry<string> DownloadUrl { get; private set; }
        public static ConfigEntry<bool> HideTeleportAnimation { get; private set; }

        /// <summary>Must match the release script of the artworks (public repository, tag "artworks").</summary>
        private const string DefaultDownloadUrl = "https://github.com/oQala/modomium/releases/download/artworks/Modomium-loading.zip";

        public static void Bind(ConfigFile config)
        {
            HideTeleportAnimation = config.Bind("LoadingArt", "HideTeleportAnimation", true,
                new ConfigDescription("Hides the vanilla teleport animation (images teleport_1…7) so that the artwork shows.",
                    null, new SettingLabel("Hide the teleport animation")));
            Enabled = config.Bind("LoadingArt", "Enabled", true,
                // i18n: "Folder" is the name of another setting of the config file: keep it as is.
                new ConfigDescription("Replaces the background of loading screens (game start, loading a world, death, sleep, "
                    + "teleport) with an image picked at random in the Folder folder.",
                    null, new SettingLabel("Enabled")));
            Folder = config.Bind("LoadingArt", "Folder", "loading",
                "Image folder (jpg, jpeg, png), relative to BepInEx/plugins/Modomium/ or absolute.");
            DownloadUrl = config.Bind("LoadingArt", "DownloadUrl", DefaultDownloadUrl,
                "Address of the artworks zip, downloaded only once if the Folder folder does not exist; empty to disable.");
        }
    }
}
