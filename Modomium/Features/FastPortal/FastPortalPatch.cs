using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.FastPortal
{
    /// <summary>
    /// Portal teleport (m_distantTeleport) rewritten without the fixed 8 s threshold: the player is moved as soon as
    /// the screen is black, and comes back as soon as the arrival zone is ready and a floor is found. Dungeon
    /// teleporters (not distant) keep the game's behaviour.
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.UpdateTeleport), new System.Type[] { typeof(float) })]
    internal static class FastPortalPatch
    {
        /// <summary>The game's fallback: past this delay, the player is put on the terrain height even without a floor found.</summary>
        private const float FallbackSeconds = 15f;

        /// <summary>Destination already loaded on departure (same base): no settle delay.</summary>
        private static bool s_loadedAtStart;
        private static float s_readySince;

        private static bool Prefix(Player __instance, float dt)
        {
            if (!FastPortalConfig.Enabled.Value || !__instance.m_teleporting || !__instance.m_distantTeleport)
                return true;

            if (__instance.m_teleportTimer == 0f)
            {
                s_loadedAtStart = FastPortalArrival.IsFullyLoaded(__instance.m_teleportTargetPos);
                s_readySince = -1f;
            }
            __instance.m_teleportCooldown = 0f;
            __instance.m_teleportTimer += dt;
            if (WaitingForBlackScreen(__instance))
                return false;

            MoveToTarget(__instance);
            if (!ArrivalReady(__instance))
                return false;

            if (ZoneSystem.instance.FindFloor(__instance.m_teleportTargetPos, out float _))
            {
                Finish(__instance);
            }
            else if (__instance.m_teleportTimer > FallbackSeconds)
            {
                Vector3 position = __instance.transform.position;
                position.y = ZoneSystem.instance.GetSolidHeight(__instance.m_teleportTargetPos) + 0.5f;
                __instance.transform.position = position;
                Finish(__instance);
            }
            return false;
        }

        /// <summary>
        /// The game's condition (target zone and near objects), then, if the destination was not loaded on departure:
        /// complete active area and settle delay. The 15 s fallback applies in any case.
        /// </summary>
        private static bool ArrivalReady(Player player)
        {
            if (!ZNetScene.instance.IsAreaReady(player.m_teleportTargetPos))
                return false;
            if (s_loadedAtStart || player.m_teleportTimer > FallbackSeconds)
                return true;
            if (s_readySince < 0f)
            {
                if (!FastPortalArrival.IsFullyLoaded(player.m_teleportTargetPos))
                    return false;
                s_readySince = player.m_teleportTimer;
            }
            return player.m_teleportTimer - s_readySince >= FastPortalConfig.SettleSeconds.Value;
        }

        /// <summary>The HUD fade only reacts: wait until it is complete, with the vanilla delay (2 s) as a fallback.</summary>
        private static bool WaitingForBlackScreen(Player player)
        {
            if (player.m_teleportTimer > 2f || Hud.instance == null)
                return false;
            return Hud.instance.m_loadingScreen.alpha < 1f;
        }

        /// <summary>Same operations as the game; repeated every frame while the zone is not ready.</summary>
        private static void MoveToTarget(Player player)
        {
            Vector3 dir = player.m_teleportTargetRot * Vector3.forward;
            player.transform.position = player.m_teleportTargetPos;
            player.transform.rotation = player.m_teleportTargetRot;
            player.m_body.linearVelocity = Vector3.zero;
            player.m_maxAirAltitude = player.transform.position.y;
            EnvMan.instance.ForceInstantEnvironmentSwitch();
            player.SetLookDir(dir);
        }

        private static void Finish(Player player)
        {
            player.m_teleportTimer = 0f;
            player.m_teleporting = false;
            player.ResetCloth();
        }
    }

    /// <summary>
    /// Shorter fade to black for teleports. The fade back happens once the player is no longer teleporting: remember
    /// that it follows a teleport until the screen is transparent again.
    /// </summary>
    [HarmonyPatch(typeof(Hud), nameof(Hud.GetFadeDuration), new System.Type[] { typeof(Player) })]
    internal static class FastPortalFadePatch
    {
        private static bool s_teleportFade;

        private static void Postfix(Hud __instance, Player player, ref float __result)
        {
            if (!FastPortalConfig.Enabled.Value)
            {
                s_teleportFade = false;
                return;
            }
            if (player != null && player.IsTeleporting())
                s_teleportFade = true;
            else if (player == null || player.IsDead() || player.IsSleeping() || __instance.m_loadingScreen.alpha <= 0f)
                s_teleportFade = false;

            if (s_teleportFade)
                __result = Mathf.Max(FastPortalConfig.FadeSeconds.Value, 0.01f);
        }
    }
}
