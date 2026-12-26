using System.Collections.Generic;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// The only write access to chests that are not open (CraftFromChests, FuelFromChests, QuickStash). Rule: we only
    /// write to a chest we own, and ownership is only obtained through the vanilla open request (<c>RPC_RequestOpen</c>):
    /// the owner refuses if the chest is open on her side, otherwise sends her fresh version of the ZDO, gives up
    /// ownership and answers "granted". Never taken by force: with two simultaneous writers, one write is lost (the
    /// server ignores a data revision it has already seen). A chest without an owner, or whose owner left, is reassigned
    /// by the server (<c>ZDOMan.ReleaseNearbyZDOS</c>). The "granted" answer may arrive before the ZDO: only
    /// <c>IsOwner()</c> counts.
    /// Early reservation (CraftFromChests option): only the chests the next action would draw from
    /// (<see cref="ReservationTarget"/>: selected recipe, hammer piece, aimed fire), requested as soon as that action
    /// changes, then every 2 s; reserving every chest in range made their ownership bounce between two nearby players.
    /// The answer is swallowed (no window), late ones included; log: <see cref="ReservationLog"/>.
    /// Hold (<see cref="Hold"/>): a held chest we own refuses the requests of others (crafting bar running, pending
    /// stash), like an open chest in vanilla.
    /// </summary>
    internal static class ChestReservation
    {
        private const float RequestInterval = 2f;
        /// <summary>Plan of the target recomputed at most this often while the target does not change (chests emptied, filled).</summary>
        private const float PlanInterval = 0.25f;
        private const float PendingTimeout = 1f;
        private const float LateResponseWindow = 5f;
        /// <summary>Hold set after a local refusal: the player's next try finds the chest still hers, without blocking the other one for long.</summary>
        private const float RetryHold = 1.5f;

        /// <summary>Request sent: when, and to which owner (the one at the time, targeted by <c>InvokeRPC</c>).</summary>
        private readonly struct Request
        {
            public readonly float Time;
            public readonly long Owner;

            public Request(float time, long owner)
            {
                Time = time;
                Owner = owner;
            }
        }

        private static readonly Dictionary<Container, Request> s_pending = new Dictionary<Container, Request>();
        /// <summary>Requests left unanswered in time: a late answer is still ours (swallowed).</summary>
        private static readonly Dictionary<Container, Request> s_late = new Dictionary<Container, Request>();
        private static readonly Dictionary<Container, float> s_refusedAt = new Dictionary<Container, float>();
        private static readonly Dictionary<Container, float> s_heldUntil = new Dictionary<Container, float>();
        private static readonly List<Container> s_expired = new List<Container>();
        private static readonly List<Container> s_planned = new List<Container>();
        private static readonly List<Container> s_nextPlanned = new List<Container>();
        private static ReservationTarget s_target;
        private static float s_nextPlan;
        private static float s_nextRequest;

        /// <summary>
        /// Every frame of the local player: expires unanswered requests, then reserves the chests of the current target,
        /// at once when it changes or a chest enters its plan, otherwise every 2 s.
        /// </summary>
        public static void Tick(Player player)
        {
            if (player != Player.m_localPlayer) return;
            ExpirePending();
            ReservationLog.Tick();
            ChestAudit.Tick();
            var target = ReservationTarget.Current(player);
            bool changed = !target.SameAs(s_target);
            if (!changed && Time.time < s_nextPlan) return;
            s_target = target;
            s_nextPlan = Time.time + PlanInterval;
            bool renew = changed || Time.time >= s_nextRequest;
            if (renew) s_nextRequest = Time.time + RequestInterval;
            target.Chests(player, s_nextPlanned);
            foreach (var chest in s_nextPlanned)
                if (renew || !s_planned.Contains(chest)) RequestNow(chest);
            s_planned.Clear();
            s_planned.AddRange(s_nextPlanned);
        }

        /// <summary>Requests ownership at once, unless we already have it, a request is in flight or nobody holds it.</summary>
        public static void RequestNow(Container container)
        {
            var nview = container != null ? container.m_nview : null;
            if (nview == null || !nview.IsValid() || nview.IsOwner() || !nview.HasOwner()) return;
            if (s_pending.ContainsKey(container)) return;
            s_pending[container] = new Request(Time.time, nview.GetZDO().GetOwner());
            nview.InvokeRPC("RPC_RequestOpen", Game.instance.GetPlayerProfile().GetPlayerID());
        }

        /// <summary>
        /// Everything the action needs is there, in chests that are ours: true. Otherwise shows why and returns false: the
        /// action is to be cancelled before producing or consuming anything. <paramref name="refusal"/>: message to show
        /// instead (the game's own reason), null for ours. <paramref name="action"/>: <c>ChestAction</c>.
        /// </summary>
        public static bool CanConsume(Player player, PullForecast forecast, string action, string refusal = null)
        {
            if (forecast.Missing.Count == 0) return EnsureOwned(player, forecast.Pulls, action, refusal);
            string missing = string.Join(",", forecast.Missing);
            Plugin.Log.LogInfo($"CraftFromChests: {action} cancelled, missing {missing}");
            ChestAudit.Cancelled(action, "shortfall", null, missing);
            player.Message(MessageHud.MessageType.Center, refusal ?? "$msg_missingrequirement");
            return false;
        }

        /// <summary>
        /// Every chest of <paramref name="pulls"/> is ours: true. Otherwise requests and holds each of the others, shows
        /// the vanilla "Someone else is using it" message and returns false, a new try a second later goes through.
        /// </summary>
        public static bool EnsureOwned(Player player, List<Pull> pulls, string action, string refusal = null)
        {
            bool owned = true;
            foreach (var pull in pulls)
            {
                bool alive = ChestContent.IsAlive(pull.Chest);
                if (alive && pull.Chest.m_nview.IsOwner()) continue;
                owned = false;
                ChestAudit.Cancelled(action, alive ? "not-ours" : "gone", pull.Chest,
                    new ItemNeed(pull.Item.m_itemData.m_shared.m_name, pull.Amount).ToString());
                if (!alive)
                {
                    Plugin.Log.LogInfo($"CraftFromChests: {action} cancelled, chest gone");
                    continue;
                }
                RequestNow(pull.Chest);
                Hold(pull.Chest, RetryHold);
                float distance = Vector3.Distance(player.transform.position, pull.Chest.transform.position);
                Plugin.Log.LogInfo($"CraftFromChests: {action} cancelled, {pull.Chest.m_name} at {distance:0.0} m not ours yet "
                    + $"(owner: {ReservationLog.Describe(pull.Chest.m_nview.GetZDO().GetOwner())})");
            }
            if (!owned) player.Message(MessageHud.MessageType.Center, refusal ?? "$msg_inuse");
            return owned;
        }

        /// <summary>Refusal received for this chest since <paramref name="since"/> (answer to one of our requests).</summary>
        public static bool RefusedSince(Container container, float since) =>
            s_refusedAt.TryGetValue(container, out float at) && at >= since;

        /// <summary>Holds the chest for <paramref name="seconds"/> seconds (extends a shorter hold).</summary>
        public static void Hold(Container container, float seconds)
        {
            float until = Time.time + seconds;
            if (!s_heldUntil.TryGetValue(container, out float current) || current < until) s_heldUntil[container] = until;
        }

        public static bool IsHeld(Container container) =>
            s_heldUntil.TryGetValue(container, out float until) && Time.time < until;

        private static void ExpirePending()
        {
            RedirectPending();
            s_expired.Clear();
            foreach (var pair in s_pending)
                if (pair.Key == null || Time.time - pair.Value.Time > PendingTimeout) s_expired.Add(pair.Key);
            foreach (var container in s_expired)
            {
                Request request = s_pending[container];
                s_pending.Remove(container);
                if (container == null) continue;
                s_late[container] = request;
                ReservationLog.Silent(container, PendingTimeout, request.Owner);
            }
            s_expired.Clear();
            foreach (var pair in s_late)
                if (pair.Key == null || Time.time > pair.Value.Time + PendingTimeout + LateResponseWindow) s_expired.Add(pair.Key);
            foreach (var container in s_expired) s_late.Remove(container);
            Prune(s_heldUntil, 0f);
            Prune(s_refusedAt, LateResponseWindow);
        }

        /// <summary>
        /// Chest passed to someone else while our request was waiting: the former owner ignores it (<c>RPC_RequestOpen</c>
        /// does nothing once she no longer owns it, never an answer, even late, as seen in logs), so the request is
        /// sent again at once to the new owner instead of waiting for the timeout. Now ours or without an owner: nothing
        /// left to wait for. The old request becomes late: if the former owner answered it anyway (race with her handover),
        /// the answer is swallowed, not opened.
        /// </summary>
        private static void RedirectPending()
        {
            s_expired.Clear();
            foreach (var pair in s_pending)
                if (pair.Key != null && pair.Key.m_nview.IsValid() && pair.Key.m_nview.GetZDO().GetOwner() != pair.Value.Owner)
                    s_expired.Add(pair.Key);
            foreach (var container in s_expired)
            {
                s_late[container] = s_pending[container];
                s_pending.Remove(container);
                if (container.m_nview.IsOwner() || !container.m_nview.HasOwner()) continue;
                RequestNow(container);
                ReservationLog.Redirected();
            }
        }

        /// <summary>Removes the entries of destroyed objects or whose deadline (+ <paramref name="keep"/>) has passed.</summary>
        private static void Prune(Dictionary<Container, float> times, float keep)
        {
            s_expired.Clear();
            foreach (var pair in times)
                if (pair.Key == null || Time.time > pair.Value + keep) s_expired.Add(pair.Key);
            foreach (var container in s_expired) times.Remove(container);
        }

        /// <summary>
        /// Answer to one of our requests, pending or recently expired: consumed (true); otherwise a real click (false).
        /// An answer consumes only one entry: two requests in flight (resent after an owner change) may get two
        /// answers, both swallowed.
        /// </summary>
        public static bool OnOpenResponse(Container container, bool granted)
        {
            bool late = false;
            if (s_pending.TryGetValue(container, out Request request)) s_pending.Remove(container);
            else
            {
                if (!s_late.TryGetValue(container, out request)) return false;
                s_late.Remove(container);
                late = true;
            }
            float delay = Time.time - request.Time;
            if (granted) ReservationLog.Granted(container, delay, late);
            else
            {
                s_refusedAt[container] = Time.time;
                ReservationLog.Refused(container, delay);
            }
            return true;
        }

        /// <summary>A real click on the chest: its answer must open the window.</summary>
        public static void OnInteract(Container container)
        {
            s_pending.Remove(container);
            s_late.Remove(container);
        }

        /// <summary>Hot reload.</summary>
        public static void Unload()
        {
            s_pending.Clear();
            s_late.Clear();
            s_refusedAt.Clear();
            s_heldUntil.Clear();
            s_planned.Clear();
            s_nextPlanned.Clear();
            s_target = default;
            ReservationLog.Unload();
        }
    }
}
