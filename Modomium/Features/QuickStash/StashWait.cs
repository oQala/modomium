using System.Collections.Generic;
using Modomium.Features.CraftFromChests;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.QuickStash
{
    /// <summary>A chest whose ownership is awaited, and how much is meant for it.</summary>
    internal sealed class StashTarget
    {
        public readonly Container Chest;
        public int Amount;
        /// <summary>When it was chosen: an earlier refusal does not count.</summary>
        public readonly float Since = Time.time;
        private float m_nextRequest;
        private long m_owner;

        public StashTarget(Container chest, int amount)
        {
            Chest = chest;
            Amount = amount;
        }

        public bool IsOurs => ChestContent.IsAlive(Chest) && Chest.m_nview.IsOwner();

        public bool Refused => ChestReservation.RefusedSince(Chest, Since);

        /// <summary>Requests the chest: at once, at each change of owner, and again every 2 s.</summary>
        public void Request()
        {
            long owner = Chest.m_nview.GetZDO().GetOwner();
            if (owner == m_owner && Time.time < m_nextRequest) return;
            m_owner = owner;
            m_nextRequest = Time.time + ChestReservation.RequestInterval;
            ChestReservation.RequestNow(Chest);
        }
    }

    /// <summary>
    /// One clicked stack waiting for its chests; it stays in the inventory meanwhile. Split between several chests, it has
    /// one target for each.
    /// </summary>
    internal sealed class StashWait
    {
        public readonly Player Player;
        public readonly Inventory Source;
        public readonly ItemDrop.ItemData Item;
        public readonly List<StashTarget> Targets = new List<StashTarget>();
        /// <summary>Chests that refused or turned out full: not chosen again for this click.</summary>
        public readonly HashSet<Container> RuledOut = new HashSet<Container>();
        public readonly StackWatch Watch;
        private readonly float m_since = Time.time;

        public StashWait(Player player, Inventory source, ItemDrop.ItemData item)
        {
            Player = player;
            Source = source;
            Item = item;
            Watch = new StackWatch(item.m_stack, IsWorn);
        }

        /// <summary>Seconds since the click.</summary>
        public float Waited => Time.time - m_since;

        private bool IsWorn => Item.m_equipped || Player.IsEquipActionQueued(Item);

        /// <summary>What the player did with the item meanwhile (word for the log), null if nothing.</summary>
        public string Touched(InventoryGui gui)
        {
            if (!Source.ContainsItem(Item)) return "left-inventory";
            bool inHand = (gui.m_dragGo != null && gui.m_dragItem == Item)
                || (gui.m_splitDialog.IsActive && gui.m_splitItem == Item);
            return Watch.Touched(Item.m_stack, IsWorn, inHand);
        }

        /// <summary>Amount already meant for this chest.</summary>
        public int Planned(Container chest)
        {
            StashTarget target = Targets.Find(t => t.Chest == chest);
            return target != null ? target.Amount : 0;
        }

        public void Add(Container chest, int amount)
        {
            StashTarget target = Targets.Find(t => t.Chest == chest);
            if (target != null)
            {
                target.Amount += amount;
                return;
            }
            target = new StashTarget(chest, amount);
            Targets.Add(target);
            if (target.IsOurs) return;  // stored on the next frame
            Plugin.Log.LogInfo($"QuickStash: {Describe(target)}, waiting for the chest "
                + $"(owner: {ReservationLog.Describe(chest.m_nview.GetZDO().GetOwner())})");
            target.Request();
        }

        public string Describe(StashTarget target) =>
            $"{target.Amount} × {QuickStash.Name(Item)} → {(target.Chest != null ? target.Chest.m_name : "destroyed chest")}";

        /// <summary>This target is over without storing anything: audit line and log.</summary>
        public void Note(StashTarget target, string reason)
        {
            Plugin.Log.LogInfo($"QuickStash: {Describe(target)}, {reason} after {Waited:0.0} s");
            ChestAudit.Cancelled(ChestAction.Stash, reason, target.Chest, new ItemNeed(Item.m_shared.m_name, target.Amount).ToString());
            ChestAudit.Waited(ChestAction.Stash, reason, target.Chest, Waited);
        }

        /// <summary>The whole wait is over.</summary>
        public void End(string reason)
        {
            foreach (StashTarget target in Targets) Note(target, reason);
            Targets.Clear();
        }
    }
}
