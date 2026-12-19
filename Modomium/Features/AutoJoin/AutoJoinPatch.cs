using HarmonyLib;
using Modomium.Features.PasswordReveal;

namespace Modomium.Features.AutoJoin
{
    /// <summary>
    /// Joins automatically on launch (development tool). Once FejdStartup.Start has run (characters loaded, GUI ready),
    /// it takes the native path of "+connect": ProceedJoinRequest(joinData) (checks the multiplayer privilege, stops the
    /// intro cinematic, queues the server and opens the character selection) then OnCharacterStart() (what the Start
    /// button does: SelectCharacter + JoinServer). m_instantStart removes the 1.5 s fade before loading. One try per
    /// launch: after a disconnection, the menu is vanilla again. If the server asks for a password, the one remembered
    /// by PasswordReveal is submitted on its own (Postfix after PasswordReveal's, which fills in the field); otherwise
    /// it is typed by hand.
    /// </summary>
    internal static class AutoJoinPatch
    {
        /// <summary>"One try" guard in the AppDomain: a static would be reset by a hot reload.</summary>
        private const string AttemptedKey = "Modomium.AutoJoin.Attempted";
        private static bool s_passwordPending;

        [HarmonyPatch(typeof(FejdStartup), "Start", new System.Type[0])]
        private static class StartPatch
        {
            private static void Postfix(FejdStartup __instance)
            {
                System.AppDomain domain = System.AppDomain.CurrentDomain;
                if (domain.GetData(AttemptedKey) != null)
                {
                    s_passwordPending = false;
                    return;
                }
                domain.SetData(AttemptedKey, true);
                if (AutoJoinConfig.IsRequested())
                    TryJoin(__instance);
            }
        }

        private static void TryJoin(FejdStartup startup)
        {
            int profile = AutoJoinTargets.FindProfile(startup.m_profiles, AutoJoinConfig.Character.Value, startup.m_profileIndex);
            if (profile < 0)
            {
                Plugin.Log.LogInfo($"AutoJoin: character \"{AutoJoinConfig.Character.Value}\" not found, giving up");
                return;
            }
            ServerJoinData server = AutoJoinTargets.FindServer(AutoJoinConfig.Server.Value);
            if (!server.IsValid)
            {
                Plugin.Log.LogInfo($"AutoJoin: unknown server \"{AutoJoinConfig.Server.Value}\" (no recent server?), giving up");
                return;
            }
            Join(startup, profile, server, "AutoJoin");
        }

        /// <summary>
        /// Joins the server without a fade with the character of index <paramref name="profile"/>, remembered password
        /// submitted automatically. Shared with the "Continue" button (ContinueButton). False if the game refuses the
        /// request.
        /// </summary>
        internal static bool Join(FejdStartup startup, int profile, ServerJoinData server, string logPrefix)
        {
            Plugin.Log.LogInfo($"{logPrefix}: character {startup.m_profiles[profile].GetName()} "
                + $"({startup.m_profiles[profile].GetFilename()}), server {MultiBackendMatchmaking.GetServerName(server)} ({server})");

            startup.m_profileIndex = profile;
            startup.m_instantStart = true;
            startup.ProceedJoinRequest(server);
            if (!startup.m_queuedJoinServer.IsValid)
            {
                Plugin.Log.LogInfo($"{logPrefix}: join request refused by the game (multiplayer privilege?)");
                return false;
            }
            s_passwordPending = true;
            startup.OnCharacterStart();
            Plugin.Log.LogInfo($"{logPrefix}: connection started");
            return true;
        }

        [HarmonyPatch(typeof(ZNet), "RPC_ClientHandshake", typeof(ZRpc), typeof(bool), typeof(string))]
        [HarmonyPriority(Priority.Low)]
        private static class ClientHandshakePatch
        {
            private static void Postfix(ZNet __instance, bool needPassword)
            {
                if (!s_passwordPending)
                    return;
                s_passwordPending = false;
                if (!needPassword || __instance.m_passwordDialog == null || !__instance.m_passwordDialog.gameObject.activeSelf)
                    return;
                string password = PasswordStore.Get(ZNet.GetServerString(true));
                if (password == null)
                {
                    Plugin.Log.LogInfo("AutoJoin: no password remembered for this server, typed by hand");
                    return;
                }
                Plugin.Log.LogInfo("AutoJoin: remembered password submitted");
                __instance.OnPasswordEntered(password);
            }
        }
    }
}
