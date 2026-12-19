using System.Collections.Generic;

namespace Modomium.Features.AutoJoin
{
    /// <summary>
    /// Finds the target character and server. Characters are the ones already loaded by FejdStartup.Start
    /// (m_profiles, default index m_profileIndex). The Favorites / Recent servers are read from their files
    /// (LocalServerList, as the game does when ServerListGui is not open); the most recent comes first in the
    /// "recent" list.
    /// </summary>
    internal static class AutoJoinTargets
    {
        /// <summary>Index in <paramref name="profiles"/> of the requested character (name or file), -1 if missing.</summary>
        public static int FindProfile(List<PlayerProfile> profiles, string wanted, int defaultIndex)
        {
            if (profiles == null || profiles.Count == 0)
                return -1;
            if (string.IsNullOrEmpty(wanted))
                return defaultIndex >= 0 && defaultIndex < profiles.Count ? defaultIndex : 0;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (Same(profiles[i].GetName(), wanted) || Same(profiles[i].GetFilename(), wanted))
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Requested server: empty = last server joined; otherwise a name known in the Favorites / Recent lists, or a
        /// host[:port] address (port 2456 by default). <c>ServerJoinData.None</c> if nothing matches.
        /// </summary>
        public static ServerJoinData FindServer(string wanted)
        {
            var favorites = new LocalServerList(null, ServerListGui.GetServerListLocations("favorite"));
            var recent = new LocalServerList(null, ServerListGui.GetServerListLocations("recent"));
            try
            {
                if (string.IsNullOrEmpty(wanted))
                    return recent.Count > 0 ? recent[0] : ServerJoinData.None;
                ServerJoinData known = FindByName(favorites, wanted);
                if (!known.IsValid)
                    known = FindByName(recent, wanted);
                return known.IsValid ? known : ParseAddress(wanted);
            }
            finally
            {
                favorites.Dispose();
                recent.Dispose();
            }
        }

        private static ServerJoinData FindByName(LocalServerList list, string wanted)
        {
            for (int i = 0; i < list.Count; i++)
            {
                ServerJoinData data = list[i];
                if (Same(MultiBackendMatchmaking.GetServerName(data), wanted) || Same(data.ToString(), wanted))
                    return data;
            }
            return ServerJoinData.None;
        }

        private static ServerJoinData ParseAddress(string address)
        {
            var dedicated = new ServerJoinDataDedicated(address);
            return string.IsNullOrEmpty(dedicated.m_host) ? ServerJoinData.None : new ServerJoinData(dedicated);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
