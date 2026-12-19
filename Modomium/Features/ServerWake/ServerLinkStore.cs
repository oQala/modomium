using System.Collections.Generic;
using Modomium.Storage;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Nodecraft links of the favorites, key = "IP:port" of the favorite (favorites file 100% vanilla). Encrypted like
    /// the passwords (<see cref="SecretFile"/>): the UUID allows starting the server. The whole file is read once then
    /// kept in memory: the Community list asks for thousands of servers (<c>TryGetServerName</c>). When the IP changes,
    /// <see cref="LinkedFavorite"/> moves the link with the favorite (<see cref="Move"/>).
    /// </summary>
    internal static class ServerLinkStore
    {
        private static readonly SecretFile s_file = new SecretFile("oqala.modomium.serverlinks.txt", "ServerWake");
        private static Dictionary<string, ServerLink> s_links;

        /// <summary>Key of a server, or null if it is not a dedicated server (the only ones Nodecraft concerns).</summary>
        public static string KeyOf(ServerJoinData server)
        {
            return server.IsValid && server.m_type == ServerJoinDataType.Dedicated ? server.Dedicated.ToString() : null;
        }

        /// <summary>Link of this server, or null.</summary>
        public static ServerLink Get(ServerJoinData server)
        {
            string key = KeyOf(server);
            return key != null && Links.TryGetValue(key, out ServerLink link) ? link : null;
        }

        /// <summary>Sets the link, or removes it if <paramref name="link"/> is null.</summary>
        public static void Set(ServerJoinData server, ServerLink link)
        {
            string key = KeyOf(server);
            if (key == null)
                return;
            if (link == null)
            {
                if (Links.Remove(key))
                    s_file.Remove(key);
                return;
            }
            Links[key] = link;
            s_file.Set(key, link.Serialize());
        }

        /// <summary>Moves the link of a server to its new address.</summary>
        public static void Move(ServerJoinData from, ServerJoinData to)
        {
            ServerLink link = Get(from);
            if (link == null)
                return;
            Set(to, link);
            Set(from, null);
        }

        private static Dictionary<string, ServerLink> Links
        {
            get
            {
                if (s_links != null)
                    return s_links;
                s_links = new Dictionary<string, ServerLink>();
                foreach (KeyValuePair<string, string> entry in s_file.GetAll())
                    s_links[entry.Key] = ServerLink.Deserialize(entry.Value);
                return s_links;
            }
        }
    }
}
