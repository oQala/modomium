using HarmonyLib;
using Modomium.Features.CraftFromChests;
using UnityEngine;

namespace Modomium.Features.ItemFlight
{
    /// <summary>
    /// Start of flights. Crafting and upgrading: from <c>InventoryGui.OnCraftPressed</c> (crafting bar started, i.e.
    /// <c>m_craftTimer</c> at 0), on a forecast of the withdrawals; the actual consumption at the end of the bar confirms
    /// them (<c>CraftFromChestsPatch.Consumed</c>), and <c>m_craftTimer</c> back to -1 without consumption (Cancel, panel
    /// closed, station left, inventory full) cancels them. Hammer: placement then consumption in the same frame,
    /// flights on the actual withdrawals to the build ghost recorded in <c>Player.PlacePiece</c>. Fires: destination
    /// given by the event. Actual withdrawals are also broadcast to the other players (<see cref="FlightBroadcast"/>):
    /// on their side, a craft's flight leaves at consumption, not on click.
    /// </summary>
    internal static class ItemFlightPatch
    {
        private static bool s_craftPending;
        private static Vector3 s_placeTarget;
        private static int s_placeFrame = -1;

        public static void Install()
        {
            CraftFromChestsPatch.Consumed -= OnConsumed;
            CraftFromChestsPatch.Consumed += OnConsumed;
            FlightBroadcast.Install();
        }

        public static void Unload()
        {
            CraftFromChestsPatch.Consumed -= OnConsumed;
            FlightBroadcast.Unload();
            ItemFlight.Unload();
        }

        private static bool Active(Player player) =>
            ItemFlightConfig.Enabled.Value && CraftFromChestsPatch.Active(player);

        /// <summary>
        /// Withdrawals done: broadcast to the other players (even if our flights are disabled, the choice is theirs), then
        /// local flight, except for a craft whose flights already left on click (they become non-cancellable).
        /// </summary>
        private static void OnConsumed(Player player, System.Collections.Generic.List<Pull> taken, Vector3? destination)
        {
            bool craft = !destination.HasValue && Time.frameCount != s_placeFrame;
            Vector3 target = destination ?? (craft ? CraftTarget(player) : s_placeTarget);
            if (taken.Count > 0) FlightBroadcast.SendToPoint(taken, target);
            if (craft && s_craftPending)
            {
                s_craftPending = false;
                ItemFlight.CommitCraft();
                return;
            }
            if (Active(player) && taken.Count > 0) ItemFlight.Launch(taken, target, false);
        }

        /// <summary>Center of the crafting station, otherwise of the player (crafting by hand).</summary>
        private static Vector3 CraftTarget(Player player)
        {
            CraftingStation station = player.GetCurrentCraftingStation();
            return station != null ? ItemFlight.Center(station.gameObject) : player.GetCenterPoint();
        }

        [HarmonyPatch(typeof(InventoryGui), "OnCraftPressed", new System.Type[0])]
        private static class CraftPressedPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                Player player = Player.m_localPlayer;
                if (!Active(player) || __instance.m_craftTimer != 0f) return;
                var forecast = PullPlan.PredictCraft(__instance, player);
                if (forecast == null || forecast.Pulls.Count == 0) return;
                ItemFlight.Launch(forecast.Pulls, CraftTarget(player), true);
                s_craftPending = true;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Update", new System.Type[0])]
        private static class CraftWatchPatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (!s_craftPending || __instance.m_craftTimer >= 0f) return;
                s_craftPending = false;
                ItemFlight.CancelCraft();
            }
        }

        [HarmonyPatch(typeof(Player), "PlacePiece",
            new System.Type[] { typeof(Piece), typeof(Vector3), typeof(Quaternion), typeof(bool), typeof(bool) })]
        private static class PlacePiecePatch
        {
            private static void Prefix(Player __instance, Vector3 pos)
            {
                GameObject ghost = __instance.m_placementGhost;
                s_placeTarget = ghost != null ? ItemFlight.Center(ghost) : pos + Vector3.up * 0.5f;
                s_placeFrame = Time.frameCount;
            }
        }
    }
}
