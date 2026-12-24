using HarmonyLib;

namespace Modomium.Features.SpiritCaller
{
    /// <summary>
    /// Prefix: the game reads the sit key later in the same frame. <c>m_hovering</c> is the previous frame's
    /// (<c>UpdateHover</c> runs after).
    /// </summary>
    [HarmonyPatch(typeof(Player), "Update", new System.Type[0])]
    internal static class SpiritPlayerUpdatePatch
    {
        private static void Prefix(Player __instance)
        {
            if (__instance != Player.m_localPlayer)
                return;
            SpiritDismiss.HandleKey(__instance);
            SpiritPassThrough.Tick(__instance);
        }
    }

    /// <summary>
    /// Between the dismissal trigger and its "Hit" event, no attack starts: the animator does not report the animation
    /// yet, so the game would accept one, and the event would fire it early.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack), new[] { typeof(Character), typeof(bool) })]
    internal static class SpiritStartAttackPatch
    {
        private static bool Prefix(Humanoid __instance, ref bool __result)
        {
            if (!SpiritDismiss.HitPending || __instance != Player.m_localPlayer)
                return true;
            __result = false;
            return false;
        }
    }

    /// <summary>The "Hit" event of the dismissal animation goes to no attack.</summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.OnAttackTrigger), new System.Type[0])]
    internal static class SpiritHitPatch
    {
        private static bool Prefix(Humanoid __instance) =>
            __instance != Player.m_localPlayer || !SpiritDismiss.ConsumeHit();
    }

    [HarmonyPatch(typeof(Tameable), nameof(Tameable.GetHoverText), new System.Type[0])]
    internal static class SpiritHoverPatch
    {
        private static void Postfix(Tameable __instance, ref string __result) => __result += SpiritDismiss.Hint(__instance);
    }
}
