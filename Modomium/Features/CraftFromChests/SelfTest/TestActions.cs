using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.SelfTest
{
    /// <summary>
    /// Our side of a scenario, through the code used in play. <see cref="Craft"/> and <see cref="Place"/> chain the check
    /// and the consumption as the patches of <c>DoCrafting</c> and <c>TryPlacePiece</c> do, without the game's production in
    /// between; <see cref="RealCraft"/> runs <c>InventoryGui.DoCrafting</c> itself, whose successes count in the
    /// character's statistics.
    /// </summary>
    internal sealed class TestActions
    {
        private readonly TestBench m_bench;
        private readonly Recipe m_recipe;

        private Player Player => m_bench.Player;

        public TestActions(TestBench bench)
        {
            m_bench = bench;
            m_recipe = ScriptableObject.CreateInstance<Recipe>();
            m_recipe.m_item = bench.Items.Product;
            m_recipe.m_amount = 1;
        }

        public void Dispose() => Object.Destroy(m_recipe);

        /// <summary>Ctrl + click on the item: choice of the chests, then <see cref="StashInto"/> or the queue.</summary>
        public bool Stash(ItemDrop.ItemData item, int amount) =>
            QuickStash.QuickStash.TryStash(InventoryGui.instance, Player.m_inventory, item, amount);

        public int StashInto(Container chest, ItemDrop.ItemData item, int amount) =>
            QuickStash.QuickStash.Stash(InventoryGui.instance, Player.m_inventory, item, amount, chest);

        /// <summary>One of the ways to take <paramref name="amount"/> from the chests, in turn; false if refused.</summary>
        public bool Take(int way, int amount)
        {
            switch (way % 3)
            {
                case 0: return Craft(amount);
                case 1: return Place(amount);
                default:
                    for (int i = 0; i < amount; i++)
                        if (!Refuel()) return false;
                    return true;
            }
        }

        private bool Craft(int amount)
        {
            m_recipe.m_resources = Cost(amount);
            PullForecast forecast = PullPlan.PredictRecipe(Player, m_recipe, null, 1);
            if (forecast == null) throw new TestSetupException("no forecast for the recipe");
            if (!ChestReservation.CanConsume(Player, forecast, ChestAction.Craft)) return false;
            Player.ConsumeResources(m_recipe.m_resources, 1);
            return true;
        }

        private bool Place(int amount)
        {
            Piece piece = m_bench.Chest.m_piece;  // our own copy: its cost can be changed
            piece.m_resources = Cost(amount);
            PullForecast forecast = PullPlan.PredictPiece(Player, piece);
            if (forecast == null) throw new TestSetupException("no forecast for the piece");
            if (!ChestReservation.CanConsume(Player, forecast, ChestAction.Placement)) return false;
            Player.ConsumeResources(piece.m_resources, 0);
            return true;
        }

        /// <summary>One unit, as a press of E on a fire; true only if the fire received it.</summary>
        private bool Refuel()
        {
            int added = 0;
            FuelFromChests.Refuel(Player, m_bench.Items.Ingredient, () => added++, m_bench.Chest.transform, "");
            return added == 1;
        }

        /// <summary>End of the crafting bar in the game's own panel. Whether it crafted is read in the inventory.</summary>
        public void RealCraft(int amount)
        {
            m_recipe.m_resources = Cost(amount);
            InventoryGui gui = InventoryGui.instance;
            Recipe recipe = gui.m_craftRecipe;
            ItemDrop.ItemData upgrade = gui.m_craftUpgradeItem;
            int variant = gui.m_craftVariant;
            bool multiple = gui.m_multiCrafting;
            try
            {
                gui.m_craftRecipe = m_recipe;
                gui.m_craftUpgradeItem = null;
                gui.m_craftVariant = 0;
                gui.m_multiCrafting = false;
                gui.DoCrafting(Player);
            }
            finally
            {
                gui.m_craftRecipe = recipe;
                gui.m_craftUpgradeItem = upgrade;
                gui.m_craftVariant = variant;
                gui.m_multiCrafting = multiple;
            }
        }

        private Piece.Requirement[] Cost(int amount) => new[]
        {
            new Piece.Requirement { m_resItem = m_bench.Items.Ingredient, m_amount = amount },
        };
    }
}
