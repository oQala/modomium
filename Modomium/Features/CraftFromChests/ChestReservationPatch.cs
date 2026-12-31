using HarmonyLib;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>Reservation tick: <c>Player.Update</c> (private, no argument).</summary>
    [HarmonyPatch(typeof(Player), "Update", new System.Type[0])]
    internal static class ChestReservationTickPatch
    {
        private static void Postfix(Player __instance) => ChestReservation.Tick(__instance);
    }

    /// <summary>Swallows the open answer when it answers one of our requests (otherwise the game would open the window).</summary>
    [HarmonyPatch(typeof(Container), "RPC_OpenResponse", new System.Type[] { typeof(long), typeof(bool) })]
    internal static class ChestReservationResponsePatch
    {
        /// <param name="uid">Session of the player who answers.</param>
        private static bool Prefix(Container __instance, long uid, bool granted) =>
            !ChestReservation.OnOpenResponse(__instance, uid, granted);
    }

    /// <summary>
    /// A real click on a chest: the answer must open the window. Prefix: for a chest of ours, it arrives during the call.
    /// Key held: the game sends nothing.
    /// </summary>
    [HarmonyPatch(typeof(Container), "Interact", new System.Type[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
    internal static class ChestReservationInteractPatch
    {
        private static void Prefix(Container __instance, bool hold)
        {
            if (!hold) ChestReservation.OnInteract(__instance);
        }
    }

    /// <summary>
    /// Chest held and owned here: another player's request gets the vanilla "in use" answer (<c>IsInUse</c> branch of
    /// <c>Container.RPC_RequestOpen</c>), ownership stays here.
    /// </summary>
    [HarmonyPatch(typeof(Container), "RPC_RequestOpen", new System.Type[] { typeof(long), typeof(long) })]
    internal static class ChestReservationHoldPatch
    {
        private static bool Prefix(Container __instance, long uid)
        {
            if (!ChestReservation.IsHeld(__instance) || !__instance.m_nview.IsOwner() || uid == ZNet.GetUID()) return true;
            Plugin.Log.LogInfo($"ChestReservation: request on {__instance.m_name} refused, chest held here");
            __instance.m_nview.InvokeRPC(uid, "RPC_OpenResponse", false);
            return false;
        }
    }
}
