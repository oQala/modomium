using System;
using Modomium.Features.CraftFromChests;
using Modomium.Features.QuickStash;

namespace Modomium.Tests
{
    /// <summary>Waiting stash: what to do on each frame, which message at the end (<see cref="StashRules"/>), and the player's own action on the item (<see cref="StackWatch"/>).</summary>
    internal static class StashRulesTests
    {
        private static int s_failures;

        public static int Run()
        {
            RunSteps();
            RunMessages();
            RunWatch();
            Console.WriteLine(s_failures == 0 ? "StashRules: all tests pass" : $"StashRules: failures: {s_failures}");
            return s_failures;
        }

        private static void Check(string name, bool ok)
        {
            if (ok) return;
            Console.WriteLine($"FAIL {name}");
            s_failures++;
        }

        private static void RunSteps()
        {
            Check("step: silence", StashRules.Next(false, ChestUse.Usable, false, 14.9f) == StashStep.Wait);
            Check("step: too long", StashRules.Next(false, ChestUse.Usable, false, StashRules.MaxWait) == StashStep.GiveUp);
            Check("step: refused", StashRules.Next(false, ChestUse.Usable, true, 1f) == StashStep.Leave);
            Check("step: ours", StashRules.Next(true, ChestUse.Usable, false, 1f) == StashStep.Store);
            Check("step: ours after a refusal", StashRules.Next(true, ChestUse.Usable, true, 1f) == StashStep.Store);
            Check("step: ours at the last moment", StashRules.Next(true, ChestUse.Usable, false, 20f) == StashStep.Store);
            foreach (ChestUse use in Enum.GetValues(typeof(ChestUse)))
            {
                if (use == ChestUse.Usable) continue;
                Check($"step: {use}, never written to", StashRules.Next(true, use, false, 1f) == StashStep.Leave);
                Check($"step: {use}, not waited for", StashRules.Next(false, use, false, 1f) == StashStep.Leave);
            }
        }

        private static void RunMessages()
        {
            foreach (ChestUse use in Enum.GetValues(typeof(ChestUse)))
            {
                bool someone = use == ChestUse.InUse;
                Check($"message: {use}", StashRules.WhenLeft(use, false) == (someone ? StashMessage.InUse : StashMessage.Cancelled));
                // Walked away from a chest that had refused: the refusal is not why it ends
                bool refusal = someone || use == ChestUse.Usable;
                Check($"message: {use}, refused", StashRules.WhenLeft(use, true) == (refusal ? StashMessage.InUse : StashMessage.Cancelled));
            }
            Check("message: only one", StashRules.Max(StashMessage.Cancelled, StashMessage.InUse) == StashMessage.InUse
                && StashRules.Max(StashMessage.Full, StashMessage.None) == StashMessage.Full);
        }

        private static void RunWatch()
        {
            var watch = new StackWatch(20, worn: false);
            Check("watch: untouched", watch.Touched(20, false, false) == null);
            Check("watch: grows", watch.Touched(25, false, false) == null);
            Check("watch: used after growing", watch.Touched(24, false, false) != null);

            watch = new StackWatch(20, worn: false);
            watch.Stored(12);
            Check("watch: our own partial stash", watch.Touched(12, false, false) == null);
            Check("watch: used after it", watch.Touched(11, false, false) != null);

            Check("watch: taken in hand", new StackWatch(20, false).Touched(20, false, true) != null);
            Check("watch: equipped meanwhile", new StackWatch(1, false).Touched(1, true, false) != null);

            watch = new StackWatch(1, worn: true);
            Check("watch: equipped from the start", watch.Touched(1, true, false) == null);
            Check("watch: taken off", watch.Touched(1, false, false) == null);
            Check("watch: put on again", watch.Touched(1, true, false) != null);
        }
    }
}
