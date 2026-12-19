using System.Collections.Generic;
using Modomium.Net;
using UnityEngine;

namespace Modomium.Features.SharedSleep
{
    /// <summary>
    /// Sleep state of the players: each player with the mod broadcasts hers (really in a bed, never the fake flag) by
    /// routed message, on change and periodically at night. The count follows the <c>ZNet</c> player list (synced by the
    /// server every 2 s, dedicated server excluded); a player with no recent news is deemed without the mod: her
    /// <c>inBed</c> flag counts if her ZDO is loaded here, otherwise she is awake, and she holds the night back. Sender of
    /// a message = session id = <c>ZDOID.UserID</c> of her character.
    /// </summary>
    internal static class SleepRoster
    {
        /// <summary>Packet format; a packet of another version is ignored.</summary>
        private const byte FormatVersion = 2;
        /// <summary>Periodic refresh (at night) and forgetting a silent player.</summary>
        public const float RefreshSeconds = 5f;
        private const float ExpirySeconds = 15f;
        /// <summary>Bound of the report table (far above a real server's player count).</summary>
        private const int MaxReports = 64;

        private struct Report
        {
            public bool InBed;
            public float Time;
        }

        /// <summary>Count seen from here, with the awake players without the mod (they hold the night back).</summary>
        public sealed class Tally
        {
            public int Sleepers;
            public int Total;
            public readonly List<string> Blockers = new List<string>();
        }

        private static readonly RoutedChannel s_channel = new RoutedChannel("Modomium_SharedSleep", OnReceive);
        private static readonly Dictionary<long, Report> s_reports = new Dictionary<long, Report>();

        public static void Install() => s_channel.Install();

        public static void Unload()
        {
            s_channel.Unload();
            Clear();
        }

        public static void Clear() => s_reports.Clear();

        public static void Send(bool inBed)
        {
            var pkg = new ZPackage();
            pkg.Write(FormatVersion);
            pkg.Write(inBed);
            s_channel.SendToEverybody(pkg);
        }

        /// <summary>Packet from another player (external input: an unreadable packet is ignored).</summary>
        private static void OnReceive(long senderPeer, ZPackage pkg)
        {
            if (RoutedChannel.IsFromSelf(senderPeer)) return;
            try
            {
                if (pkg.ReadByte() != FormatVersion) return;
                Store(senderPeer, pkg.ReadBool());
            }
            catch (System.Exception e)
            {
                s_channel.WarnUnreadable(e);
            }
        }

        /// <summary>
        /// Keeps the report; the table stays bounded against made-up senders: when full, expired reports (useless to
        /// <see cref="Count"/>) are dropped, and if it is still full only a sender of the player list is taken in. A
        /// player missing from that list (refreshed every 2 s) gets in by her next report, at most
        /// <see cref="RefreshSeconds"/> later at night.
        /// </summary>
        private static void Store(long sender, bool inBed)
        {
            float now = Time.realtimeSinceStartup;
            if (!s_reports.ContainsKey(sender) && s_reports.Count >= MaxReports)
            {
                Prune(now);
                if (s_reports.Count >= MaxReports && !InPlayerList(sender)) return;
            }
            s_reports[sender] = new Report { InBed = inBed, Time = now };
        }

        private static void Prune(float now)
        {
            var expired = new List<long>();
            foreach (KeyValuePair<long, Report> report in s_reports)
                if (now - report.Value.Time > ExpirySeconds) expired.Add(report.Key);
            foreach (long sender in expired) s_reports.Remove(sender);
        }

        private static bool InPlayerList(long sender)
        {
            if (ZNet.instance == null) return false;
            foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
                if (!info.m_characterID.IsNone() && info.m_characterID.UserID == sender) return true;
            return false;
        }

        /// <summary>Players in game (character present: vanilla ignores the others too), self included.</summary>
        public static Tally Count(bool localInBed)
        {
            var tally = new Tally();
            if (ZNet.instance == null) return tally;
            long self = ZDOMan.GetSessionID();
            float now = Time.realtimeSinceStartup;
            foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
            {
                if (info.m_characterID.IsNone()) continue;
                long uid = info.m_characterID.UserID;
                tally.Total++;
                bool inBed;
                if (uid == self) inBed = localInBed;
                else if (s_reports.TryGetValue(uid, out Report report) && now - report.Time <= ExpirySeconds) inBed = report.InBed;
                else
                {
                    inBed = ZdoInBed(info.m_characterID);
                    if (!inBed) tally.Blockers.Add(info.m_name);
                }
                if (inBed) tally.Sleepers++;
            }
            return tally;
        }

        private static bool ZdoInBed(ZDOID id)
        {
            ZDO zdo = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(id) : null;
            return zdo != null && zdo.GetBool(ZDOVars.s_inBed);
        }
    }
}
