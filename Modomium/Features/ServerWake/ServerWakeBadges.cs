using System.Collections.Generic;
using System.Threading.Tasks;
using Modomium.I18n;
using TMPro;
using UnityEngine;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Nodecraft status badge ("hibernating", "starting…", "online"…) added to the name of linked servers in the list,
    /// behind an invisible <c>&lt;link&gt;</c> marker that allows removing it. Statuses read again every 60 s and each
    /// time the list opens (GET only, on a background task), except during a wake-up (the session publishes the status)
    /// or a pause after a 429 (last known status kept); each status read updates the stored name and, server online, the
    /// favorite's IP (<see cref="LinkedFavorite"/>).
    /// </summary>
    internal static class ServerWakeBadges
    {
        private const string Marker = "<link=\"modomium-wake\">";
        private const float RefreshSeconds = 60f;

        private static readonly object s_lock = new object();
        private static readonly Dictionary<string, NodecraftStatus> s_statuses = new Dictionary<string, NodecraftStatus>();
        private static bool s_dirty;
        private static volatile bool s_refreshing;
        private static float s_nextRefresh;
        private static int s_lastTickFrame = -10;
        private static bool s_listening;

        /// <summary>Stores a status read (any thread); the list is redrawn on the next frame.</summary>
        public static void Remember(string shareId, NodecraftStatus status)
        {
            lock (s_lock)
            {
                if (status.State == WakeState.RateLimited && s_statuses.ContainsKey(shareId))
                    return; // short pause: the last known status stays shown
                s_statuses[shareId] = status;
                s_dirty = true;
            }
        }

        /// <summary>Every frame while the server list is open.</summary>
        public static void Tick(ServerListGui gui)
        {
            if (!ServerWakeConfig.Enabled.Value)
                return;
            if (!s_listening)
            {
                L.Changed += MarkDirty;
                s_listening = true;
            }
            if (Time.frameCount > s_lastTickFrame + 1)
                s_nextRefresh = 0f; // list opened again: read again as soon as calls are allowed
            s_lastTickFrame = Time.frameCount;
            if (TakeDirty())
                Apply(gui);
            if (!s_refreshing && !ServerWakeSession.IsRunning && !NodecraftThrottle.IsPaused
                && Time.realtimeSinceStartup >= s_nextRefresh)
                Refresh(gui);
        }

        /// <summary>Postfix of <c>ServerListElement.UpdateDisplayData</c>: puts the row's badge (again).</summary>
        public static void Decorate(ServerListElement row)
        {
            ServerLink link = ServerWakeConfig.Enabled.Value ? ServerLinkStore.Get(row.Server) : null;
            SetBadge(row, link == null ? null : Badge(Known(link.ShareId)?.State ?? WakeState.Unknown));
        }

        public static void Unload()
        {
            L.Changed -= MarkDirty;
            s_listening = false;
            ServerListGui gui = ServerListGui.s_instance;
            if (gui == null)
                return;
            foreach (ServerListElement row in gui.m_serverListElements)
                SetBadge(row, null);
        }

        /// <summary>Language changed: the list is redrawn, badges included, on its next frame.</summary>
        private static void MarkDirty()
        {
            lock (s_lock)
                s_dirty = true;
        }

        private static void SetBadge(ServerListElement row, string badge)
        {
            TMP_Text label = row.m_serverName;
            if (label == null)
                return;
            string text = label.text ?? "";
            int at = text.IndexOf(Marker, System.StringComparison.Ordinal);
            string wanted = (at >= 0 ? text.Substring(0, at) : text) + badge;
            if (wanted != text)
                label.text = wanted;
        }

        private static string Badge(WakeState state)
        {
            return $"{Marker}<size=75%><color=#{BadgeColor(state)}>  · {BadgeLabel(state)}</color></size></link>";
        }

        private static string BadgeColor(WakeState state)
        {
            switch (state)
            {
                case WakeState.Online: return "7CC47C";
                case WakeState.Starting: return "E6C35C";
                case WakeState.Offline: return "8FB3D9";
                case WakeState.Locked:
                case WakeState.Unavailable:
                case WakeState.Error: return "D97A7A";
                default: return "9A9A9A";
            }
        }

        /// <summary>Shown small after the server name in the server list (Nodecraft hosting status).</summary>
        private static string BadgeLabel(WakeState state)
        {
            switch (state)
            {
                // i18n: server list badge: the Nodecraft server is running and joinable
                case WakeState.Online: return L.T("online");
                // i18n: server list badge: the Nodecraft server is starting up
                case WakeState.Starting: return L.T("starting…");
                // i18n: server list badge: the Nodecraft server sleeps until someone starts it
                case WakeState.Offline: return L.T("hibernating");
                // i18n: server list badge: the Nodecraft share link is locked by a password
                case WakeState.Locked: return L.T("share locked");
                // i18n: server list badge: the Nodecraft server is archived
                case WakeState.Unavailable: return L.T("archived");
                // i18n: server list badge: the Nodecraft website cannot be reached
                case WakeState.Error: return L.T("Nodecraft unreachable");
                // i18n: server list badge: Nodecraft asked to slow down, status checks are paused
                case WakeState.RateLimited: return L.T("Nodecraft paused");
                default: return "Nodecraft";
            }
        }

        private static NodecraftStatus Known(string shareId)
        {
            lock (s_lock)
                return s_statuses.TryGetValue(shareId, out NodecraftStatus status) ? status : null;
        }

        private static bool TakeDirty()
        {
            lock (s_lock)
            {
                bool dirty = s_dirty;
                s_dirty = false;
                return dirty;
            }
        }

        /// <summary>New statuses: names and addresses of the linked favorites updated, then list rebuilt and redrawn.</summary>
        private static void Apply(ServerListGui gui)
        {
            foreach (ServerListElement row in new List<ServerListElement>(gui.m_serverListElements))
            {
                ServerLink link = ServerLinkStore.Get(row.Server);
                NodecraftStatus status = link == null ? null : Known(link.ShareId);
                if (status != null)
                    LinkedFavorite.Sync(row.Server, status);
            }
            gui.m_filteredListOutdated = true; // entry names are frozen in ServerListEntryData
            gui.UpdateServerListGui(false);
        }

        private static void Refresh(ServerListGui gui)
        {
            s_nextRefresh = Time.realtimeSinceStartup + RefreshSeconds;
            var shareIds = new HashSet<string>();
            foreach (ServerListElement row in gui.m_serverListElements)
            {
                ServerLink link = ServerLinkStore.Get(row.Server);
                if (link != null)
                    shareIds.Add(link.ShareId);
            }
            if (shareIds.Count == 0)
                return;
            s_refreshing = true;
            Task.Run(() =>
            {
                try
                {
                    foreach (string shareId in shareIds)
                        Remember(shareId, NodecraftClient.GetStatus(shareId));
                }
                finally
                {
                    s_refreshing = false;
                }
            });
        }
    }
}
