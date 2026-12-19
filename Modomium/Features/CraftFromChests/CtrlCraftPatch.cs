using HarmonyLib;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Ctrl + click on the Craft button (crafting and upgrading: same button): chests/inventory order reversed
    /// (<see cref="PullOrder.Inverted"/>) until the end of the crafting bar: consumption (<c>DoCrafting</c>) only happens
    /// then, and ItemFlight plans its flights from the start. The click goes through <c>Button.onClick</c> →
    /// <c>InventoryGui.OnCraftPressed</c> (private), whose Prefix reads Ctrl at the time of the click. Hovering the button
    /// recalls what Ctrl + click does when vanilla has nothing to show there.
    /// </summary>
    internal static class CtrlCraftPatch
    {
        /// <summary>Craft started with Ctrl held: flag kept until the crafting bar stops.</summary>
        private static bool s_armed;

        [HarmonyPatch(typeof(InventoryGui), "OnCraftPressed", new System.Type[0])]
        private static class CraftPressedPatch
        {
            private static void Prefix()
            {
                s_armed = CraftFromChestsPatch.Active(Player.m_localPlayer) && PullOrder.CtrlHeld;
                PullOrder.Inverted = s_armed;
                if (s_armed) PullOrder.CtrlUsed = true;
            }
        }

        /// <summary>Crafting bar stopped (crafted, Cancel, panel closed, start refused): normal order.</summary>
        [HarmonyPatch(typeof(InventoryGui), "Update", new System.Type[0])]
        private static class CraftWatchPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (!s_armed || __instance.m_craftTimer >= 0f) return;
                s_armed = false;
                PullOrder.Inverted = false;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe", new System.Type[] { typeof(Player), typeof(float) })]
        private static class HintPatch
        {
            private static void Postfix(InventoryGui __instance, Player player)
            {
                if (!CraftFromChestsPatch.Active(player) || !__instance.m_craftButton.interactable) return;
                UITooltip tooltip = __instance.m_craftButton.GetComponent<UITooltip>();
                if (tooltip != null && tooltip.m_text.Length == 0) tooltip.m_text = PullOrder.CraftHint;
            }
        }
    }
}
