using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Anchors of the Nodecraft wake-up: <c>FejdStartup.JoinServer</c> (crossed by every join, postponed by
    /// <see cref="ServerWakeSession"/>), <c>ServerListGui.OnAddServer</c> / <c>OnRemoveServerConfirm</c> (favorite added
    /// from a link, link removed with the favorite), <c>ServerListGui.UpdateButtons</c> (every frame, list open:
    /// statuses read again), <c>ServerListElement.UpdateDisplayData</c> (status badge) and
    /// <c>MultiBackendMatchmaking.TryGetServerName</c> (Nodecraft name instead of the IP everywhere in the menus).
    /// </summary>
    internal static class ServerWakePatch
    {
        public static void Unload()
        {
            ServerWakeSession.Unload();
            ServerWakeBadges.Unload();
        }

        [HarmonyPatch(typeof(FejdStartup), "JoinServer", new System.Type[0])]
        private static class JoinServerPatch
        {
            private static bool Prefix(FejdStartup __instance) => ServerWakeSession.AllowJoin(__instance);
        }

        [HarmonyPatch(typeof(ServerListGui), "OnAddServer", new System.Type[0])]
        private static class AddServerPatch
        {
            private static bool Prefix(ServerListGui __instance) => ServerWakeAdd.TryHandle(__instance);
        }

        [HarmonyPatch(typeof(ServerListGui), "OnRemoveServerConfirm", new System.Type[0])]
        private static class RemoveServerPatch
        {
            private static void Prefix(ServerListGui __instance, out ServerJoinData __state)
            {
                int selected = __instance.GetSelectedServer();
                __state = selected >= 0 ? __instance.CurrentServerListFiltered[selected].m_joinData : ServerJoinData.None;
            }

            private static void Postfix(ServerListGui __instance, ServerJoinData __state) => ServerWakeAdd.OnRemoved(__instance, __state);
        }

        [HarmonyPatch(typeof(ServerListGui), "UpdateButtons", new System.Type[0])]
        private static class UpdateButtonsPatch
        {
            private static void Postfix(ServerListGui __instance) => ServerWakeBadges.Tick(__instance);
        }

        [HarmonyPatch(typeof(ServerListElement), "UpdateDisplayData",
            new[] { typeof(ServerListEntryData), typeof(bool), typeof(RectTransform), typeof(ConnectIcons) },
            new[] { ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Ref })]
        private static class UpdateDisplayDataPatch
        {
            private static void Postfix(ServerListElement __instance) => ServerWakeBadges.Decorate(__instance);
        }

        /// <summary>
        /// Three-argument overload, called by all the others (<c>GetServerName</c>, list, search, saving the favorites):
        /// a linked favorite carries the Nodecraft name, even with the server hibernating (no answer to the vanilla ping).
        /// </summary>
        [HarmonyPatch(typeof(MultiBackendMatchmaking), "TryGetServerName",
            new[] { typeof(ServerJoinData), typeof(ServerNameAtTimePoint), typeof(ServerNameSource) },
            new[] { ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
        private static class ServerNamePatch
        {
            private static void Postfix(ServerJoinData server, ref ServerNameAtTimePoint serverNameAtTimePoint,
                ref ServerNameSource source, ref bool __result)
            {
                if (!ServerWakeConfig.Enabled.Value)
                    return;
                ServerLink link = ServerLinkStore.Get(server);
                if (link == null || link.Name.Length == 0)
                    return;
                serverNameAtTimePoint = new ServerNameAtTimePoint(link.Name, System.DateTime.UtcNow);
                source = ServerNameSource.ManuallySet;
                __result = true;
            }
        }
    }
}
