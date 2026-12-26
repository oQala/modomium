using System.Collections.Generic;
using Modomium.Features.CraftFromChests;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.QuickStash
{
    /// <summary>
    /// Stashes waiting for the ownership of the target chest, requested on click (<c>ChestReservation.RequestNow</c>);
    /// the item stays in the inventory. A stack split between several chests has one wait per chest. Every frame, in
    /// click order: chest received → content refreshed, revalidation (item still there, room) then storing what fits;
    /// refusal by the owner or 1.5 s without ownership → vanilla "Someone else is using it" message, nothing moves. The chest is held while
    /// the wait lasts (short hold renewed every frame, which runs out by itself after the stash): a competing request
    /// arriving just after we got ownership is refused instead of taking it back from us before the stash.
    /// </summary>
    internal static class QuickStashQueue
    {
        private const float Timeout = 1.5f;
        private const float HoldRenew = 0.5f;

        private sealed class Pending
        {
            public Inventory Source;
            public ItemDrop.ItemData Item;
            public int Amount;
            public Container Chest;
            public float Since;
        }

        private static readonly List<Pending> s_pending = new List<Pending>();

        public static bool Contains(ItemDrop.ItemData item) => s_pending.Exists(p => p.Item == item);

        public static void Enqueue(Inventory source, ItemDrop.ItemData item, int amount, Container chest)
        {
            ChestReservation.RequestNow(chest);
            ChestReservation.Hold(chest, HoldRenew);
            s_pending.Add(new Pending { Source = source, Item = item, Amount = amount, Chest = chest, Since = Time.time });
            Plugin.Log.LogInfo($"QuickStash: {amount} × {Name(item)} waiting for {chest.m_name} (ownership requested)");
        }

        /// <summary>Every frame (<c>InventoryGui.Update</c>): settles the waits that are due.</summary>
        public static void Tick(InventoryGui gui)
        {
            if (s_pending.Count == 0) return;
            if (!QuickStash.Active())
            {
                Plugin.Log.LogInfo($"QuickStash: pending stashes dropped: {s_pending.Count}");
                s_pending.Clear();
                return;
            }
            for (int i = 0; i < s_pending.Count; i++)
            {
                Pending p = s_pending[i];
                if (IsWaiting(p))
                {
                    ChestReservation.Hold(p.Chest, HoldRenew);
                    continue;
                }
                // Out of the queue before anything is written: an exception must not store the item again on the next frame
                s_pending.RemoveAt(i);
                i--;
                Settle(gui, p);
            }
        }

        private static bool IsGone(Pending p) => !ChestContent.IsAlive(p.Chest) || !p.Source.ContainsItem(p.Item);

        private static bool IsWaiting(Pending p) =>
            !IsGone(p) && !p.Chest.m_nview.IsOwner() && Time.time - p.Since <= Timeout && !ChestReservation.RefusedSince(p.Chest, p.Since);

        /// <summary>The wait is over: stores the item if the chest is ours, otherwise says why not.</summary>
        private static void Settle(InventoryGui gui, Pending p)
        {
            float waited = Time.time - p.Since;
            if (IsGone(p))
            {
                Plugin.Log.LogInfo($"QuickStash: pending {Name(p.Item)} dropped (item or chest gone)");
                Cancelled(p, "gone", waited);
                return;
            }
            if (p.Chest.m_nview.IsOwner())
            {
                Store(gui, p, waited);
                return;
            }
            bool refused = ChestReservation.RefusedSince(p.Chest, p.Since);
            Plugin.Log.LogInfo($"QuickStash: {Name(p.Item)} not stored, {p.Chest.m_name} "
                + (refused ? "refused by its owner" : $"still not ours after {Timeout} s"));
            Cancelled(p, refused ? "refused" : "timeout", waited);
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, "$msg_inuse");
        }

        private static void Store(InventoryGui gui, Pending p, float waited)
        {
            int wanted = Mathf.Min(p.Amount, p.Item.m_stack);
            string chest = p.Chest.m_name;
            int stored = QuickStash.Stash(gui, p.Source, p.Item, wanted, p.Chest);
            if (stored > 0)
            {
                Plugin.Log.LogInfo($"QuickStash: stored after waiting {waited:0.00} s for ownership");
                ChestAudit.Waited(ChestAction.Stash, "stored", p.Chest, waited);
            }
            if (stored == wanted) return;
            Plugin.Log.LogInfo($"QuickStash: {chest} full on reception, {wanted - stored} × {Name(p.Item)} left in the inventory");
            ChestAudit.Cancelled(ChestAction.Stash, "full", p.Chest, new ItemNeed(p.Item.m_shared.m_name, wanted - stored).ToString());
            QuickStash.Full();
        }

        private static void Cancelled(Pending p, string reason, float waited)
        {
            ChestAudit.Cancelled(ChestAction.Stash, reason, p.Chest, new ItemNeed(p.Item.m_shared.m_name, p.Amount).ToString());
            ChestAudit.Waited(ChestAction.Stash, reason, p.Chest, waited);
        }

        private static string Name(ItemDrop.ItemData item) => QuickStash.Name(item);

        /// <summary>Hot reload.</summary>
        public static void Unload() => s_pending.Clear();
    }
}
