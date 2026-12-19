using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.RecipeKeyboardNav
{
    /// <summary>
    /// Every frame the inventory is visible, the up/down arrow keys move the selected recipe, as the gamepad stick does
    /// (InventoryGui.UpdateRecipeGamepadInput), centering it in the list.
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Update), new System.Type[0])]
    internal static class RecipeKeyboardNavPatch
    {
        private static void Postfix(InventoryGui __instance)
        {
            if (!RecipeKeyboardNavConfig.Enabled.Value || !CanNavigate(__instance))
                return;

            int step = ZInput.GetKeyDown(KeyCode.DownArrow) ? 1 : ZInput.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
            if (step == 0)
                return;

            int last = __instance.m_availableRecipes.Count - 1;
            int index = Mathf.Clamp(__instance.GetSelectedRecipeIndex() + step, 0, last);
            __instance.SetRecipe(index, center: true);
        }

        /// <summary>Same guards as the game uses for its own inventory shortcuts (chat, console, menu…).</summary>
        private static bool CanNavigate(InventoryGui gui)
        {
            return InventoryGui.IsVisible()
                && gui.m_availableRecipes.Count > 0
                && (Chat.instance == null || !Chat.instance.HasFocus())
                && !Console.IsVisible()
                && !Menu.IsVisible();
        }
    }
}
