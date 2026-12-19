using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.EitrRadiation
{
    /// <summary>
    /// A running eitr refinery (child <c>_enabled</c>) and eitr on the ground (child <c>attach</c>) carry
    /// <c>Radiator</c>s: on the owner of their ZDO, a loop throws a "radiation" projectile every few seconds
    /// (30 lightning + 30 poison, 20 m/s, 2 s lifetime, no attacker); on impact, that client calls
    /// <c>Character.Damage</c> or <c>WearNTear.Damage</c> (built pieces), which send <c>RPC_Damage</c> to the target's
    /// owner. The hit is therefore dropped at both ends: when sent (also protects the targets of players without the
    /// mod when the sender has it) and when received (protects when the sender does not have it). Trees and rocks: no
    /// chop nor pickaxe damage, the projectile does nothing to them. It keeps its flight and impact effect.
    /// Signature of a radiation hit: no attacker, damage identical to that of a Radiator's projectile, impact point
    /// within that Radiator's range. Only these two prefabs carry a Radiator (prefab bundle, 1.0.15); eitr placed on
    /// an item stand carries one too (the stand instantiates its <c>attach</c> child), hence a filter on the Radiator
    /// and not on the host prefab.
    /// </summary>
    internal static class EitrRadiationFilter
    {
        private const float RangeMargin = 5f;

        public static bool IsRadiationHit(HitData hit)
        {
            if (!EitrRadiationConfig.Enabled.Value || hit.HaveAttacker() || !hit.m_ranged)
                return false;
            // Inactive ones included: a refinery that stops disables its Radiators, their projectiles still fly for 2 s.
            foreach (Radiator radiator in Object.FindObjectsByType<Radiator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (Matches(radiator, hit))
                    return true;
            }
            return false;
        }

        private static bool Matches(Radiator radiator, HitData hit)
        {
            Projectile projectile = radiator.m_projectile != null ? radiator.m_projectile.GetComponent<Projectile>() : null;
            if (projectile == null || !SameDamage(projectile.m_damage, hit.m_damage))
                return false;
            float range = radiator.m_velocity * projectile.m_ttl + RangeMargin;
            return (hit.m_point - radiator.transform.position).sqrMagnitude <= range * range;
        }

        private static bool SameDamage(HitData.DamageTypes a, HitData.DamageTypes b) =>
            a.m_damage == b.m_damage && a.m_blunt == b.m_blunt && a.m_slash == b.m_slash && a.m_pierce == b.m_pierce
            && a.m_chop == b.m_chop && a.m_pickaxe == b.m_pickaxe && a.m_fire == b.m_fire && a.m_frost == b.m_frost
            && a.m_lightning == b.m_lightning && a.m_poison == b.m_poison && a.m_spirit == b.m_spirit
            && a.m_nonPlayer == b.m_nonPlayer;
    }

    /// <summary>Sender side: the hit is not sent.</summary>
    [HarmonyPatch(typeof(Character), nameof(Character.Damage), new System.Type[] { typeof(HitData) })]
    internal static class EitrRadiationSendPatch
    {
        private static bool Prefix(HitData hit) => !EitrRadiationFilter.IsRadiationHit(hit);
    }

    /// <summary>Target side: the received hit is ignored (no damage, no effect, no number).</summary>
    [HarmonyPatch(typeof(Character), "RPC_Damage", new System.Type[] { typeof(long), typeof(HitData) })]
    internal static class EitrRadiationReceivePatch
    {
        private static bool Prefix(HitData hit) => !EitrRadiationFilter.IsRadiationHit(hit);
    }

    /// <summary>Built pieces, sender side: same scheme as <c>Character</c> (<c>InvokeRPC</c> to the piece's owner).</summary>
    [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage), new System.Type[] { typeof(HitData) })]
    internal static class EitrRadiationPieceSendPatch
    {
        private static bool Prefix(HitData hit) => !EitrRadiationFilter.IsRadiationHit(hit);
    }

    /// <summary>Built pieces, piece owner side: no wear, no number.</summary>
    [HarmonyPatch(typeof(WearNTear), "RPC_Damage", new System.Type[] { typeof(long), typeof(HitData) })]
    internal static class EitrRadiationPieceReceivePatch
    {
        private static bool Prefix(HitData hit) => !EitrRadiationFilter.IsRadiationHit(hit);
    }
}
