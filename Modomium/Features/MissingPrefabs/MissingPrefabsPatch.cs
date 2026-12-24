using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.MissingPrefabs
{
    /// <summary>
    /// Objects of the world whose prefab does not exist in the game: green vines saved as "VineGre" by a game bug
    /// (docs/game-anchors.md, "Green vines"), leftovers of removed mods, etc. A client retries to create them every frame
    /// and the game logs a warning each time, which costs a large share of the frame. Same result as the game (null),
    /// each object being reported only once. Green vines are repaired instead (<see cref="GreenVine"/>).
    /// </summary>
    [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.CreateObject), new[] { typeof(ZDO) })]
    internal static class MissingPrefabsPatch
    {
        /// <summary>Bounds the log and the memory: the world comes from the server.</summary>
        private const int MaxReported = 200;

        private static readonly HashSet<ZDOID> s_reported = new HashSet<ZDOID>();

        private static bool Prefix(ZNetScene __instance, ZDO zdo, ref GameObject __result)
        {
            int prefab = zdo.GetPrefab();
            if (prefab == 0 || __instance.HasPrefab(prefab) || GreenVine.TryRepair(zdo))
                return true;
            __result = null;
            if (s_reported.Count < MaxReported && s_reported.Add(zdo.m_uid))
                Report(zdo, prefab);
            return false;
        }

        private static void Report(ZDO zdo, int prefab)
        {
            Vector3 position = zdo.GetPosition();
            Plugin.Log.LogWarning(string.Format(CultureInfo.InvariantCulture,
                "MissingPrefabs: unknown object {0} at ({1:F1}, {2:F1}, {3:F1}), id {4}, type {5}, creator {6} \"{7}\"{8}",
                prefab, position.x, position.y, position.z, zdo.m_uid, zdo.Type, zdo.GetLong(ZDOVars.s_creator),
                zdo.GetString(ZDOVars.s_creatorName),
                s_reported.Count == MaxReported ? "; further ones are not reported" : ""));
        }
    }
}
