using UnityEngine;

namespace Modomium.Features.CraftFromChests.SelfTest
{
    /// <summary>
    /// The two items of the test: the ingredient, and what is crafted with it. Neither is in the player's inventory, so
    /// that hers are never touched, and both are already known to her, so that nothing gets discovered.
    /// </summary>
    internal sealed class TestItems
    {
        /// <summary>Quantities drawn by the scenarios stay below one stack.</summary>
        public const int MinStack = 50;

        private static readonly string[] s_candidates =
        {
            "Wood", "Stone", "Resin", "Raspberry", "Blueberries", "Mushroom", "Dandelion", "LeatherScraps", "BoneFragments",
            "Coal", "RoundLog", "FineWood", "Feathers", "DeerHide", "Thistle", "Honey", "GreydwarfEye",
        };

        public readonly ItemDrop Ingredient;
        public readonly ItemDrop Product;

        private TestItems(ItemDrop ingredient, ItemDrop product)
        {
            Ingredient = ingredient;
            Product = product;
        }

        public static TestItems Choose(Player player, out string refusal)
        {
            ItemDrop ingredient = null;
            foreach (string name in s_candidates)
            {
                GameObject prefab = ObjectDB.instance.GetItemPrefab(name);
                ItemDrop item = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (item == null || item.m_itemData.m_shared.m_maxStackSize < MinStack || !player.IsKnownMaterial(Name(item))
                    || player.m_inventory.ContainsItemByName(Name(item))) continue;
                if (ingredient != null)
                {
                    refusal = null;
                    return new TestItems(ingredient, item);
                }
                ingredient = item;
            }
            refusal = "needs two common materials you know but do not carry (wood, stone, resin, etc.): put some away";
            return null;
        }

        public static string Name(ItemDrop item) => item.m_itemData.m_shared.m_name;

        public static ItemDrop.ItemData New(ItemDrop item, int amount)
        {
            ItemDrop.ItemData data = item.m_itemData.Clone();
            data.m_dropPrefab = item.gameObject;
            data.m_stack = amount;
            data.m_quality = 1;
            data.m_worldLevel = Game.m_worldLevel;
            data.m_pickedUp = true;  // otherwise the game adds it to the player's statistics
            return data;
        }
    }
}
