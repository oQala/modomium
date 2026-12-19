using System.Collections.Generic;
using HarmonyLib;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Chests must be ours before anything is consumed (<see cref="ChestReservation.EnsureOwned"/>), otherwise the action
    /// is cancelled without consuming anything. Crafting and upgrading: planned chests requested as soon as Craft is
    /// clicked (<c>OnCraftPressed</c>) and held while the bar runs, checked at the start of <c>InventoryGui.DoCrafting</c>
    /// (end of the bar; its caller resets the bar to -1, flights planned by ItemFlight cancel themselves). Placement:
    /// at the start of <c>Player.TryPlacePiece</c>, valid placement only (a vanilla refusal keeps its message).
    /// Refuelling fires: <c>FuelFromChests.Refuel</c>.
    /// </summary>
    internal static class ChestOwnershipPatch
    {
        /// <summary>Hold renewed on every frame of the crafting bar.</summary>
        private const float CraftHold = 0.5f;

        private static readonly List<Container> s_craftChests = new List<Container>();

        [HarmonyPatch(typeof(InventoryGui), "OnCraftPressed", new System.Type[0])]
        private static class CraftPressedPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                s_craftChests.Clear();
                Player player = Player.m_localPlayer;
                if (!CraftFromChestsPatch.Active(player) || __instance.m_craftTimer != 0f) return;
                var pulls = PullPlan.PredictCraft(__instance, player);
                if (pulls == null) return;
                foreach (var pull in pulls)
                {
                    if (s_craftChests.Contains(pull.Chest)) continue;
                    s_craftChests.Add(pull.Chest);
                    ChestReservation.RequestNow(pull.Chest);
                }
            }
        }

        /// <summary>Bar running: planned chests held; stopped (crafted or cancelled): hold released.</summary>
        [HarmonyPatch(typeof(InventoryGui), "Update", new System.Type[0])]
        private static class CraftHoldPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (s_craftChests.Count == 0) return;
                if (__instance.m_craftTimer < 0f) { s_craftChests.Clear(); return; }
                foreach (var chest in s_craftChests)
                    if (chest != null) ChestReservation.Hold(chest, CraftHold);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "DoCrafting", new System.Type[] { typeof(Player) })]
        private static class DoCraftingPatch
        {
            private static bool Prefix(InventoryGui __instance, Player player)
            {
                if (!CraftFromChestsPatch.Active(player)) return true;
                var pulls = PullPlan.PredictCraft(__instance, player);
                return pulls == null || ChestReservation.EnsureOwned(player, pulls, "crafting");
            }
        }

        [HarmonyPatch(typeof(Player), "TryPlacePiece", new System.Type[] { typeof(Piece) })]
        private static class PlacePatch
        {
            private static bool Prefix(Player __instance, Piece piece, ref bool __result)
            {
                if (!CraftFromChestsPatch.Active(__instance)
                    || __instance.m_placementStatus != Player.PlacementStatus.Valid) return true;
                var pulls = PullPlan.PredictPiece(__instance, piece);
                if (pulls == null || ChestReservation.EnsureOwned(__instance, pulls, "placement")) return true;
                __result = false;
                return false;
            }
        }
    }
}
