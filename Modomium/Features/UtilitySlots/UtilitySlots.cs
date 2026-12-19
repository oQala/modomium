using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Modomium.Features.UtilitySlots
{
    /// <summary>
    /// Utility items worn in addition to the vanilla slot <c>Humanoid.m_utilityItem</c>, oldest to newest. The last
    /// one equipped always holds the vanilla slot (visual on the character, replicated); the others are only known
    /// here. Nothing is saved: the game keeps <c>m_equipped</c> on each item and <c>Player.EquipInventoryItems</c>
    /// re-equips them one by one on load, which rebuilds the list.
    /// </summary>
    internal static class UtilitySlots
    {
        private static readonly ConditionalWeakTable<Humanoid, List<ItemDrop.ItemData>> s_extras =
            new ConditionalWeakTable<Humanoid, List<ItemDrop.ItemData>>();
        private static readonly List<ItemDrop.ItemData> s_none = new List<ItemDrop.ItemData>(0);

        /// <summary>
        /// Non-zero during <c>EquipItem</c> (the new item is about to take the vanilla slot it has just emptied)
        /// and <c>UnequipAllItems</c> (death included): the emptied slot is then not refilled.
        /// </summary>
        internal static int SuppressPromotion;

        private static bool Active => UtilitySlotsConfig.Enabled.Value && UtilitySlotsConfig.MaxItems.Value > 1;

        internal static List<ItemDrop.ItemData> Extras(Humanoid humanoid) =>
            humanoid is Player && s_extras.TryGetValue(humanoid, out var extras) ? extras : s_none;

        internal static bool IsExtra(Humanoid humanoid, ItemDrop.ItemData item) => IndexOf(Extras(humanoid), item) >= 0;

        internal static bool IsUtility(ItemDrop.ItemData item) =>
            item?.m_shared != null && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Utility;

        /// <summary>Before <c>EquipItem</c>: should the occupant of the vanilla slot stay worn?</summary>
        internal static bool ShouldKeepOccupant(Humanoid humanoid, ItemDrop.ItemData item)
        {
            ItemDrop.ItemData occupant = humanoid.m_utilityItem;
            return Active && humanoid is Player && IsUtility(item) && occupant != null && occupant != item
                   && !SameKind(occupant, item) && !IsExtra(humanoid, item);
        }

        /// <summary>Frees the vanilla slot without unequipping its occupant: <c>EquipItem</c> then ejects nothing.</summary>
        internal static void MoveOccupantToExtras(Humanoid humanoid)
        {
            s_extras.GetOrCreateValue(humanoid).Add(humanoid.m_utilityItem);
            humanoid.m_utilityItem = null;
        }

        /// <summary><c>EquipItem</c> refused the item: the occupant takes its place back.</summary>
        internal static void RestoreOccupant(Humanoid humanoid, ItemDrop.ItemData occupant)
        {
            Remove(Extras(humanoid), occupant);
            humanoid.m_utilityItem = occupant;
        }

        /// <summary>After a successful equip: one copy per item, and no more than the cap.</summary>
        internal static void Trim(Humanoid humanoid, ItemDrop.ItemData newest)
        {
            List<ItemDrop.ItemData> extras = Extras(humanoid);
            for (int i = extras.Count - 1; i >= 0; i--)
            {
                if (i < extras.Count && extras[i] != newest && SameKind(extras[i], newest))
                    humanoid.UnequipItem(extras[i], triggerEquipEffects: false);
            }
            int max = Active ? UtilitySlotsConfig.MaxItems.Value : 1;
            while (extras.Count > 0 && extras.Count + (humanoid.m_utilityItem != null ? 1 : 0) > max)
                humanoid.UnequipItem(extras[0], triggerEquipEffects: false);
        }

        /// <summary>Removes the item from the extra slots; true if it was there.</summary>
        internal static bool RemoveExtra(Humanoid humanoid, ItemDrop.ItemData item) => Remove(Extras(humanoid), item);

        /// <summary>The vanilla slot has just been emptied: the newest extra item moves up into it (visual).</summary>
        internal static void Promote(Humanoid humanoid)
        {
            List<ItemDrop.ItemData> extras = Extras(humanoid);
            if (SuppressPromotion > 0 || humanoid.m_utilityItem != null || extras.Count == 0)
                return;
            humanoid.m_utilityItem = extras[extras.Count - 1];
            extras.RemoveAt(extras.Count - 1);
            humanoid.SetupEquipment();
        }

        /// <summary>All extra items, unequipped (death, full unequip).</summary>
        internal static void UnequipAll(Humanoid humanoid)
        {
            List<ItemDrop.ItemData> extras = Extras(humanoid);
            while (extras.Count > 0)
                humanoid.UnequipItem(extras[extras.Count - 1], triggerEquipEffects: false);
        }

        /// <summary>
        /// Brings the state back in line with the settings and the inventory: on hot reload (the previous version
        /// leaves its extra items marked <c>m_equipped</c> outside any slot) and on every settings change. Items
        /// taken back are taken in inventory order.
        /// </summary>
        internal static void Reconcile(Player player)
        {
            if (player == null)
                return;
            List<ItemDrop.ItemData> extras = s_extras.GetOrCreateValue(player);
            foreach (ItemDrop.ItemData item in player.GetInventory().GetAllItems())
            {
                if (item.m_equipped && IsUtility(item) && item != player.m_utilityItem && IndexOf(extras, item) < 0)
                    extras.Add(item);
            }
            if (!Active)
            {
                UnequipAll(player);
                return;
            }
            for (int i = extras.Count - 1; i >= 0; i--)
            {
                if (i < extras.Count && HasNewerTwin(player, extras, i))
                    player.UnequipItem(extras[i], triggerEquipEffects: false);
            }
            Promote(player);
            if (player.m_utilityItem != null)
                Trim(player, player.m_utilityItem);
            player.SetupEquipment();
        }

        /// <summary>Removes from the list the items that left the inventory; true if it changed.</summary>
        internal static bool DropMissing(Player player)
        {
            List<ItemDrop.ItemData> extras = Extras(player);
            bool changed = false;
            for (int i = extras.Count - 1; i >= 0; i--)
            {
                if (player.GetInventory().ContainsItem(extras[i]))
                    continue;
                extras[i].m_equipped = false;
                extras.RemoveAt(i);
                changed = true;
            }
            return changed;
        }

        private static bool HasNewerTwin(Humanoid humanoid, List<ItemDrop.ItemData> extras, int index)
        {
            if (humanoid.m_utilityItem != null && SameKind(humanoid.m_utilityItem, extras[index]))
                return true;
            for (int j = index + 1; j < extras.Count; j++)
            {
                if (SameKind(extras[j], extras[index]))
                    return true;
            }
            return false;
        }

        private static bool SameKind(ItemDrop.ItemData a, ItemDrop.ItemData b) => a.m_shared.m_name == b.m_shared.m_name;

        private static int IndexOf(List<ItemDrop.ItemData> list, ItemDrop.ItemData item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], item))
                    return i;
            }
            return -1;
        }

        private static bool Remove(List<ItemDrop.ItemData> list, ItemDrop.ItemData item)
        {
            int index = IndexOf(list, item);
            if (index < 0)
                return false;
            list.RemoveAt(index);
            return true;
        }
    }
}
