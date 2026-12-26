using System.Collections.Generic;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>What a write to a chest is made for (value of "action" in the audit file, and word used in the log).</summary>
    internal static class ChestAction
    {
        public const string Craft = "craft", Upgrade = "upgrade", Placement = "placement", Refuel = "refuel",
            StationInput = "station-input", Stash = "stash";
    }

    /// <summary>
    /// Measures one write to a chest: created just before, <see cref="End"/> just after. The conservation check runs even
    /// with the audit off: a mismatch is a lost or duplicated item, always reported.
    /// </summary>
    internal sealed class ChestWrite
    {
        public readonly string Action;
        public readonly Container Chest;
        public readonly uint RevisionBefore;
        public readonly ushort OwnerRevisionBefore;
        private readonly Inventory m_inventory;
        private readonly ItemCounts m_chestBefore;
        private readonly ItemCounts m_inventoryBefore;

        public string Item { get; private set; }
        public Dictionary<(string Name, int Quality), int> ChestDiff { get; private set; }
        public int ChestCountBefore { get; private set; }
        public int ChestCountAfter { get; private set; }
        public int InventoryCountBefore { get; private set; }
        public int InventoryCountAfter { get; private set; }
        /// <summary>Null when the transfer is conserved and saved.</summary>
        public string Fault { get; private set; }

        /// <param name="inventory">The other side: inventory the item leaves, or the player's one for a withdrawal.</param>
        public ChestWrite(string action, Container chest, Inventory inventory)
        {
            Action = action;
            Chest = chest;
            m_inventory = inventory;
            ZDO zdo = chest.m_nview.GetZDO();
            RevisionBefore = zdo.DataRevision;
            OwnerRevisionBefore = zdo.OwnerRevision;
            m_chestBefore = ChestAudit.Contents(chest.m_inventory);
            m_inventoryBefore = ChestAudit.Contents(inventory);
        }

        /// <summary>Write done: the chest and the inventory should have changed by these amounts of <paramref name="item"/>.</summary>
        public void End(string item, int chestExpected, int inventoryExpected) =>
            SafeEffect.Run("write check", () => Check(item, chestExpected, inventoryExpected));

        private void Check(string item, int chestExpected, int inventoryExpected)
        {
            ItemCounts chest = ChestAudit.Contents(Chest.m_inventory), inventory = ChestAudit.Contents(m_inventory);
            Item = item;
            ChestDiff = ItemCounts.Diff(m_chestBefore, chest);
            ChestCountBefore = m_chestBefore.Total(item);
            ChestCountAfter = chest.Total(item);
            InventoryCountBefore = m_inventoryBefore.Total(item);
            InventoryCountAfter = inventory.Total(item);
            Fault = ItemCounts.Fault(ChestDiff, ItemCounts.Diff(m_inventoryBefore, inventory), item, chestExpected, inventoryExpected);
            if (Fault == null && ChestDiff.Count > 0 && Chest.m_nview.GetZDO().DataRevision == RevisionBefore)
                Fault = "chest changed but not saved";
            if (Fault != null)
                Plugin.Log.LogError($"CraftFromChests: {Action} of {item} with {Chest.m_name}, amounts do not add up: {Fault}");
            ChestAudit.Wrote(this);
        }
    }
}
