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

    /// <summary>Forecast of an action: withdrawals from chests, and what neither the chests nor the inventory hold.</summary>
    internal sealed class PullForecast
    {
        public readonly List<Pull> Pulls = new List<Pull>();
        public readonly List<ItemNeed> Missing = new List<ItemNeed>();
    }

    /// <summary>
    /// Forecast of chest withdrawals for a list of requirements, with the same chests / inventory order as consumption
    /// (<c>CraftFromChestsConsumePatch</c>); removes nothing. Used to animate the items leaving as soon as crafting
    /// starts (ItemFlight), before the actual consumption, and to check before producing anything that all of it is there
    /// and in chests we own (<c>ChestOwnershipPatch</c>).
    /// </summary>
    internal static class PullPlan
    {
        /// <summary>
        /// Forecast of the panel's current craft, with the parameters of <c>InventoryGui.DoCrafting</c>; null when it
        /// will not go through <c>ConsumeResources</c> ("any one ingredient", cost disabled).
        /// </summary>
        public static PullForecast PredictCraft(InventoryGui gui, Player player) =>
            PredictRecipe(player, gui.m_craftRecipe, gui.m_craftUpgradeItem, gui.m_multiCrafting ? gui.m_multiCraftAmount : 1);

        /// <summary>
        /// Forecast of a recipe: crafting (<paramref name="upgrade"/> null) or upgrading <paramref name="upgrade"/> to
        /// the next level; null like <see cref="PredictCraft"/>.
        /// </summary>
        public static PullForecast PredictRecipe(Player player, Recipe recipe, ItemDrop.ItemData upgrade, int multiplier)
        {
            if (recipe == null || player.NoCostCheat() || ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost)) return null;
            // Not through Recipe.GetAmount: it throws when the inventory holds none of the possible ingredients.
            if (recipe.m_requireOnlyOneIngredient) return null;
            int quality = upgrade == null ? 1 : upgrade.m_quality + 1;
            return Predict(player, recipe.m_resources, quality, multiplier);
        }

        /// <summary>Forecast for placing <paramref name="piece"/> (parameters of <c>Player.TryPlacePiece</c>); null if placing costs nothing.</summary>
        public static PullForecast PredictPiece(Player player, Piece piece)
        {
            if (piece == null || player.m_noPlacementCost || ZoneSystem.instance.GetGlobalKey(piece.FreeBuildKey())) return null;
            return Predict(player, piece.m_resources, 0, 1);
        }

        /// <summary>All qualities together, as the game consumes (<c>itemQuality</c> -1).</summary>
        private static PullForecast Predict(Player player, Piece.Requirement[] requirements, int qualityLevel, int multiplier)
        {
            CraftingStation station = player.GetCurrentCraftingStation();
            var items = new List<ItemDrop>();
            var needs = new List<ItemNeed>();
            foreach (Piece.Requirement req in requirements)
            {
                if (!CraftFromChestsPatch.Applies(req, station)) continue;
                items.Add(req.m_resItem);
                needs.Add(new ItemNeed(req.m_resItem.m_itemData.m_shared.m_name, req.GetAmount(qualityLevel) * multiplier));
            }
            List<Container> chests = NearbyChests.Find(player.transform.position);
            var forecast = new PullForecast();
            var withdrawals = new List<Withdrawal>();
            WithdrawalPlan.Compute(needs, chests.Count,
                (source, name) => (source == WithdrawalPlan.Inventory ? player.m_inventory : chests[source].GetInventory()).CountItems(name),
                PullOrder.ChestsFirst, withdrawals, forecast.Missing);
            foreach (Withdrawal w in withdrawals)
                if (w.Source != WithdrawalPlan.Inventory) forecast.Pulls.Add(new Pull(chests[w.Source], items[w.Need], w.Amount));
            return forecast;
        }
    }
}
