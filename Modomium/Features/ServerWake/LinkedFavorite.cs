using System;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Favorite linked to Nodecraft, kept up to date from the status read: server name stored with the link, and
    /// address. The IP of a Nodecraft Lite server may change after hibernation, and the favorite is stored by IP (the
    /// DNS name propagates too slowly): when Nodecraft announces another address, the favorite
    /// is replaced in place (same position) and its link follows. Live list of <c>ServerListGui</c> if it exists (it
    /// writes the file again when it closes), otherwise the file. A favorite stored by host name keeps its address.
    /// Adding a linked favorite: <see cref="Add"/>, shared by the direct add and the add after a wake-up.
    /// </summary>
    internal static class LinkedFavorite
    {
        /// <summary>
        /// Favorite added from a link ("Add server" dialog): address of the Nodecraft status, or
        /// <c>ServerJoinData.None</c> if Nodecraft gives none.
        /// </summary>
        public static ServerJoinData FromStatus(NodecraftStatus status)
        {
            if (!IsIp(status.Address) || status.GamePort <= 0 || status.GamePort > ushort.MaxValue)
                return ServerJoinData.None;
            return new ServerJoinData(new ServerJoinDataDedicated(status.Address, (ushort)status.GamePort));
        }

        /// <summary>Updates name and address; returns the server to join (new address if it changed).</summary>
        public static ServerJoinData Sync(ServerJoinData server, NodecraftStatus status)
        {
            ServerLink link = ServerLinkStore.Get(server);
            if (link == null)
                return server;
            if (status.Name.Length > 0 && status.Name != link.Name)
                ServerLinkStore.Set(server, new ServerLink(link.ShareId, status.Name));
            return status.State == WakeState.Online ? Relocate(server, status) : server;
        }

        private static ServerJoinData Relocate(ServerJoinData server, NodecraftStatus status)
        {
            if (!server.Dedicated.TryGetIPAddress(out _))
                return server;
            ServerJoinData fresh = FromStatus(status);
            if (!fresh.IsValid || fresh == server)
                return server;
            ServerLinkStore.Move(server, fresh);
            bool replaced = ReplaceInFavorites(server, fresh);
            Plugin.Log.LogInfo($"ServerWake: new address {server} → {fresh}" + (replaced ? ", favorite updated" : ""));
            return fresh;
        }

        /// <summary>
        /// Adds a favorite (no duplicate) through the vanilla code of the "Add server" dialog
        /// (<c>OnManualAddToFavoritesSuccess</c>: Favorites tab, favorite selected, dialog closed), even with the list
        /// closed; writes at once (a closed list would only do it when it next closes). True if the list is shown,
        /// favorite selected in front of the player.
        /// </summary>
        public static bool Add(ServerJoinData server)
        {
            ServerListGui gui = ServerListGui.s_instance;
            if (gui != null && gui.m_favoriteServersList != null)
            {
                gui.OnManualAddToFavoritesSuccess(server);
                gui.m_favoriteServersList.Save();
                return gui.isActiveAndEnabled;
            }
            EditFavoritesFile(list =>
            {
                if (list.Contains(server))
                    return false;
                list.Add(server);
                return true;
            });
            return false;
        }

        private static bool IsIp(string text) => !string.IsNullOrEmpty(text) && System.Net.IPAddress.TryParse(text, out _);

        private static bool ReplaceInFavorites(ServerJoinData old, ServerJoinData fresh)
        {
            ServerListGui gui = ServerListGui.s_instance;
            if (gui == null || gui.m_favoriteServersList == null)
                return EditFavoritesFile(list => Replace(list, old, fresh));
            if (!Replace(gui.m_favoriteServersList, old, fresh))
                return false;
            gui.m_favoriteServersList.Save();
            if (gui.m_startup != null && gui.m_startup.GetServerToJoin() == old)
                gui.m_startup.SetServerToJoin(fresh);
            gui.m_filteredListOutdated = true;
            gui.UpdateServerListGui(false);
            return true;
        }

        /// <summary>Favorites file when the list does not exist (never opened): written if <paramref name="edit"/> returns true.</summary>
        private static bool EditFavoritesFile(Func<LocalServerList, bool> edit)
        {
            var list = new LocalServerList(null, ServerListGui.GetServerListLocations("favorite"));
            try
            {
                if (!edit(list))
                    return false;
                list.Save();
                return true;
            }
            finally
            {
                list.Dispose();
            }
        }

        private static bool Replace(LocalServerList list, ServerJoinData old, ServerJoinData fresh)
        {
            if (!list.TryGetIndexOf(old, out int index))
                return false;
            if (list.Contains(fresh))
                list.Remove(old); // the new address is already a favorite: no duplicate
            else
            {
                list.m_list[index] = fresh;
                list.m_wasModified = true;
            }
            return true;
        }
    }
}
