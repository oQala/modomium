using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.MapExplore
{
    /// <summary>
    /// Map discovery radius multiplied. <c>Minimap.Explore(Vector3, float)</c> has a single caller,
    /// <c>UpdateExplore</c>, which passes it <c>m_exploreRadius</c>: the argument is multiplied on entry.
    /// </summary>
    [HarmonyPatch(typeof(Minimap), nameof(Minimap.Explore), new System.Type[] { typeof(Vector3), typeof(float) })]
    internal static class MapExplorePatch
    {
        private static void Prefix(ref float radius)
        {
            if (!MapExploreConfig.Enabled.Value)
                return;
            float factor = Ship.GetLocalShip() != null ? MapExploreConfig.BoatFactor.Value : MapExploreConfig.LandFactor.Value;
            radius *= factor;
        }
    }
}
