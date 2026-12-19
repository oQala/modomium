using System;
using Modomium.Features.SharedSleep;

namespace Modomium.Tests
{
    /// <summary>Threshold of <see cref="SleepQuorum"/>: half rounded up, at least one sleeper.</summary>
    internal static class SleepQuorumTests
    {
        private static int s_failures;

        public static int Run()
        {
            Check("needed out of 1", 1, SleepQuorum.Required(1));
            Check("needed out of 2", 1, SleepQuorum.Required(2));
            Check("needed out of 3", 2, SleepQuorum.Required(3));
            Check("needed out of 4", 2, SleepQuorum.Required(4));
            Check("needed out of 5", 3, SleepQuorum.Required(5));
            Check("needed out of 10", 5, SleepQuorum.Required(10));
            Check("needed with nobody", 1, SleepQuorum.Required(0));
            Check("1 out of 2", true, SleepQuorum.IsReached(1, 2));
            Check("1 out of 3", false, SleepQuorum.IsReached(1, 3));
            Check("2 out of 3", true, SleepQuorum.IsReached(2, 3));
            Check("2 out of 4", true, SleepQuorum.IsReached(2, 4));
            Check("2 out of 5", false, SleepQuorum.IsReached(2, 5));
            Check("nobody in bed", false, SleepQuorum.IsReached(0, 2));
            Check("alone and in bed", true, SleepQuorum.IsReached(1, 1));
            Check("empty list", false, SleepQuorum.IsReached(0, 0));
            Console.WriteLine(s_failures == 0 ? "SleepQuorum: all tests pass" : $"SleepQuorum: {s_failures} failure(s)");
            return s_failures;
        }

        private static void Check<T>(string name, T expected, T actual)
        {
            if (Equals(expected, actual))
                return;
            s_failures++;
            Console.WriteLine($"FAILED {name}: expected {expected}, got {actual}");
        }
    }
}
