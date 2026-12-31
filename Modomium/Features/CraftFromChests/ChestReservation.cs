using System.Collections.Generic;
using Modomium.Features.CraftFromChests.Audit;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// The only write access to chests that are not open (CraftFromChests, FuelFromChests, QuickStash). Rule: we only
    /// write to a chest we own, and ownership is only obtained through the vanilla open request (<c>RPC_RequestOpen</c>):
    /// the owner refuses if the chest is open on her side, otherwise sends her fresh version of the ZDO, gives up
    /// ownership and answers "granted". Never taken by force: with two simultaneous writers, one write is lost (the
    /// server ignores a data revision it has already seen). A chest without an owner, or whose owner left, is reassigned
    /// by the server (<c>ZDOMan.ReleaseNearbyZDOS</c>): nothing to request, only to wait (<see cref="OwnerPresence"/>). The
    /// "granted" answer may arrive before the ZDO: only <c>IsOwner()</c> counts. Silence is not a refusal: the owner may be
    /// loading, or have just lost the chest.
    /// Early reservation (CraftFromChests option): only the chests the next action would draw from
    /// (<see cref="ReservationTarget"/>: selected recipe, hammer piece, aimed fire), requested as soon as that action
    /// changes, then every 2 s; reserving every chest in range made their ownership bounce between two nearby players.
    /// The answer is swallowed (no window), however late (<see cref="RequestLedger"/>); log: <see cref="ReservationLog"/>.
    /// Hold (<see cref="Hold"/>): a held chest we own refuses the requests of others (crafting bar running, pending
    /// stash), like an open chest in vanilla.
    /// </summary>
    internal static class ChestReservation
    {
        /// <summary>Between two requests for the same purpose.</summary>
        public const float RequestInterval = 2f;
        /// <summary>Plan of the target recomputed at most this often while the target does not change (chests emptied, filled).</summary>
        private const float PlanInterval = 0.25f;
        /// <summary>A refusal says that the chest is in use for that long.</summary>
        private const float RefusalMemory = 5f;
        /// <summary>Hold set after a local refusal: the player's next try finds the chest still hers, without blocking the other one for long.</summary>
        private const float RetryHold = 1.5f;

        /// <summary>Requests without an answer, by chest.</summary>
        private static readonly Dictionary<Container, RequestLedger> s_ledgers = new Dictionary<Container, RequestLedger>();
        private static readonly Dictionary<Container, float> s_refusedAt = new Dictionary<Container, float>();
        private static readonly Dictionary<Container, float> s_heldUntil = new Dictionary<Container, float>();
        private static readonly List<Container> s_expired = new List<Container>();
        private static readonly List<Container> s_planned = new List<Container>();
        private static readonly List<Container> s_nextPlanned = new List<Container>();
        private static ReservationTarget s_target;
        private static float s_nextPlan;
        private static float s_nextRequest;

        /// <summary>
        /// Every frame of the local player: follows the requests in flight, then reserves the chests of the current target,
        /// at once when it changes or a chest enters its plan, otherwise every 2 s.
        /// </summary>
        public static void Tick(Player player)
        {
            if (player != Player.m_localPlayer) return;
            FollowRequests();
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

        /// <summary>
        /// Requests ownership at once, unless we already have it, a request is in flight, the player has just clicked on the
        /// chest, or nobody can answer (no owner, or she left). True if the request was sent.
        /// </summary>
        public static bool RequestNow(Container container)
        {
            var nview = container != null ? container.m_nview : null;
            if (nview == null || !nview.IsValid() || nview.IsOwner()) return false;
            long owner = nview.GetZDO().GetOwner();
            if (!OwnerPresence.MayAnswer(owner)) return false;
            RequestLedger ledger = LedgerOf(container);
            if (!ledger.CanRequest(Time.time)) return false;
            ledger.Sent(Time.time, owner);
            nview.InvokeRPC("RPC_RequestOpen", Game.instance.GetPlayerProfile().GetPlayerID());
            return true;
        }

        private static RequestLedger LedgerOf(Container container)
        {
            if (!s_ledgers.TryGetValue(container, out RequestLedger ledger)) s_ledgers[container] = ledger = new RequestLedger();
            return ledger;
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
        /// Every chest of <paramref name="pulls"/> is ours: true. Otherwise requests and holds each of the others, says why
        /// (vanilla "Someone else is using it" only if someone does) and returns false: a new try a moment later goes
        /// through.
        /// </summary>
        public static bool EnsureOwned(Player player, List<Pull> pulls, string action, string refusal = null)
        {
            bool owned = true, inUse = false;
            foreach (var pull in pulls)
            {
                bool alive = ChestContent.IsAlive(pull.Chest);
                if (alive && pull.Chest.m_nview.IsOwner()) continue;
                owned = false;
                bool taken = alive && IsTaken(pull.Chest);
                inUse |= taken;
                ChestAudit.Cancelled(action, taken ? "in-use" : alive ? "not-ours" : "gone", pull.Chest,
                    new ItemNeed(pull.Item.m_itemData.m_shared.m_name, pull.Amount).ToString());
                if (!alive)
                {
                    Plugin.Log.LogInfo($"CraftFromChests: {action} cancelled, chest gone");
                    continue;
                }
                RequestNow(pull.Chest);
                Hold(pull.Chest, RetryHold);
                float distance = Vector3.Distance(player.transform.position, pull.Chest.transform.position);
                Plugin.Log.LogInfo($"CraftFromChests: {action} cancelled, {pull.Chest.m_name} at {distance:0.0} m "
                    + (taken ? "in use" : "not ours yet") + $" (owner: {ReservationLog.Describe(pull.Chest.m_nview.GetZDO().GetOwner())})");
            }
            if (owned) return true;
            // i18n: short message in the centre of the screen when crafting, building or refuelling is refused because the
            // game has not handed a nearby chest over to the player yet; trying again a moment later works
            string message = inUse ? "$msg_inuse" : L.T("Chest synchronising, try again");
            player.Message(MessageHud.MessageType.Center, refusal ?? message);
            return false;
        }

        /// <summary>Known to be used by someone else: refused lately, or open on her side.</summary>
        private static bool IsTaken(Container container) =>
            RefusedSince(container, Time.time - RefusalMemory) || container.m_nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1;

        /// <summary>Refusal received for this chest since <paramref name="since"/>.</summary>
        public static bool RefusedSince(Container container, float since) =>
            s_refusedAt.TryGetValue(container, out float at) && at >= since;

        /// <summary>The owner said no.</summary>
        internal static void NoteRefusal(Container container) => s_refusedAt[container] = Time.time;

        /// <summary>Holds the chest for <paramref name="seconds"/> seconds (extends a shorter hold).</summary>
        public static void Hold(Container container, float seconds)
        {
            float until = Time.time + seconds;
            if (!s_heldUntil.TryGetValue(container, out float current) || current < until) s_heldUntil[container] = until;
        }

        public static bool IsHeld(Container container) =>
            s_heldUntil.TryGetValue(container, out float until) && Time.time < until;

        private static void FollowRequests()
        {
            s_expired.Clear();
            foreach (var pair in s_ledgers)
            {
                bool alive = pair.Key != null && pair.Key.m_nview.IsValid();
                if (alive && pair.Value.Pending) FollowPending(pair.Key, pair.Value);
                if (!alive || pair.Value.Expire(Time.time)) s_expired.Add(pair.Key);
            }
            foreach (var container in s_expired) s_ledgers.Remove(container);
            Prune(s_heldUntil, 0f);
            Prune(s_refusedAt, RefusalMemory);
        }

        /// <summary>
        /// Chest passed to someone else while our request was waiting: the former owner ignores it (<c>RPC_RequestOpen</c>
        /// does nothing once she no longer owns it, never an answer, even late, as seen in logs), so the request is
        /// sent again at once to the new owner instead of waiting for the timeout.
        /// </summary>
        private static void FollowPending(Container container, RequestLedger ledger)
        {
            RequestLedger.Request request = ledger.Last;
            bool ours = container.m_nview.IsOwner();
            if (!ours && container.m_nview.GetZDO().GetOwner() != request.Owner)
            {
                ledger.StopWaiting();
                if (RequestNow(container)) ReservationLog.Redirected();
                return;
            }
            if (Time.time - request.Time <= RequestLedger.PendingSeconds) return;
            ledger.StopWaiting();
            if (!ours) ReservationLog.Silent(container, RequestLedger.PendingSeconds, request.Owner);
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
        /// Answer to an open request, received from <paramref name="sender"/>: true if it is to one of ours (swallowed),
        /// false if the game must handle it (<see cref="RequestLedger"/>).
        /// </summary>
        public static bool OnOpenResponse(Container container, long sender, bool granted)
        {
            if (!granted) NoteRefusal(container);
            if (!s_ledgers.TryGetValue(container, out RequestLedger ledger)
                || !ledger.TakeAnswer(Time.time, sender, out RequestLedger.Request request, out bool late)) return false;
            float delay = Time.time - request.Time;
            if (granted) ReservationLog.Granted(container, delay, late);
            else ReservationLog.Refused(container, delay);
            return true;
        }

        /// <summary>A real click on the chest, just before its request leaves: its answer must open the window.</summary>
        public static void OnInteract(Container container)
        {
            if (container.m_nview != null && container.m_nview.IsValid())
                LedgerOf(container).Clicked(Time.time, container.m_nview.GetZDO().GetOwner());
        }

        /// <summary>Hot reload.</summary>
        public static void Unload()
        {
            s_ledgers.Clear();
            s_refusedAt.Clear();
            s_heldUntil.Clear();
            s_planned.Clear();
            s_nextPlanned.Clear();
            s_target = default;
            ReservationLog.Unload();
        }
    }
}
