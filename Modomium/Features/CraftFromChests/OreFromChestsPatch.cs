using HarmonyLib;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Input of the stations covered by <see cref="StationInput"/> (charcoal kiln, spinning wheel, eitr refinery,
    /// windmill, battering ram): E adds one unit taken from the inventory or chests, like refuelling fires. A hotbar item
    /// used on the station stays vanilla; nothing available: vanilla ("nothing to process").
    /// </summary>
    [HarmonyPatch(typeof(Smelter), "OnAddOre", new System.Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    internal static class OreFromChestsPatch
    {
        private static bool Prefix(Smelter __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            Player player = user as Player;
            if (item != null || !CraftFromChestsPatch.Active(player)) return true;
            ItemDrop input = StationInput.Choose(player, __instance);
            if (!FuelFromChests.Active(player, input, __instance.m_nview)) return true;
            if (__instance.GetQueueSize() >= __instance.m_maxOre)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_itsfull");
                __result = false;
                return false;
            }
            if (!FuelFromChests.Refuel(player, input, () => AddOre(__instance, input), __instance.transform,
                    "$msg_added " + input.m_itemData.m_shared.m_name, ChestAction.StationInput)) return true;
            __result = true;
            return false;
        }

        /// <summary>End of the vanilla <c>OnAddOre</c>: RPC (prefab name, not cheated) then the add animation.</summary>
        private static void AddOre(Smelter smelter, ItemDrop input)
        {
            smelter.m_nview.InvokeRPC("RPC_AddOre", input.gameObject.name, false);
            smelter.m_addedOreTime = Time.time;
            if (smelter.m_addOreAnimationDuration > 0f) smelter.SetAnimation(true);
        }
    }

    /// <summary>
    /// Hovering the input: "Add Wood 3 (12)". The vanilla label ("Add Wood", "Add item", "Add") is replaced by "Add" +
    /// the item E will take, which may differ (fine wood carried by the player).
    /// </summary>
    [HarmonyPatch(typeof(Smelter), "OnHoverAddOre", new System.Type[0])]
    internal static class OreFromChestsHoverPatch
    {
        private static void Postfix(Smelter __instance, ref string __result)
        {
            Player player = Player.m_localPlayer;
            if (!CraftFromChestsPatch.Active(player)) return;
            ItemDrop input = StationInput.Choose(player, __instance);
            if (!FuelFromChests.Active(player, input, __instance.m_nview)) return;
            string tooltip = Localization.instance.Localize(__instance.m_addOreTooltip);
            if (!__result.EndsWith(tooltip)) return;
            __result = __result.Substring(0, __result.Length - tooltip.Length)
                       + Localization.instance.Localize("$piece_smelter_add " + input.m_itemData.m_shared.m_name);
            __result = FuelFromChests.Annotate(__result, player, input, true);
        }
    }
}
