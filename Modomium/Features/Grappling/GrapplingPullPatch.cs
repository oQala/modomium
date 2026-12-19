using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.Grappling
{
    /// <summary>
    /// With the grappling hook attached (<c>GrapplingPoint.m_localGrappler</c>), left click pulls again like the game's
    /// jump in the air (<c>Character.Jump</c>: distance &gt; <c>m_jumpPullMaxDist</c>, <c>Pull()</c>, cost of a jump),
    /// but also on the ground and from <c>m_closeBreakDist</c>. The attack is cancelled while the hook holds: the
    /// grappling crossbow, empty, cannot shoot anyway (reloading blocked by <c>Player.m_grappling</c>).
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.SetControls), new System.Type[] {
        typeof(Vector3), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool),
        typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool) })]
    internal static class GrapplingClickPatch
    {
        private static void Prefix(Player __instance, ref bool attack, ref bool attackHold)
        {
            if (!GrapplingConfig.ClickPull.Value || __instance != Player.m_localPlayer) return;
            GrapplingPoint point = GrapplingPoint.m_localGrappler;
            if (point == null || !point.m_nview.IsOwner()) return;
            if (attack) TryPull(__instance, point);
            attack = false;
            attackHold = false;
        }

        private static void TryPull(Player player, GrapplingPoint point)
        {
            if (!point.m_secondary || point.m_anim == null) return;  // already pulling
            if (Vector3.Distance(point.transform.position, player.transform.position) <= point.m_closeBreakDist) return;
            float usage = player.m_jumpStaminaUsage;
            if (!player.HaveStamina(usage)) Hud.instance.StaminaBarEmptyFlash();
            player.UseStamina(usage - usage * player.GetEquipmentMovementModifier() + usage * player.GetEquipmentJumpStaminaModifier());
            point.Pull();
        }
    }

    /// <summary>
    /// On the ground, <c>Character.UpdateWalking</c> forces the walking speed (and caps the vertical one at 3 m/s) over
    /// the velocity set by <c>GrapplingPoint.Update</c>: toward a point no higher than the player the distance does not
    /// shrink and the pull stops after <c>m_breakEarlyTime</c>. During a pull started again (<c>Pull</c>: click or
    /// jump), the player is therefore kept "in the air" as by <c>ForceJump</c>, without its impulse or sound;
    /// <c>m_jumpTimer</c> at 0 also keeps the ground contact from registering again (<c>OnCollisionStay</c>, 0.1 s).
    /// </summary>
    [HarmonyPatch]
    internal static class GrapplingAirbornePatch
    {
        private static GrapplingPoint s_pulling;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(GrapplingPoint), nameof(GrapplingPoint.Pull), new System.Type[0])]
        private static void AfterPull(GrapplingPoint __instance)
        {
            if (GrapplingConfig.ClickPull.Value && __instance == GrapplingPoint.m_localGrappler) s_pulling = __instance;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(GrapplingPoint), nameof(GrapplingPoint.Update), new System.Type[0])]
        private static void AfterUpdate(GrapplingPoint __instance)
        {
            if (__instance != s_pulling) return;
            Character character = __instance.m_character;
            if (__instance.m_secondary || character == null || !__instance.m_nview.IsOwner())
            {
                s_pulling = null;
                return;
            }
            character.ResetGroundContact();
            character.m_lastGroundTouch = 1f;
            character.m_jumpTimer = 0f;
        }
    }
}
