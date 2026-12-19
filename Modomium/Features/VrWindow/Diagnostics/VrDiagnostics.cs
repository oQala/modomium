using System.Collections.Generic;
using System.Linq;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Diagnostic tools of the window mode that need no headset: PNG dump (<see cref="VrDump"/>) requested by the
    /// <c>DumpKey</c> key, the <c>DumpAfterSeconds</c> option or the console command <c>modomium_vrdump</c>; image
    /// effects cut in the eyes by the command <c>modomium_vrfx [key]</c> (option <c>EyeEffectsOff</c>), four of them
    /// also on the numeric keypad (<see cref="EyeTests"/>). Without a session rendering the eyes (no headset, SteamVR
    /// off), diagnostic eyes are rendered at the recenter point for <see cref="WarmFrames"/> frames (TAA and occlusion
    /// histories filled) before the dump.
    /// </summary>
    internal static class VrDiagnostics
    {
        private const string DumpCommand = "modomium_vrdump", FxCommand = "modomium_vrfx";
        private const int WarmFrames = 30;
        private static readonly Vec3[] s_centre = { new Vec3(-0.032, 0, 0), new Vec3(0.032, 0, 0) };

        private static int s_framesLeft = -1;
        private static WorldEyes s_dry;

        public static void Install()
        {
            _ = new Terminal.ConsoleCommand(DumpCommand,
                "Modomium VrWindow: dumps the images of the eyes, the HUD and the game as PNG (BepInEx/vrwindow-dumps)",
                new Terminal.ConsoleEvent(args => Request(args.Context)));
            _ = new Terminal.ConsoleCommand(FxCommand,
                "[key|none] Modomium VrWindow: turns an image effect off or on again in the eyes; without argument, the list",
                new Terminal.ConsoleEvent(ToggleEffect));
        }

        /// <summary>F5 console (off by default in each Proton prefix, as without <c>-console</c>), useful for the commands
        /// above: turned on with <c>-modomium-vrwindow</c> or at the first session, never without a headset.</summary>
        public static void EnableConsole() => Console.SetConsoleEnabledForThisSession();

        public static void Request(Terminal context = null)
        {
            s_framesLeft = 0;
            Say(context, "VrWindow: dump requested");
        }

        /// <summary>Every frame, after the session's eyes are rendered (or without a session), before the game renders.</summary>
        public static void Tick(OpenXrWindowSession session)
        {
            if (s_framesLeft < 0)
                return;
            var eyes = session?.Eyes;
            if (eyes?.Rig == null || eyes.Source == null)
                eyes = DryEyes();
            if (eyes == null)
                return;
            if (s_framesLeft-- > 0)
                return;
            s_framesLeft = -1;
            try
            {
                string dir = VrDump.Write(eyes, eyes == s_dry ? null : session);
                Say(null, $"VrWindow: dump written to {dir}");
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"VrWindow: dump failed: {e}");
            }
            DestroyDry();
        }

        private static WorldEyes DryEyes()
        {
            if (s_dry == null)
            {
                s_dry = new WorldEyes(null);
                s_framesLeft = WarmFrames;
            }
            if (!s_dry.Render(s_centre))
            {
                Plugin.Log.LogWarning("VrWindow: dump impossible, no camera");
                s_framesLeft = -1;
                DestroyDry();
                return null;
            }
            return s_dry;
        }

        private static void DestroyDry()
        {
            s_dry?.Destroy();
            s_dry = null;
        }

        private static void ToggleEffect(Terminal.ConsoleEventArgs args)
        {
            if (args.Length > 1)
            {
                if (args[1] == "none") VrWindowConfig.EyeEffectsOff.Value = "";
                else WorldEyes.ToggleEffect(args[1]);
            }
            var off = new List<string>(WorldEyes.EffectsOff());
            var keys = VrWindowMode.EffectKeys().ToList();
            string known = keys.Count == 0 ? "(no eye rendered yet)" : string.Join(", ", keys);
            Say(args.Context, $"VrWindow: off in the eyes: {(off.Count == 0 ? "none" : string.Join(", ", off))}; "
                + $"effects present: {known}");
        }

        private static void Say(Terminal context, string message)
        {
            context?.AddString(message);
            Plugin.Log.LogInfo(message);
        }

        public static void Unload()
        {
            Terminal.commands.Remove(DumpCommand);
            Terminal.commands.Remove(FxCommand);
            s_framesLeft = -1;
            DestroyDry();
        }
    }
}
