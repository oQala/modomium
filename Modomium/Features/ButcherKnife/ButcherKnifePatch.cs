using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.ButcherKnife
{
    /// <summary>
    /// Weapon meant only for tamed animals (<c>m_tamedOnly</c>, butcher knife): <c>DoMeleeAttack</c> sweeps a cone and
    /// collects its targets through <c>AddHitPoint</c> (only caller); any target other than the creature the local
    /// player aims at (<c>Player.GetHoverCreature</c>) is refused there. <c>go</c> comes from
    /// <c>Projectile.FindHitObject</c> (object carrying the IDestructible, hence the Character).
    /// </summary>
    [HarmonyPatch(typeof(Attack), "AddHitPoint", new System.Type[] { typeof(List<Attack.HitPoint>), typeof(GameObject), typeof(Collider), typeof(Vector3), typeof(float), typeof(bool) })]
    internal static class ButcherKnifePatch
    {
        private static bool Prefix(Attack __instance, GameObject go)
        {
            if (!ButcherKnifeConfig.Enabled.Value)
                return true;
            Player player = Player.m_localPlayer;
            if (player == null || __instance.m_character != player || __instance.m_weapon == null || !__instance.m_weapon.m_shared.m_tamedOnly)
                return true;
            Character target = player.GetHoverCreature();
            return target != null && go.GetComponent<Character>() == target;
        }
    }
}
