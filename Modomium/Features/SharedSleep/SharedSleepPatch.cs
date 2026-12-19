using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.SharedSleep
{
    /// <summary>
    /// Night skipped when half the group is in bed, with no mod on the server: the vanilla server
    /// (<c>Game.UpdateSleeping</c>, every 2 s) only skips the night if the <c>inBed</c> flag of every character ZDO is
    /// true. When the threshold is reached (<see cref="SleepRoster"/>, <see cref="SleepQuorum"/>), each awake player with
    /// the mod sets that flag on her own character (fake "in bed"); she does not fall asleep and watches the night go by
    /// fast (<see cref="SleepSequencePatch"/>). Locally, the fake flag is hidden from <c>Player.InBed()</c>, whose only
    /// readers (camera, crouch) target the local player.
    /// </summary>
    internal static class SharedSleepPatch
    {
        private const float TickSeconds = 0.5f;

        private static float s_nextTick;
        private static float s_nextSend;
        private static bool s_sentInBed;
        private static bool s_fake;
        private static bool s_attachedToBed;
        private static ZNet s_session;

        public static void Install()
        {
            SleepRoster.Install();
            Player player = Player.m_localPlayer;
            // Hot reload while in bed: the old version removed its fake flag, the one left is the real one.
            s_attachedToBed = player != null && player.m_attached && player.InBed();
        }

        public static void Unload()
        {
            ClearFake(Player.m_localPlayer);
            SleepRoster.Unload();
            SleepNotice.Reset();
            s_session = null;
        }

        /// <summary>Really in bed: attached by a bed (<c>Bed.Interact</c> → <c>AttachStart(isBed: true)</c>).</summary>
        public static bool InRealBed(Player player) => s_attachedToBed && player.m_attached;

        private static void Tick(Player player)
        {
            float now = Time.realtimeSinceStartup;
            if (now < s_nextTick) return;
            s_nextTick = now + TickSeconds;
            if (!SharedSleepConfig.Enabled.Value)
            {
                ClearFake(player);
                return;
            }
            StartSessionIfNew();
            bool alive = !player.IsDead();
            bool inBed = alive && InRealBed(player);
            bool night = EnvMan.IsAfternoon() || EnvMan.IsNight();
            SendState(inBed, night, now);
            SleepRoster.Tally tally = SleepRoster.Count(inBed);
            if (night && alive && !inBed && SleepQuorum.IsReached(tally.Sleepers, tally.Total)) SetFake(player);
            else ClearFake(player);
            SleepNotice.Update(night, tally);
        }

        /// <summary>New connection (ZNet recreated): the states received and the fake flag of the previous one no longer count.</summary>
        private static void StartSessionIfNew()
        {
            if (s_session == ZNet.instance) return;
            s_session = ZNet.instance;
            SleepRoster.Clear();
            SleepNotice.Reset();
            s_fake = false;
            s_nextSend = 0f;
        }

        /// <summary>On a state change, and at night every <see cref="SleepRoster.RefreshSeconds"/> (players joining, packets lost).</summary>
        private static void SendState(bool inBed, bool night, float now)
        {
            if (inBed == s_sentInBed && !(night && now >= s_nextSend)) return;
            s_sentInBed = inBed;
            s_nextSend = now + SleepRoster.RefreshSeconds;
            SleepRoster.Send(inBed);
        }

        private static ZDO OwnZdo(Player player)
        {
            ZNetView view = player != null ? player.m_nview : null;
            return view != null && view.IsValid() && view.IsOwner() ? view.GetZDO() : null;
        }

        /// <summary>Set again at each tick: <c>AttachStart</c> of a chair or <c>AttachStop</c> set it back to false.</summary>
        private static void SetFake(Player player)
        {
            ZDO zdo = OwnZdo(player);
            if (zdo == null) return;
            if (!zdo.GetBool(ZDOVars.s_inBed)) zdo.Set(ZDOVars.s_inBed, true);
            if (!s_fake) Plugin.Log.LogInfo("SharedSleep: threshold reached, character marked in bed for the server");
            s_fake = true;
        }

        private static void ClearFake(Player player)
        {
            if (!s_fake) return;
            s_fake = false;
            ZDO zdo = OwnZdo(player);
            if (zdo != null && !InRealBed(player)) zdo.Set(ZDOVars.s_inBed, false);
            Plugin.Log.LogInfo("SharedSleep: in-bed mark removed");
        }

        [HarmonyPatch(typeof(Player), "Update", new System.Type[0])]
        private static class PlayerUpdatePatch
        {
            private static void Postfix(Player __instance)
            {
                if (__instance == Player.m_localPlayer) Tick(__instance);
            }
        }

        /// <summary>Removed at once on death: the dead character's ZDO stays until respawn.</summary>
        [HarmonyPatch(typeof(Player), nameof(Player.OnDeath), new System.Type[0])]
        private static class PlayerOnDeathPatch
        {
            private static void Prefix(Player __instance)
            {
                if (__instance == Player.m_localPlayer) ClearFake(__instance);
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.AttachStart), new[]
        {
            typeof(Transform), typeof(GameObject), typeof(bool), typeof(bool), typeof(bool), typeof(string),
            typeof(Vector3), typeof(Transform),
        })]
        private static class PlayerAttachStartPatch
        {
            private static void Prefix(Player __instance, out bool __state) => __state = __instance.m_attached;

            private static void Postfix(Player __instance, bool isBed, bool __state)
            {
                if (!__state && __instance.m_attached && __instance == Player.m_localPlayer) s_attachedToBed = isBed;
            }
        }

        /// <summary>The fake flag changes nothing locally: camera and crouch see the player standing.</summary>
        [HarmonyPatch(typeof(Player), nameof(Player.InBed), new System.Type[0])]
        private static class PlayerInBedPatch
        {
            private static void Postfix(Player __instance, ref bool __result)
            {
                if (__result && s_fake && __instance == Player.m_localPlayer && !InRealBed(__instance)) __result = false;
            }
        }
    }
}
