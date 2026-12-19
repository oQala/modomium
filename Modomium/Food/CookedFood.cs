using System.Collections.Generic;

namespace Modomium.Food
{
    /// <summary>
    /// Links a raw dish to its cooked version through the conversions of cooking stations (fire, oven…:
    /// CookingStation.m_conversion), to rate a raw dish at the value of its result. Table built on demand from the
    /// scene's prefabs, and built again for each new world.
    /// </summary>
    internal static class CookedFood
    {
        private static readonly Dictionary<string, ItemDrop.ItemData.SharedData> s_cookedByRawName = new();
        private static ZNetScene s_builtFor;

        /// <summary>The cooked version if the item is a cooking ingredient, otherwise the item itself.</summary>
        public static ItemDrop.ItemData.SharedData Resolve(ItemDrop.ItemData.SharedData shared)
        {
            if (shared == null)
                return null;
            EnsureBuilt();
            return s_cookedByRawName.TryGetValue(shared.m_name, out var cooked) ? cooked : shared;
        }

        private static void EnsureBuilt()
        {
            var scene = ZNetScene.instance;
            if (scene == null || scene == s_builtFor)
                return;

            s_cookedByRawName.Clear();
            foreach (var prefab in scene.m_prefabs)
            {
                var station = prefab ? prefab.GetComponent<CookingStation>() : null;
                if (station == null)
                    continue;
                foreach (var conversion in station.m_conversion)
                {
                    if (conversion.m_from && conversion.m_to)
                        s_cookedByRawName[conversion.m_from.m_itemData.m_shared.m_name] = conversion.m_to.m_itemData.m_shared;
                }
            }
            s_builtFor = scene;
            Plugin.Log.LogDebug($"Raw→cooked conversions: {s_cookedByRawName.Count}");
        }
    }
}
