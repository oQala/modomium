using System.Collections.Generic;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>A withdrawal (planned or done): <paramref name="Amount"/> of the item from a chest.</summary>
    internal readonly struct Pull
    {
        public readonly Container Chest;
        public readonly ItemDrop Item;
        public readonly int Amount;

        public Pull(Container chest, ItemDrop item, int amount)
        {
            Chest = chest;
            Item = item;
            Amount = amount;
        }
    }

    /// <summary>
    /// Forecast of chest withdrawals for a list of requirements, with the same chests / inventory order as consumption
    /// (<c>CraftFromChestsConsumePatch</c>); removes nothing. Used to animate the items leaving as soon as crafting
    /// starts (ItemFlight), before the actual consumption, and to check chest ownership before consuming
    /// (<c>ChestOwnershipPatch</c>).
    /// </summary>
    internal static class PullPlan
    {
        /// <summary>
        /// Withdrawals of the panel's current craft, with the parameters of <c>InventoryGui.DoCrafting</c>; null when it
        /// will not go through <c>ConsumeResources</c> ("any one ingredient", cost disabled).
        /// </summary>
        public static List<Pull> PredictCraft(InventoryGui gui, Player player) =>
            PredictRecipe(player, gui.m_craftRecipe, gui.m_craftUpgradeItem, gui.m_multiCrafting ? gui.m_multiCraftAmount : 1);

        /// <summary>
        /// Withdrawals of a recipe: crafting (<paramref name="upgrade"/> null) or upgrading <paramref name="upgrade"/> to
        /// the next level; null like <see cref="PredictCraft"/>.
        /// </summary>
        public static List<Pull> PredictRecipe(Player player, Recipe recipe, ItemDrop.ItemData upgrade, int multiplier)
        {
            if (recipe == null || player.NoCostCheat() || ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost)) return null;
            // Not through Recipe.GetAmount: it throws when the inventory holds none of the possible ingredients.
            if (recipe.m_requireOnlyOneIngredient) return null;
            int quality = upgrade == null ? 1 : upgrade.m_quality + 1;
            return Predict(player, recipe.m_resources, quality, -1, multiplier);
        }

        /// <summary>Withdrawals for placing <paramref name="piece"/> (parameters of <c>Player.TryPlacePiece</c>); null if placing costs nothing.</summary>
        public static List<Pull> PredictPiece(Player player, Piece piece)
        {
            if (piece == null || player.m_noPlacementCost || ZoneSystem.instance.GetGlobalKey(piece.FreeBuildKey())) return null;
            return Predict(player, piece.m_resources, 0, -1, 1);
        }

        public static List<Pull> Predict(Player player, Piece.Requirement[] requirements, int qualityLevel, int itemQuality, int multiplier)
        {
            var pulls = new List<Pull>();
            CraftingStation station = player.GetCurrentCraftingStation();
            foreach (Piece.Requirement req in requirements)
            {
                if (!CraftFromChestsPatch.Applies(req, station)) continue;
                int need = req.GetAmount(qualityLevel) * multiplier;
                if (!PullOrder.ChestsFirst)
                    need -= player.m_inventory.CountItems(req.m_resItem.m_itemData.m_shared.m_name, itemQuality);
                if (need > 0)
                    NearbyChests.Plan(player.transform.position, req.m_resItem, need, itemQuality, pulls);
            }
            return pulls;
        }
    }
}
