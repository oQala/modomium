using System;
using Modomium.Features.PasswordReveal;
using static Modomium.Features.PasswordReveal.PasswordAttempt;

namespace Modomium.Tests
{
    /// <summary><see cref="PasswordAttempt"/>: remembered when accepted, forgotten when refused if it is the one refused.</summary>
    internal static class PasswordAttemptTests
    {
        private static int s_failures;

        public static int Run()
        {
            var attempt = new PasswordAttempt();
            Check("checked: nothing on submission", Outcome.None, attempt.Submit("srv", "good", true));
            Check("accepted: stored", Outcome.Store, attempt.Accepted(out string stored));
            Check("accepted: password", "good", stored);
            Check("accepted: attempt closed", null, attempt.Server);

            Check("unchecked: forgotten on submission", Outcome.Forget, attempt.Submit("srv", "x", false));
            Check("unchecked then accepted: nothing", Outcome.None, attempt.Accepted(out stored));

            attempt.Submit("srv", "wrong", true);
            Check("refused = stored: forgotten", Outcome.Forget, attempt.Refused("wrong"));
            attempt.Submit("srv", "wrong", true);
            Check("refused ≠ stored: kept", Outcome.None, attempt.Refused("good"));
            attempt.Submit("srv", "wrong", true);
            Check("refused, nothing stored", Outcome.None, attempt.Refused(null));
            Check("refusal without attempt", Outcome.None, attempt.Refused("wrong"));
            Check("acceptance without attempt", Outcome.None, attempt.Accepted(out _));
            Console.WriteLine(s_failures == 0 ? "PasswordAttempt: all tests pass" : $"PasswordAttempt: {s_failures} failure(s)");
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
