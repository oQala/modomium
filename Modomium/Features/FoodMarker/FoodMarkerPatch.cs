using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Modomium.Food;
using TMPro;

namespace Modomium.Features.FoodMarker
{
    /// <summary>
    /// Once the recipe list is rebuilt, puts a colored dot for each main stat in front of each dish name (TMP_Text
    /// "name", rich text on). The rows are created again on every refresh, so the prefix is never applied twice.
    /// Independent of the order of the postfixes on this method.
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.UpdateRecipeList), typeof(List<Recipe>))]
    internal static class FoodMarkerPatch
    {
        private static void Postfix(InventoryGui __instance)
        {
            if (!FoodMarkerConfig.Enabled.Value)
                return;
            foreach (var pair in __instance.m_availableRecipes)
            {
                var profile = FoodProfile.Of(pair.Recipe.m_item.m_itemData.m_shared);
                if (!profile.IsFood)
                    continue;
                var name = pair.InterfaceElement.transform.Find("name").GetComponent<TMP_Text>();
                name.text = Marker(profile) + " " + name.text;
            }
        }

        private static string Marker(FoodProfile profile)
        {
            var glyph = FoodMarkerConfig.Glyph.Value;
            var dots = string.Concat(profile.Dominant.Select(stat => $"<color={FoodColors.Hex(stat)}>{glyph}</color>"));
            return $"<size={FoodMarkerConfig.GlyphScale.Value}%>{dots}</size>";
        }
    }
}
