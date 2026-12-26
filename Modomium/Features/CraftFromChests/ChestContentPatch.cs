using HarmonyLib;
using Modomium.Features.CraftFromChests.Audit;
using Modomium.Features.QuickStash;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Opening a chest on stale content: once open, the game no longer reloads it (<c>Container.Load</c>), so the first
    /// change made in its window would save the old content over the other player's. The window calls <c>SetInUse</c> as
    /// soon as ownership arrives (every frame while open: only the first call matters).
    /// </summary>
    [HarmonyPatch(typeof(Container), "SetInUse", new System.Type[] { typeof(bool) })]
    internal static class ChestOpenRefreshPatch
    {
        private static void Prefix(Container __instance, bool inUse)
        {
            if (!inUse || __instance.m_inUse || !__instance.IsOwner()) return;
            if (!CraftFromChestsConfig.Enabled.Value && !QuickStashConfig.Enabled.Value) return;
            ChestContent.Refresh(__instance, ChestAudit.OpenReason);
        }
    }

    /// <summary>
    /// Every change of a chest's content (written here or loaded), as told by its inventory. Prefix: the change is already
    /// made, and an exception while saving must not hide it.
    /// </summary>
    [HarmonyPatch(typeof(Container), "OnContainerChanged", new System.Type[0])]
    internal static class ChestContentChangedPatch
    {
        private static void Prefix() => NearbyChests.OnContentChanged();
    }

    /// <summary>Content just loaded, by the game or by us.</summary>
    [HarmonyPatch(typeof(Container), "CheckForChanges", new System.Type[0])]
    internal static class ChestCheckedPatch
    {
        private static void Postfix(Container __instance) => ChestContent.OnChecked(__instance);
    }
}
