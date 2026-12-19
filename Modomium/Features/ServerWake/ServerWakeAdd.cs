using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Modomium.I18n;
using TMPro;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Nodecraft link pasted in the vanilla "Add server" dialog instead of an address: the Nodecraft status gives IP,
    /// port and name, the favorite is added by IP like an ordinary favorite (<c>OnManualAddToFavoritesSuccess</c>, no
    /// duplicate: a favorite with the same address receives the link) and the link is stored apart
    /// (<see cref="ServerLinkStore"/>). Removing the favorite removes its link. During the request,
    /// <c>m_isAwaitingServerAdd</c> greys out the dialog's buttons as for a vanilla DNS lookup; coroutine on FejdStartup,
    /// which outlives the dialog. Archived server (no address): a wake-up is offered, the favorite is added at its end
    /// (<see cref="OfferWake"/>).
    /// </summary>
    internal static class ServerWakeAdd
    {
        // GuiInputField (gui_framework.dll, not referenced) derives from TMP_InputField: read by reflection.
        private static readonly FieldInfo s_addServerInput = AccessTools.Field(typeof(ServerListGui), "m_addServerTextInput");

        /// <summary>Prefix of <c>OnAddServer</c>: false if the text is a Nodecraft link (handled here).</summary>
        public static bool TryHandle(ServerListGui gui)
        {
            if (!ServerWakeConfig.Enabled.Value || !(s_addServerInput.GetValue(gui) is TMP_InputField input))
                return true;
            string shareId = NodecraftLink.ExtractShareId(input.text);
            if (shareId == null)
                return true;
            if (!gui.m_isAwaitingServerAdd && gui.m_startup != null)
            {
                gui.m_isAwaitingServerAdd = true;
                gui.m_startup.StartCoroutine(Resolve(gui, shareId));
            }
            return false;
        }

        /// <summary>Favorite removed (<c>OnRemoveServerConfirm</c>): its link has no use any more.</summary>
        public static void OnRemoved(ServerListGui gui, ServerJoinData removed)
        {
            if (!removed.IsValid || gui.m_favoriteServersList.Contains(removed) || ServerLinkStore.Get(removed) == null)
                return;
            ServerLinkStore.Set(removed, null);
            Plugin.Log.LogInfo($"ServerWake: favorite {removed} removed, Nodecraft link removed");
        }

        private static IEnumerator Resolve(ServerListGui gui, string shareId)
        {
            Task<NodecraftStatus> task = Task.Run(() => NodecraftClient.GetStatus(shareId));
            while (!task.IsCompleted)
                yield return null;
            gui.m_isAwaitingServerAdd = false;
            NodecraftStatus status = task.Result;
            ServerJoinData server = LinkedFavorite.FromStatus(status);
            if (!server.IsValid && (status.State == WakeState.Offline || status.State == WakeState.Starting))
            {
                OfferWake(gui.m_startup, shareId, status);
                yield break;
            }
            string error = ErrorOf(status, server);
            if (error != null)
            {
                Plugin.Log.LogWarning($"ServerWake: cannot add from the link (state {status.State}"
                    + (status.Message.Length > 0 ? $", {status.Message})" : ")"));
                // i18n: title of the window shown when a pasted Nodecraft link cannot be added to favorites
                string header = L.T("Cannot add the Nodecraft server");
                UnifiedPopup.Push(new WarningPopup(header, error, UnifiedPopup.Pop, localizeText: false));
                yield break;
            }
            AddLinked(shareId, status.Name, server, status);
        }

        /// <summary>
        /// Archived server (no address while asleep, the usual case): a wake-up is offered, then the favorite is added as
        /// soon as the address is known (<see cref="ServerWakeSession.BeginAdd"/>), without joining.
        /// </summary>
        private static void OfferWake(FejdStartup startup, string shareId, NodecraftStatus status)
        {
            string name = status.Name;
            Plugin.Log.LogInfo($"ServerWake: {(name.Length > 0 ? name : NodecraftLink.LogId(shareId))} has no address "
                + $"(status={status.Status}, jit_status={status.JitStatus}), wake-up offered");
            PopupBase ask = null;
            // i18n: title of the window asking whether to wake up a Nodecraft server to add it to favorites
            string header = L.T("Add a Nodecraft server");
            ask = ServerWakePopups.ShowChoice(header, WakeQuestion(name, status.State == WakeState.Starting),
                Localization.instance.Localize("$menu_yes"), () =>
                {
                    ServerWakePopups.Close(ask);
                    ServerWakeSession.BeginAdd(startup, shareId, name, (server, ready) => AddWoken(shareId, name, server, ready));
                },
                Localization.instance.Localize("$menu_no"), () => ServerWakePopups.Close(ask));
        }

        private static string WakeQuestion(string name, bool starting)
        {
            if (starting)
            {
                if (name.Length == 0)
                    return L.T("The server is starting: wait until it is ready to add it?");
                // i18n: {0} is the server name
                return L.T("{0} is starting: wait until it is ready to add it?", name);
            }
            if (name.Length == 0)
                // i18n: Nodecraft servers hibernate when nobody plays; "asleep" = hibernating
                return L.T("The server is asleep: wake it up to add it?");
            // i18n: {0} is the server name; "asleep" = hibernating
            return L.T("{0} is asleep: wake it up to add it?", name);
        }

        private static void AddWoken(string shareId, string name, ServerJoinData server, NodecraftStatus status)
        {
            string finalName = status.Name.Length > 0 ? status.Name : name;
            if (AddLinked(shareId, finalName, server, status))
                return; // list open: the favorite shows there, selected
            bool online = status.State == WakeState.Online;
            UnifiedPopup.Push(new WarningPopup(AddedHeader(finalName), online
                    ? L.T("It is online: join it from the server list, Favorites tab.")
                    : L.T("It is almost ready: join it from the server list, Favorites tab."),
                UnifiedPopup.Pop, localizeText: false));
        }

        private static string AddedHeader(string name)
        {
            if (name.Length == 0)
                return L.T("Server added to favorites");
            // i18n: {0} is the server name
            return L.T("{0} added to favorites", name);
        }

        /// <summary>Link stored then favorite added; true if it is shown, selected in the open list.</summary>
        private static bool AddLinked(string shareId, string name, ServerJoinData server, NodecraftStatus status)
        {
            ServerLinkStore.Set(server, new ServerLink(shareId, name));
            ServerWakeBadges.Remember(shareId, status);
            Plugin.Log.LogInfo($"ServerWake: favorite {name} ({server}) added from its Nodecraft link");
            return LinkedFavorite.Add(server);
        }

        private static string ErrorOf(NodecraftStatus status, ServerJoinData server)
        {
            switch (status.State)
            {
                case WakeState.Locked:
                    return L.T("This share link is protected by a password: the mod cannot use it.");
                case WakeState.Unavailable:
                    return L.T("This server is archived: it can no longer be started from this link.");
                case WakeState.Error:
                    // i18n: {0} is a technical error message in English
                    return L.T("Nodecraft is not responding properly ({0}).", status.Message);
                case WakeState.RateLimited:
                    return L.T("Nodecraft is limiting requests: try again in {0} s.", status.RetryAfterSeconds);
            }
            return server.IsValid ? null : L.T("Nodecraft has not given the server address yet: try again once it has started.");
        }
    }
}
