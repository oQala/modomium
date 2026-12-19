using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.ServerWake
{
    /// <summary>Settings of waking Nodecraft servers up before joining.</summary>
    internal static class ServerWakeConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<int> MaxWaitMinutes { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ServerWake", "Enabled", true,
                new ConfigDescription("Nodecraft servers: pasting the server's share link (app.nodecraft.com/shared/…) in "
                    + "\"Add server\" adds it to favorites under its name. When joining, a hibernating server is "
                    + "started, then the connection starts on its own once it is ready. The Nodecraft status shows next to "
                    + "the name, and the favorite follows the server's IP changes.",
                    null, new SettingLabel("Enabled")));
            MaxWaitMinutes = config.Bind("ServerWake", "MaxWaitMinutes", 5,
                new ConfigDescription("Longest wait for a server to start before giving up (minutes).",
                    new AcceptableValueRange<int>(1, 20), new SettingLabel("Longest wait (min)")));
        }
    }
}
