using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.MissingPrefabs
{
    /// <summary>
    /// Green vines saved under the truncated name "VineGre" by a bug of <c>Vine.Grow</c> (docs/game-anchors.md,
    /// "Green vines"): gives their real prefab back to the saved ones and prevents new ones.
    /// </summary>
    internal static class GreenVine
    {
        private const string Name = "VineGreen";
        private const string BrokenName = "VineGre";

        private static readonly int s_hash = Name.GetStableHashCode();
        private static readonly int s_brokenHash = BrokenName.GetStableHashCode();

        /// <summary>
        /// Written to the world, hence only by the object's owner (the server, which would destroy it, takes it over as
        /// the game does). The other players receive the change like any other.
        /// </summary>
        public static bool TryRepair(ZDO zdo)
        {
            if (zdo.GetPrefab() != s_brokenHash || !ZNetScene.instance.HasPrefab(s_hash))
                return false;
            if (!zdo.IsOwner())
            {
                if (!ZNet.instance.IsServer())
                    return false;
                zdo.SetOwner(ZDOMan.GetSessionID());
            }
            zdo.SetPrefab(s_hash);
            Vector3 position = zdo.GetPosition();
            Plugin.Log.LogInfo($"MissingPrefabs: green vine repaired at {position}, id {zdo.m_uid}");
            return true;
        }

        /// <summary>The next vine is cloned from this object and saved under its name.</summary>
        public static void RestoreName(GameObject vinePrefab)
        {
            if (vinePrefab != null && Utils.GetPrefabName(vinePrefab) == BrokenName)
                vinePrefab.name = Name;
        }
    }

    /// <summary>Only called by the game on the owner's side.</summary>
    [HarmonyPatch(typeof(Vine), nameof(Vine.Grow), new[]
    {
        typeof(Vector3), typeof(Vector3), typeof(Vine.VineType), typeof(Vine.VineState), typeof(Vine.VineState)
    })]
    internal static class GreenVineGrowPatch
    {
        private static void Prefix(Vine __instance)
        {
            GreenVine.RestoreName(__instance.m_vinePrefab);
            ZNetView view = __instance.m_nview;
            if (view != null && view.IsValid())
                GreenVine.TryRepair(view.GetZDO());
        }
    }
}
