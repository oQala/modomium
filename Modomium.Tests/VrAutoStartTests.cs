using System;
using Modomium.Features.VrWindow;
using static Modomium.Features.VrWindow.VrAutoStart;

namespace Modomium.Tests
{
    /// <summary><see cref="VrAutoStart"/>: session following the headset, F8 override until the state changes, block after a failure.</summary>
    internal static class VrAutoStartTests
    {
        private static int s_failures;

        public static int Run()
        {
            Follows();
            Manual();
            Failures();
            Stall();
            Console.WriteLine(s_failures == 0 ? "VrAutoStart: all tests pass" : $"VrAutoStart: {s_failures} failure(s)");
            return s_failures;
        }

        private static void Follows()
        {
            var auto = new VrAutoStart();
            Check("unknown: nothing", false, auto.Wanted(true));
            Check("present: change", true, auto.SetHeadset(Headset.Present));
            Check("present: run", true, auto.Wanted(true));
            Check("present without AutoStart: nothing", false, auto.Wanted(false));
            Check("present again: no change", false, auto.SetHeadset(Headset.Present));
            auto.SetHeadset(Headset.Absent);
            Check("absent: stop", false, auto.Wanted(true));
        }

        private static void Manual()
        {
            var auto = new VrAutoStart();
            auto.SetHeadset(Headset.Present);
            auto.Toggle(running: true);
            Check("F8 while running: forced stop", false, auto.Wanted(true));
            auto.SetHeadset(Headset.Present);
            Check("override held without a change", false, auto.Wanted(true));
            auto.SetHeadset(Headset.Absent);
            auto.SetHeadset(Headset.Present);
            Check("override lifted on change", true, auto.Wanted(true));

            auto.SetHeadset(Headset.Absent);
            auto.Toggle(running: false);
            Check("F8 with headset absent: forced run", true, auto.Wanted(true));
            auto.SetHeadset(Headset.Present);
            Check("absent → present: follows the headset", true, auto.Wanted(true));

            var manual = new VrAutoStart();
            manual.Toggle(running: false);
            Check("without AutoStart: F8 starts", true, manual.Wanted(false));
            manual.Toggle(running: true);
            Check("without AutoStart: F8 stops", false, manual.Wanted(false));
        }

        private static void Failures()
        {
            var auto = new VrAutoStart();
            auto.SetHeadset(Headset.Present);
            auto.Failed();
            Check("failure: no restart", false, auto.Wanted(true));
            auto.SetHeadset(Headset.Present);
            Check("failure: still present, no restart", false, auto.Wanted(true));
            auto.Toggle(running: false);
            Check("failure then F8: forced restart", true, auto.Wanted(true));
            auto.Failed();
            Check("forced run failed: lifted", false, auto.Wanted(true));
            auto.SetHeadset(Headset.Absent);
            auto.SetHeadset(Headset.Present);
            Check("failure then absent → present: restart", true, auto.Wanted(true));
        }

        private static void Stall()
        {
            var auto = new VrAutoStart();
            auto.Started(100f);
            Check("start: not lost", false, auto.Stalled(false, 100f));
            Check("no image for 14 s: not lost", false, auto.Stalled(false, 114f));
            Check("no image for 15 s: lost", true, auto.Stalled(false, 115f));
            auto.Started(200f);
            auto.Stalled(true, 210f);
            Check("image at 210, nothing for 14 s", false, auto.Stalled(false, 224f));
            Check("image at 210, nothing for 15 s", true, auto.Stalled(false, 225f));
        }

        private static void Check<T>(string name, T expected, T actual)
        {
            if (Equals(expected, actual))
                return;
            s_failures++;
            Console.WriteLine($"FAIL {name}: expected {expected}, got {actual}");
        }
    }
}
