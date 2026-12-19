using HarmonyLib;

namespace Modomium.Features.UpgradeDiff
{
    /// <summary>
    /// Upgrade tab: <c>InventoryGui.UpdateRecipe</c> (every frame) puts in <c>m_recipeDecription</c> the tooltip of
    /// the item at the next quality (<c>ItemData.m_quality + 1</c>, <c>ItemData</c> = the player's item, null when
    /// crafting). The same tooltip is generated again at the current quality and each value that changes is annotated.
    /// The result is cached (item, quality, vanilla text): the postfix only recomputes when the text changes.
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe", new System.Type[] { typeof(Player), typeof(float) })]
    internal static class UpgradeDiffPatch
    {
        private static ItemDrop.ItemData s_cachedItem;
        private static int s_cachedQuality;
        private static string s_cachedVanilla;
        private static string s_cachedAnnotated;

        private static void Postfix(InventoryGui __instance)
        {
            if (!UpgradeDiffConfig.Enabled.Value || !__instance.m_recipeDecription.enabled)
                return;
            Recipe recipe = __instance.m_selectedRecipe.Recipe;
            ItemDrop.ItemData item = __instance.m_selectedRecipe.ItemData;
            if (recipe == null || item == null)
                return;
            string vanilla = __instance.m_recipeDecription.text;
            if (!ReferenceEquals(item, s_cachedItem) || item.m_quality != s_cachedQuality || vanilla != s_cachedVanilla)
            {
                s_cachedItem = item;
                s_cachedQuality = item.m_quality;
                s_cachedVanilla = vanilla;
                s_cachedAnnotated = UpgradeDiffText.Annotate(CurrentTooltip(recipe, item), vanilla);
            }
            if (s_cachedAnnotated != null)
                __instance.m_recipeDecription.text = s_cachedAnnotated;
        }

        /// <summary>Built as the game does (amount, "only one ingredient" line), at the current quality.</summary>
        private static string CurrentTooltip(Recipe recipe, ItemDrop.ItemData item)
        {
            string text = Localization.instance.Localize(
                ItemDrop.ItemData.GetTooltip(recipe.m_item.m_itemData, item.m_quality, crafting: true, Game.m_worldLevel, recipe.m_amount));
            if (recipe.m_requireOnlyOneIngredient)
                text += Localization.instance.Localize("\n\n<color=orange>$inventory_onlyoneingredient</color>");
            return text;
        }
    }
}
