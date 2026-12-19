using HarmonyLib;

namespace Modomium.Features.MenuDoubleClick
{
    /// <summary>
    /// Double-click in the main menu lists. Rows are Buttons whose onClick calls the selection method
    /// (FejdStartup.OnSelectWorld(index) for worlds, ServerListGui.OnSelectedServer(joinData) for servers, all lists
    /// alike): a Postfix on these methods is enough to count clicks. On the second click on the same entry, it calls
    /// what the confirm button calls (OnWorldStart / OnJoinStart), only if that button is active (interactable, updated
    /// by the game as soon as something is selected). With a gamepad, the A button on a row also goes through onClick:
    /// left vanilla.
    /// </summary>
    internal static class MenuDoubleClickPatch
    {
        private static readonly DoubleClickTracker<int> s_worlds = new DoubleClickTracker<int>();
        private static readonly DoubleClickTracker<ServerJoinData> s_servers = new DoubleClickTracker<ServerJoinData>();

        private static bool IsActive()
        {
            return MenuDoubleClickConfig.Enabled.Value && !ZInput.IsGamepadActive();
        }

        [HarmonyPatch(typeof(FejdStartup), "OnSelectWorld", typeof(int))]
        private static class OnSelectWorldPatch
        {
            private static void Postfix(FejdStartup __instance, int index)
            {
                if (!IsActive() || !s_worlds.Click(index))
                    return;
                if (__instance.m_worldStart != null && __instance.m_worldStart.interactable)
                    __instance.OnWorldStart();
            }
        }

        [HarmonyPatch(typeof(ServerListGui), "OnSelectedServer", typeof(ServerJoinData))]
        private static class OnSelectedServerPatch
        {
            private static void Postfix(ServerListGui __instance, ServerJoinData selected)
            {
                if (!IsActive() || !s_servers.Click(selected))
                    return;
                if (__instance.m_joinGameButton != null && __instance.m_joinGameButton.interactable
                    && __instance.m_startup != null)
                    __instance.m_startup.OnJoinStart();
            }
        }
    }
}
