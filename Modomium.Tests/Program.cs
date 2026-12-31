namespace Modomium.Tests
{
    /// <summary>Runs each test set; exit code = number of failures (fails the build).</summary>
    internal static class Program
    {
        private static int Main() => StackGroupingTests.Run() + PickupFilterListTests.Run() + ServerWakeTests.Run()
            + ChangelogFormatterTests.Run() + ReleaseNotesTests.Run() + SlopeSlowdownTests.Run() + FollowSpacingTests.Run()
            + SleepQuorumTests.Run() + VrWindowMathTests.Run() + OpenXrTests.Run() + EffectKeyListTests.Run()
            + PasswordAttemptTests.Run() + VrAutoStartTests.Run() + AoMeasuresTests.Run() + PerfBenchTests.Run()
            + LangTableTests.Run() + NumberFormatTests.Run() + HardeningTests.Run() + ChestSafetyTests.Run()
            + ChestSearchTests.Run() + RequestLedgerTests.Run() + StashRulesTests.Run();
    }
}
