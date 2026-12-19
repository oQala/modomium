using Modomium.Features.AutoJoin;

namespace Modomium.Features.ContinueButton
{
    /// <summary>
    /// The last game started. The game remembers the last hosted world (<c>PlatformPrefs</c> "world"), the last
    /// character ("profile") and the recent servers ("recent" list, the last one first), but never whether the last
    /// session was a local world or a server: that is what the mod adds, in the same form.
    /// </summary>
    internal sealed class LastSession
    {
        private const string KindKey = "ModomiumLastSession";
        private const string KindWorld = "world";
        private const string KindServer = "server";

        public bool IsServer { get; }
        public string Name { get; }
        /// <summary>Local world to start (null for a server).</summary>
        public World World { get; }
        /// <summary>Server to join (<c>ServerJoinData.None</c> for a local world).</summary>
        public ServerJoinData Server { get; }

        private LastSession(World world)
        {
            World = world;
            Server = ServerJoinData.None;
            Name = world.m_name;
        }

        private LastSession(ServerJoinData server)
        {
            IsServer = true;
            Server = server;
            Name = MultiBackendMatchmaking.GetServerName(server);
        }

        /// <summary>Called when the main menu leaves for the game: remembers the kind of session.</summary>
        public static void Remember(FejdStartup startup)
        {
            PlatformPrefs.SetString(KindKey, startup.m_startingWorld ? KindWorld : KindServer);
        }

        /// <summary>Mod loaded during a game (hot reload): remembers the current session.</summary>
        public static void RememberCurrent()
        {
            if (ZNet.instance != null)
                PlatformPrefs.SetString(KindKey, ZNet.instance.IsServer() ? KindWorld : KindServer);
        }

        /// <summary>The game to continue, or null if nothing is remembered or the target is gone.</summary>
        public static LastSession Find()
        {
            string kind = PlatformPrefs.GetString(KindKey);
            if (kind == KindServer)
            {
                ServerJoinData server = AutoJoinTargets.FindServer("");
                return server.IsValid ? new LastSession(server) : null;
            }
            if (kind == KindWorld)
            {
                World world = FindWorld(PlatformPrefs.GetString("world"));
                return world != null ? new LastSession(world) : null;
            }
            return null;
        }

        private static World FindWorld(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            foreach (World world in SaveSystem.GetWorldList())
                if (world.m_name == name)
                    return world;
            return null;
        }
    }
}
