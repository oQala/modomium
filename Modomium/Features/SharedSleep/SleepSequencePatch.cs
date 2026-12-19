using HarmonyLib;

namespace Modomium.Features.SharedSleep
{
    /// <summary>
    /// Awake players do not fall asleep: the server sends <c>SleepStart</c> then <c>SleepStop</c> to everyone (routed RPCs
    /// of <c>Game</c>). <c>SleepStart</c> only does <c>Player.SetSleeping(true)</c> (fade, no more controls, dream):
    /// skipped for a player who is not really in bed, the night goes by before her eyes. <c>SleepStop</c> does
    /// <c>SetSleeping(false)</c> (no effect if she is not asleep: no good morning, Rested or statistic), then
    /// <c>AttachStop()</c>, which would get her up from a chair: neutralised during the call; the save and the building
    /// wear (<c>WearNTear.OnSleep</c>) that follow stay vanilla.
    /// </summary>
    internal static class SleepSequencePatch
    {
        private static bool s_keepSeated;

        [HarmonyPatch(typeof(Game), "SleepStart", new[] { typeof(long) })]
        private static class GameSleepStartPatch
        {
            private static bool Prefix()
            {
                Player player = Player.m_localPlayer;
                if (!SharedSleepConfig.Enabled.Value || player == null || SharedSleepPatch.InRealBed(player)) return true;
                Plugin.Log.LogInfo("SharedSleep: night going by fast, awake");
                return false;
            }
        }

        [HarmonyPatch(typeof(Game), "SleepStop", new[] { typeof(long) })]
        private static class GameSleepStopPatch
        {
            private static void Prefix()
            {
                Player player = Player.m_localPlayer;
                s_keepSeated = SharedSleepConfig.Enabled.Value && player != null && !player.IsSleeping();
            }

            private static void Finalizer() => s_keepSeated = false;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.AttachStop), new System.Type[0])]
        private static class PlayerAttachStopPatch
        {
            private static bool Prefix(Player __instance) => !(s_keepSeated && __instance == Player.m_localPlayer);
        }
    }
}
