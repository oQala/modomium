using HarmonyLib;

namespace Modomium.Features.PortalRange
{
    /// <summary>
    /// Activation range set on each portal when it wakes up (<c>TeleportWorld.m_activationRange</c>, read by
    /// <c>UpdatePortal</c> every 0.5 s). A settings change is applied to the portals in the scene; the vanilla value,
    /// remembered from the first portal met, is put back on unload.
    /// </summary>
    [HarmonyPatch(typeof(TeleportWorld), "Awake", new System.Type[0])]
    internal static class PortalRangePatch
    {
        private static float? s_vanillaRange;

        private static void Postfix(TeleportWorld __instance) => Apply(__instance);

        /// <summary>Hot reload: portals already in the scene, and settings changes.</summary>
        internal static void Install()
        {
            PortalRangeConfig.Enabled.SettingChanged += (_, __) => ApplyAll();
            PortalRangeConfig.ActivationRange.SettingChanged += (_, __) => ApplyAll();
            ApplyAll();
        }

        internal static void Unload()
        {
            if (s_vanillaRange == null)
                return;
            foreach (TeleportWorld portal in LivePortals())
                portal.m_activationRange = s_vanillaRange.Value;
        }

        private static void ApplyAll()
        {
            foreach (TeleportWorld portal in LivePortals())
                Apply(portal);
        }

        private static TeleportWorld[] LivePortals()
            => UnityEngine.Object.FindObjectsByType<TeleportWorld>(UnityEngine.FindObjectsSortMode.None);

        private static void Apply(TeleportWorld portal)
        {
            if (s_vanillaRange == null)
                s_vanillaRange = portal.m_activationRange;
            portal.m_activationRange = PortalRangeConfig.Enabled.Value ? PortalRangeConfig.ActivationRange.Value : s_vanillaRange.Value;
        }
    }
}
