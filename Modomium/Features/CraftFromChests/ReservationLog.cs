using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Log of the answers to our ownership requests (<see cref="ChestReservation"/>): one line per late answer, refusal
    /// or missing answer, with the delay and the owner asked; answers granted in time are only counted, summary at most
    /// once a minute.
    /// </summary>
    internal static class ReservationLog
    {
        private const float SummaryInterval = 60f;
        /// <summary>What is waited for, in the audit file (each answer is written there).</summary>
        private const string Wait = "ownership";

        private static int s_onTime;
        private static float s_onTimeDelays;
        private static int s_late;
        private static int s_refused;
        private static int s_silent;
        private static int s_redirected;
        private static float s_nextSummary;

        public static void Granted(Container chest, float delay, bool late)
        {
            ChestAudit.Waited(Wait, late ? "granted-late" : "granted", chest, delay);
            if (!late)
            {
                s_onTime++;
                s_onTimeDelays += delay;
                return;
            }
            s_late++;
            Plugin.Log.LogInfo($"ChestReservation: {chest.m_name} granted late, after {Ms(delay)}");
        }

        public static void Refused(Container chest, float delay)
        {
            s_refused++;
            ChestAudit.Waited(Wait, "refused", chest, delay);
            Plugin.Log.LogInfo($"ChestReservation: {chest.m_name} refused by its owner after {Ms(delay)} (open or held on her side)");
        }

        /// <summary>Request sent again to the new owner, the former one will not answer: only counted.</summary>
        public static void Redirected() => s_redirected++;

        /// <summary><paramref name="asked"/>: owner the request went to (<c>ZNetView.InvokeRPC</c> targets the owner at the time).</summary>
        public static void Silent(Container chest, float timeout, long asked)
        {
            s_silent++;
            ChestAudit.Waited(Wait, "no-answer", chest, timeout);
            long owner = chest.m_nview.IsValid() ? chest.m_nview.GetZDO().GetOwner() : 0L;
            string now = owner == asked ? "still the same" : $"now {Describe(owner)}";
            Plugin.Log.LogInfo($"ChestReservation: {chest.m_name} no answer within {Ms(timeout)}; asked {Describe(asked)}, "
                + $"owner {now} (late answer still accepted)");
        }

        /// <summary>Summary of the answers since the previous one, if there were any.</summary>
        public static void Tick()
        {
            if (Time.time < s_nextSummary) return;
            s_nextSummary = Time.time + SummaryInterval;
            if (s_onTime + s_late + s_refused + s_silent + s_redirected == 0) return;
            string mean = s_onTime > 0 ? $" (mean {Ms(s_onTimeDelays / s_onTime)})" : "";
            Plugin.Log.LogInfo($"ChestReservation: summary, granted in time: {s_onTime}{mean}, late: {s_late}, "
                + $"refused: {s_refused}, no answer in time: {s_silent}, sent again to the new owner: {s_redirected}");
            s_onTime = s_late = s_refused = s_silent = s_redirected = 0;
            s_onTimeDelays = 0f;
        }

        private static string Ms(float seconds) => $"{seconds * 1000f:0} ms";

        /// <summary>
        /// Session id and what is known about it: us, server, connected player (from the id of her character, created by
        /// her session), direct peer (host or server only: a client only knows the server), otherwise unknown (left?).
        /// </summary>
        public static string Describe(long uid)
        {
            if (uid == 0L) return "nobody";
            if (uid == ZNet.GetUID()) return "us";
            ZNet net = ZNet.instance;
            if (net == null) return uid.ToString();
            if (net.GetServerPeer()?.m_uid == uid) return $"{uid} (server)";
            foreach (var info in net.GetPlayerList())
                if (info.m_characterID.UserID == uid) return $"{uid} ({info.m_name}, connected)";
            return net.GetPeer(uid) != null ? $"{uid} (known peer)" : $"{uid} (unknown: left?)";
        }

        /// <summary>Hot reload.</summary>
        public static void Unload()
        {
            s_onTime = s_late = s_refused = s_silent = s_redirected = 0;
            s_onTimeDelays = 0f;
            s_nextSummary = 0f;
        }
    }
}
