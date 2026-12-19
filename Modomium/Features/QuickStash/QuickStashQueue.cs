using System.Collections.Generic;
using Modomium.Features.CraftFromChests;
using UnityEngine;

namespace Modomium.Features.QuickStash
{
    /// <summary>
    /// Stashes waiting for the ownership of the target chest, requested on click (<c>ChestReservation.RequestNow</c>);
    /// the item stays in the inventory. A stack split between several chests has one wait per chest. Every frame, in
    /// click order: chest received → revalidation (item still there, room) then storing what fits; refusal by the owner
    /// or 1.5 s without ownership → vanilla "Someone else is using it" message, nothing moves. The chest is held while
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
                if (!Resolve(gui, s_pending[i]))
                {
                    ChestReservation.Hold(s_pending[i].Chest, HoldRenew);
                    continue;
                }
                s_pending.RemoveAt(i);
                i--;
            }
        }

        /// <summary>True if the wait is over: stored, failed or dropped.</summary>
        private static bool Resolve(InventoryGui gui, Pending p)
        {
            ZNetView nview = p.Chest != null ? p.Chest.m_nview : null;
            if (nview == null || !nview.IsValid() || !p.Source.ContainsItem(p.Item))
            {
                Plugin.Log.LogInfo($"QuickStash: pending {Name(p.Item)} dropped (item or chest gone)");
                return true;
            }
            float waited = Time.time - p.Since;
            if (nview.IsOwner())
            {
                int wanted = Mathf.Min(p.Amount, p.Item.m_stack);
                int amount = Mathf.Min(wanted, QuickStash.Room(p.Chest.GetInventory(), p.Item));
                if (amount <= 0 || !QuickStash.Stash(gui, p.Source, p.Item, amount, p.Chest)) amount = 0;
                else Plugin.Log.LogInfo($"QuickStash: stored after waiting {waited:0.00} s for ownership");
                if (amount == wanted) return true;
                Plugin.Log.LogInfo($"QuickStash: {p.Chest.m_name} full on reception, "
                    + $"{wanted - amount} × {Name(p.Item)} left in the inventory");
                QuickStash.Full();
                return true;
            }
            bool refused = ChestReservation.RefusedSince(p.Chest, p.Since);
            if (!refused && waited <= Timeout) return false;
            Plugin.Log.LogInfo($"QuickStash: {Name(p.Item)} not stored, {p.Chest.m_name} "
                + (refused ? "refused by its owner" : $"still not ours after {Timeout} s"));
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, "$msg_inuse");
            return true;
        }

        private static string Name(ItemDrop.ItemData item) => QuickStash.Name(item);

        /// <summary>Hot reload.</summary>
        public static void Unload() => s_pending.Clear();
    }
}
