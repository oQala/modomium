using Modomium.Features.VrWindow;
using Modomium.Perf;
using UnityEngine;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Console command <c>modomium_bench</c>: bench measuring what keeps the main thread busy in flat-screen mode, in one
    /// unattended run (take position, type the command, close the console, stop moving). Run again during a run, it
    /// cancels it cleanly. Refused outside a game session, with a dead character, an active VrWindow session, or with
    /// vsync or a frame rate limit (they would skew everything). Nothing is installed while the bench is not running: no
    /// patch, probe or component. Report: <c>BepInEx/perf-bench/</c>. Developer tool: English only, never translated.
    /// </summary>
    internal static class PerfBenchCommand
    {
        private const string Command = "modomium_bench";

        private static GameObject s_host;
        private static BenchRunner s_runner;

        public static void Install(GameObject host)
        {
            s_host = host;
            _ = new Terminal.ConsoleCommand(Command,
                "Modomium: flat-screen performance bench (about 3 min, stay still); run again to cancel",
                new Terminal.ConsoleEvent(Run));
        }

        public static void Unload()
        {
            Terminal.commands.Remove(Command);
            s_runner?.Unload();
            s_runner = null;
            LoopProbes.Strip();
        }

        private static void Run(Terminal.ConsoleEventArgs args)
        {
            if (s_runner != null)
            {
                s_runner.Cancel();
                return;
            }
            string refusal = Refusal();
            if (refusal != null)
            {
                args.Context?.AddString("Modomium: bench refused: " + refusal);
                Plugin.Log.LogInfo("PerfBench: refused: " + refusal);
                return;
            }
            s_runner = s_host.AddComponent<BenchRunner>();
            s_runner.Begin();
            args.Context?.AddString("Modomium: bench ready, close the console (F5) and stop moving; run the command again to cancel");
        }

        private static string Refusal()
        {
            if (s_host == null) return "no host object";
            var player = Player.m_localPlayer;
            if (player == null || ZNet.instance == null) return "run it in a game session";
            if (player.IsDead()) return "character dead";
            if (VrWindowMode.SessionActive) return "VrWindow session active (stop it first)";
            var pacing = PacingSnapshot.Read();
            if (pacing.Limited)
                return $"vsync or frame rate limit in effect (vSyncCount {pacing.VSync}, targetFrameRate {pacing.Target}): "
                    + "in Graphics, set VSync off and the frame rate limit to unlimited";
            return null;
        }

        public static void Finished(BenchRunner runner)
        {
            if (s_runner == runner) s_runner = null;
        }

        /// <summary>Message on screen (centred, or discreet at the top left) and in the log.</summary>
        public static void Say(string text, bool center)
        {
            Plugin.Log.LogInfo("PerfBench: " + text);
            var hud = MessageHud.instance;
            if (hud != null) hud.ShowMessage(center ? MessageHud.MessageType.Center : MessageHud.MessageType.TopLeft, text);
        }
    }
}
