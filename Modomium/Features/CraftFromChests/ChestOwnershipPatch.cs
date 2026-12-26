using System.Collections.Generic;
using HarmonyLib;
using Modomium.Features.CraftFromChests.Audit;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Everything needed must be there, in chests that are ours, before anything is produced
    /// (<see cref="ChestReservation.CanConsume"/>), otherwise the action is cancelled: the game produces first and consumes
    /// next, without checking. Crafting and upgrading: planned chests requested as soon as Craft is clicked
    /// (<c>OnCraftPressed</c>) and held while the bar runs, checked at the start of <c>InventoryGui.DoCrafting</c> (end of
    /// the bar; its caller resets the bar to -1, flights planned by ItemFlight cancel themselves). Placement: at the start
    /// of <c>Player.TryPlacePiece</c>. Refuelling fires: <c>FuelFromChests.Refuel</c>.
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
                var forecast = PullPlan.PredictCraft(__instance, player);
                if (forecast == null) return;
                foreach (var pull in forecast.Pulls)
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
                var forecast = PullPlan.PredictCraft(__instance, player);
                string action = __instance.m_craftUpgradeItem == null ? ChestAction.Craft : ChestAction.Upgrade;
                return forecast == null || ChestReservation.CanConsume(player, forecast, action);
            }
        }

        [HarmonyPatch(typeof(Player), "TryPlacePiece", new System.Type[] { typeof(Piece) })]
        private static class PlacePatch
        {
            /// <summary>
            /// Checked whatever the placement status: it dates from the last frame and <c>TryPlacePiece</c> computes it
            /// again, so a placement still "invalid" here may go through. The status only chooses the message.
            /// </summary>
            private static bool Prefix(Player __instance, Piece piece, ref bool __result)
            {
                if (!CraftFromChestsPatch.Active(__instance)) return true;
                var forecast = PullPlan.PredictPiece(__instance, piece);
                if (forecast == null || ChestReservation.CanConsume(__instance, forecast, ChestAction.Placement,
                        Refusal(__instance.m_placementStatus))) return true;
                __result = false;
                return false;
            }

            /// <summary>Message of <c>Player.TryPlacePiece</c> for a refused placement; null if valid.</summary>
            private static string Refusal(Player.PlacementStatus status) => status switch
            {
                Player.PlacementStatus.Valid => null,
                Player.PlacementStatus.NoBuildZone => "$msg_nobuildzone",
                Player.PlacementStatus.BlockedbyPlayer => "$msg_blocked",
                Player.PlacementStatus.PrivateZone => "$msg_privatezone",
                Player.PlacementStatus.MoreSpace => "$msg_needspace",
                Player.PlacementStatus.NoTeleportArea => "$msg_noteleportarea",
                Player.PlacementStatus.ExtensionMissingStation => "$msg_extensionmissingstation",
                Player.PlacementStatus.WrongBiome => "$msg_wrongbiome",
                Player.PlacementStatus.NeedCultivated => "$msg_needcultivated",
                Player.PlacementStatus.NeedDirt => "$msg_needdirt",
                Player.PlacementStatus.NotInDungeon => "$msg_notindungeon",
                Player.PlacementStatus.DeepSnow => "$msg_snowtoodeep",
                Player.PlacementStatus.NoSnow => "$msg_nosnow",
                _ => "$msg_invalidplacement",
            };
        }
    }
}
