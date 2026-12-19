using System.Collections.Generic;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Item to process that a press of E on the input switch of a <c>Smelter</c> would add, taken from the inventory or
    /// chests. Stations covered: those whose inputs all give the same product (eitr refinery, spinning wheel, charcoal
    /// kiln, battering ram: only the first input, plain wood, is preferred) and the windmill (barley, or oats depending
    /// on <c>MillOats</c>, the other grain as fallback); not the smelter or the blast furnace, the mod does not choose the
    /// ore. An input carried by the player goes first (preferred, then the game's order, like vanilla), otherwise the
    /// first preferred one available in chests.
    /// </summary>
    internal static class StationInput
    {
        private const string MillPrefab = "windmill";
        private static readonly string[] s_barley = { "Barley" };
        private static readonly string[] s_oats = { "OatSeeds", "Oat" };
        private static readonly List<ItemDrop> s_preferred = new List<ItemDrop>();

        /// <summary>Input to add; null if the station is not covered or nothing is available.</summary>
        internal static ItemDrop Choose(Player player, Smelter smelter)
        {
            FillPreferred(smelter, s_preferred);
            if (s_preferred.Count == 0) return null;
            Inventory inventory = player.m_inventory;
            foreach (ItemDrop input in s_preferred)
                if (inventory.CountItems(Name(input)) > 0) return input;
            foreach (Smelter.ItemConversion conversion in smelter.m_conversion)
                if (conversion.m_from != null && inventory.CountItems(Name(conversion.m_from)) > 0) return conversion.m_from;
            foreach (ItemDrop input in s_preferred)
                if (CraftFromChestsPatch.Total(player, Name(input), -1) > 0) return input;
            return null;
        }

        private static string Name(ItemDrop item) => item.m_itemData.m_shared.m_name;

        /// <summary>Inputs taken from chests, by preference; empty if the station is not covered.</summary>
        private static void FillPreferred(Smelter smelter, List<ItemDrop> preferred)
        {
            preferred.Clear();
            if (Utils.GetPrefabName(smelter.gameObject) == MillPrefab)
            {
                bool oats = CraftFromChestsConfig.MillOats.Value;
                AddByPrefab(smelter, oats ? s_oats : s_barley, preferred);
                AddByPrefab(smelter, oats ? s_barley : s_oats, preferred);
                return;
            }
            ItemDrop first = null;
            ItemDrop product = null;
            foreach (Smelter.ItemConversion conversion in smelter.m_conversion)
            {
                if (conversion.m_from == null) continue;
                if (first == null) { first = conversion.m_from; product = conversion.m_to; }
                else if (conversion.m_to != product) return;
            }
            if (first != null) preferred.Add(first);
        }

        private static void AddByPrefab(Smelter smelter, string[] prefabs, List<ItemDrop> preferred)
        {
            foreach (string prefab in prefabs)
                foreach (Smelter.ItemConversion conversion in smelter.m_conversion)
                    if (conversion.m_from != null && conversion.m_from.name == prefab && !preferred.Contains(conversion.m_from))
                        preferred.Add(conversion.m_from);
        }
    }
}
