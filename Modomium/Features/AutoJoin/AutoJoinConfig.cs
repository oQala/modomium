using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.AutoJoin
{
    /// <summary>Settings of the "join automatically on launch" feature (development tool).</summary>
    internal static class AutoJoinConfig
    {
        /// <summary>Command-line argument that forces it on (passed by tools/deploy.sh --relaunch).</summary>
        public const string CommandLineFlag = "-modomium-autojoin";

        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<string> Character { get; private set; }
        public static ConfigEntry<string> Server { get; private set; }

        public static void Bind(ConfigFile config)
        {
            // The description is a literal for tools/lang.py: it repeats CommandLineFlag.
            Enabled = config.Bind("AutoJoin", "Enabled", false,
                new ConfigDescription("Development tool: on every game launch, select the character and join the server "
                    + "without going through the menus (one try per launch). The command-line argument "
                    + "-modomium-autojoin forces it on.",
                    null, new SettingLabel("Enabled", restartRequired: true)));
            Character = config.Bind("AutoJoin", "Character", "",
                "Name or file of the character to use. Empty: the one the game selects by default (last used).");
            Server = config.Bind("AutoJoin", "Server", "",
                "Server to join: name of a server of the Favorites / Recent lists, or host:port. Empty: last server joined.");
        }

        /// <summary>True if joining automatically is requested (option or command-line argument).</summary>
        public static bool IsRequested()
        {
            if (Enabled.Value)
                return true;
            foreach (string arg in System.Environment.GetCommandLineArgs())
                if (arg == CommandLineFlag)
                    return true;
            return false;
        }
    }
}
