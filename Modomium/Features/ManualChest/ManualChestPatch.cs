using HarmonyLib;

namespace Modomium.Features.ManualChest
{
    /// <summary>Button set up when the UI starts, refreshed whenever the chest changes, reset on close.</summary>
    internal static class ManualChestPatch
    {
        private static Container s_shown;

        [HarmonyPatch(typeof(InventoryGui), "Awake", new System.Type[0])]
        private static class AwakePatch
        {
            private static void Postfix() => ManualChestButton.Install();
        }

        /// <summary>The chest panel is shown only here (chest owned): the ZDO flag can then be read.</summary>
        [HarmonyPatch(typeof(InventoryGui), "UpdateContainer", new System.Type[] { typeof(Player) })]
        private static class UpdateContainerPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                Container current = __instance.m_currentContainer;
                if (current == s_shown) return;
                s_shown = current;
                if (current != null) ManualChestButton.Refresh(__instance);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Hide", new System.Type[0])]
        private static class HidePatch
        {
            private static void Postfix()
            {
                s_shown = null;
                ManualChestHoldPatch.Reset();
            }
        }
    }
}
