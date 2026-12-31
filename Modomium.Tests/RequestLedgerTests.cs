using System;
using Modomium.Features.CraftFromChests;

namespace Modomium.Tests
{
    /// <summary>Whose answer it is (<see cref="RequestLedger"/>): the chest window opens for a click, never for a request of ours.</summary>
    internal static class RequestLedgerTests
    {
        private const long Ann = 11L, Bea = 22L, Us = 33L;
        private static int s_failures;

        public static int Run()
        {
            RunOurs();
            RunClicks();
            RunRaces();
            RunTimes();
            Console.WriteLine(s_failures == 0 ? "RequestLedger: all tests pass" : $"RequestLedger: failures: {s_failures}");
            return s_failures;
        }

        private static void Check(string name, bool ok)
        {
            if (ok) return;
            Console.WriteLine($"FAIL {name}");
            s_failures++;
        }

        /// <summary>True if the game gets the answer: for "granted", the window opens.</summary>
        private static bool Opens(RequestLedger ledger, float now, long sender) => !ledger.TakeAnswer(now, sender, out _, out _);

        private static void RunOurs()
        {
            var ledger = new RequestLedger();
            ledger.Sent(10f, Ann);
            Check("ours: in flight", ledger.Pending && !ledger.CanRequest(10.5f));
            bool taken = ledger.TakeAnswer(10.3f, Ann, out RequestLedger.Request request, out bool late);
            Check("ours: answered in time", taken && !late && request.Time == 10f && !ledger.Pending);
            Check("ours: may ask again", ledger.CanRequest(10.3f));

            ledger = new RequestLedger();
            ledger.Sent(0f, Ann);
            ledger.StopWaiting();
            taken = ledger.TakeAnswer(120f, Ann, out _, out late);
            Check("ours: answered two minutes later, still no window", taken && late);

            ledger = new RequestLedger();
            for (int i = 0; i < 5; i++)
            {
                ledger.Sent(i * 2f, Ann);
                ledger.StopWaiting();
            }
            bool none = true;
            for (int i = 0; i < 5; i++) none &= !Opens(ledger, 20f, Ann);
            Check("ours: five requests in flight, five answers, no window", none);
            Check("ours: a sixth answer is not ours", Opens(ledger, 20f, Ann));

            ledger = new RequestLedger();
            ledger.Sent(0f, Ann);
            ledger.StopWaiting();
            ledger.Sent(0.2f, Bea);
            Check("ours: sent again to the new owner, both answers swallowed",
                !Opens(ledger, 0.4f, Bea) && !ledger.Pending && !Opens(ledger, 0.5f, Ann));
        }

        private static void RunClicks()
        {
            Check("click: nothing asked, the game's", Opens(new RequestLedger(), 0f, Ann));

            var ledger = new RequestLedger();
            ledger.Clicked(5f, Us);
            Check("click: our own chest", Opens(ledger, 5f, Us));

            ledger = new RequestLedger();
            ledger.Clicked(5f, 0L);
            Check("click: no owner known, whoever answers", Opens(ledger, 6f, Bea));

            ledger = new RequestLedger();
            ledger.Clicked(5f, Ann);
            Check("click: opens once", Opens(ledger, 5.2f, Ann));
            ledger.Sent(8f, Ann);
            Check("click: answered, does not cover our next request", !Opens(ledger, 8.2f, Ann));
        }

        private static void RunRaces()
        {
            var ledger = new RequestLedger();
            ledger.Sent(5f, Ann);
            ledger.Clicked(5.1f, Ann);
            Check("race: click while our request is pending, granted once", Opens(ledger, 5.3f, Ann));

            ledger = new RequestLedger();
            ledger.Sent(5f, Ann);
            ledger.Clicked(5.1f, Ann);
            Check("race: refused twice, both shown", Opens(ledger, 5.3f, Ann) && Opens(ledger, 5.4f, Ann));

            ledger = new RequestLedger();
            ledger.Sent(5f, Ann);
            ledger.Clicked(5.1f, Ann);
            Check("race: ours refused, then the click granted", Opens(ledger, 5.3f, Ann) && !ledger.CanRequest(5.35f) && Opens(ledger, 5.4f, Ann));

            ledger = new RequestLedger();
            ledger.Clicked(5f, Ann);
            Check("race: nothing asked between a click and its answer", !ledger.CanRequest(6.9f) && ledger.CanRequest(7f));
            ledger.Sent(7f, Ann);
            Check("race: slow answer to the click, a request of ours behind it", Opens(ledger, 8f, Ann));
            Check("race: then the answer to ours", !Opens(ledger, 8.1f, Ann));

            ledger = new RequestLedger();
            ledger.Clicked(5f, Ann);
            ledger.Sent(7f, Bea);
            Check("race: click unanswered, new owner grants ours", !Opens(ledger, 7.2f, Bea));

            ledger = new RequestLedger();
            ledger.Sent(5f, Ann);
            ledger.Clicked(5.2f, Us);
            Check("race: chest already ours at the click, then the answer to our request",
                Opens(ledger, 5.2f, Us) && !Opens(ledger, 5.3f, Ann));
        }

        private static void RunTimes()
        {
            var ledger = new RequestLedger();
            ledger.Clicked(0f, Ann);
            ledger.Sent(20f, Ann);
            Check("time: an old unanswered click does not open the window for ours", !Opens(ledger, 20.2f, Ann));

            ledger = new RequestLedger();
            ledger.Clicked(0f, Ann);
            Check("time: click answered very late, nothing of ours", Opens(ledger, 40f, Ann));

            ledger = new RequestLedger();
            Check("time: empty", ledger.Expire(0f));
            ledger.Sent(0f, Ann);
            Check("time: kept while pending", !ledger.Expire(1000f));
            ledger.StopWaiting();
            Check("time: kept for minutes", !ledger.Expire(200f));
            Check("time: forgotten in the end", ledger.Expire(301f));
            ledger.Clicked(400f, Ann);
            Check("time: click kept", !ledger.Expire(410f) && ledger.Expire(416f));
        }
    }
}
