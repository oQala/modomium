using System;
using System.Collections.Generic;
using System.Linq;
using Modomium.Features.CraftFromChests.Audit;
using Modomium.Features.QuickStash;

namespace Modomium.Features.CraftFromChests.SelfTest
{
    /// <summary>Totals that are not what they should be: items lost (negative <see cref="Difference"/>) or duplicated.</summary>
    internal sealed class TestFailure : Exception
    {
        public readonly int Difference;

        public TestFailure(string message, int difference = 0) : base(message) => Difference = difference;
    }

    /// <summary>
    /// The scenarios: the other player's change arrives, and we act at once, before the game's own check of the chest
    /// (every second). Each round draws its amounts and checks the exact totals. One round per frame.
    /// </summary>
    internal sealed class ChestTestScenarios
    {
        private const int Rounds = 30, QueueRounds = 12, ControlRounds = 10;
        /// <summary>Real crafts that succeed: few, the game counts them in the character's statistics.</summary>
        private const int RealCrafts = 2;
        private const int QueueWaitFrames = 3, QueueMaxFrames = 120;

        private readonly TestBench m_bench;
        private readonly TestActions m_act;
        private readonly Action<string> m_say;
        private readonly Random m_random = new Random(20261226);

        private int m_wrong;
        private string m_first;

        public int Scenarios { get; private set; }
        public int Failed { get; private set; }
        /// <summary>The negative control showed the loss: without it, a pass proves nothing.</summary>
        public bool ControlSeen { get; private set; }

        public ChestTestScenarios(TestBench bench, TestActions act, Action<string> say)
        {
            m_bench = bench;
            m_act = act;
            m_say = say;
        }

        /// <summary>The whole test, one step per frame.</summary>
        public IEnumerable<object> Steps()
        {
            var rounds = new (string Name, int Count, Action<int> Round)[]
            {
                ("she stored, we stash", Rounds, round => StashAfter(round, Between(1, 15))),
                ("she took, we stash", Rounds, round => StashAfter(round, -Between(1, 9))),
                ("she stored, we take (craft, piece, fire)", Rounds, round => TakeAfter(round, Between(1, 15))),
                ("she took, we take (craft, piece, fire)", Rounds, round => TakeAfter(round, -Between(1, 9))),
                ("she changed it, we open and add", Rounds, OpenAfter),
                ("she takes back what we just stashed", Rounds, ContentBack),
                ("she empties it", Rounds, Emptied),
                ("she fills it up", Rounds, Filled),
                ("several chests at once", Rounds, SeveralChests),
                ("ingredient gone at the last moment", Rounds, Shortage),
                ("same, in the game's crafting panel", ControlRounds, RealShortage),
                ("she changed it, craft in the game's panel", RealCrafts, RealCraft),
                ("chest moved or damaged, same content", Rounds, Untouched),
            };
            foreach (var (name, count, round) in rounds)
            {
                for (int i = 0; i < count; i++)
                {
                    Try(() => round(i));
                    m_bench.ClearPlayer();
                    yield return null;
                }
                Report(name, count);
            }
            foreach (object step in Queue()) yield return step;
            foreach (object step in Control()) yield return step;
        }

        private int Between(int low, int high) => m_random.Next(low, high + 1);

        /// <summary>A wrong total or an exception of the mod is a failed round; a setup problem goes up and stops the test.</summary>
        private bool Try(Action round)
        {
            try
            {
                round();
                return true;
            }
            catch (Exception e) when (!(e is TestSetupException))
            {
                if (!(e is TestFailure)) Plugin.Log.LogError($"ChestTest: {e}");
                m_wrong++;
                m_first ??= e is TestFailure ? e.Message : e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        private void Report(string name, int count)
        {
            Scenarios++;
            if (m_wrong > 0) Failed++;
            m_say(m_wrong == 0 ? $"ok    {name} ({count} rounds)" : $"WRONG {name}: {m_wrong} of {count} rounds, first: {m_first}");
            m_wrong = 0;
            m_first = null;
        }

        private static void Require(bool ok, string otherwise)
        {
            if (!ok) throw new TestFailure(otherwise);
        }

        // ---- Rounds

        /// <summary>Even rounds: whole click. Odd ones: the write alone, whose own refresh is then the only protection.</summary>
        private void StashAfter(int round, int delta)
        {
            int before = Between(10, 30), ours = Between(1, 20);
            m_bench.Start(before);
            ItemDrop.ItemData item = m_bench.GiveToPlayer(ours);
            m_bench.Receive(m_bench.Chest, delta);
            if (round % 2 == 0) m_act.Stash(item, ours);
            else m_act.StashInto(m_bench.Chest, item, ours);
            m_bench.ExpectTotals(before + delta + ours, 0, 0);
        }

        private void TakeAfter(int round, int delta)
        {
            int before = Between(10, 30);
            int ours = Between(1, Math.Min(12, before + delta));
            m_bench.Start(before);
            m_bench.Receive(m_bench.Chest, delta);
            Require(m_act.Take(round, ours), $"refused to take {ours} of {before + delta}");
            m_bench.ExpectTotals(before + delta - ours, 0, 0);
        }

        private void OpenAfter(int round)
        {
            int before = Between(10, 30), ours = Between(1, 10);
            int delta = round % 2 == 0 ? Between(1, 10) : -Between(1, 9);
            Container chest = m_bench.Chest;
            m_bench.Start(before);
            m_bench.Receive(chest, delta);
            chest.SetInUse(true);
            try
            {
                int shown = chest.m_inventory.CountItems(m_bench.Ingredient);
                Require(shown == before + delta, $"opened on {shown} instead of {before + delta}");
                chest.m_inventory.AddItem(TestItems.New(m_bench.Items.Ingredient, ours));
            }
            finally { chest.SetInUse(false); }
            m_bench.ExpectTotals(before + delta + ours, 0, 0);
        }

        /// <summary>Stored content identical, byte for byte, to what we saw before our own write.</summary>
        private void ContentBack(int round)
        {
            int before = Between(5, 20), first = Between(1, 15), second = Between(1, 10);
            Container chest = m_bench.Chest;
            m_bench.Start(before);
            m_bench.Receive(chest, hers => { });  // as saved after a load, like the version to come
            NearbyChests.Find(m_bench.Player.transform.position);
            byte[] seen = TestBench.StoredBytes(chest);
            m_act.Stash(m_bench.GiveToPlayer(first), first);
            m_bench.ExpectTotals(before + first, 0, 0);
            m_bench.Receive(chest, -first);
            if (!seen.SequenceEqual(TestBench.StoredBytes(chest))) throw new TestSetupException("content not identical to the earlier one");
            ItemDrop.ItemData item = m_bench.GiveToPlayer(second);
            if (round % 2 == 0) m_act.Stash(item, second);
            else m_act.StashInto(chest, item, second);
            m_bench.ExpectTotals(before + second, 0, 0);
        }

        /// <summary>Even rounds: nothing left to take. Odd ones: our stash goes into the empty chest.</summary>
        private void Emptied(int round)
        {
            int before = Between(5, 30), ours = Between(1, 5);
            m_bench.Start(before);
            m_bench.Receive(m_bench.Chest, hers => hers.RemoveAll());
            if (round % 2 == 0)
            {
                Require(!m_act.Take(round / 2, ours), "took from an empty chest");
                m_bench.ExpectTotals(0, 0, 0);
                return;
            }
            m_act.StashInto(m_bench.Chest, m_bench.GiveToPlayer(ours), ours);
            m_bench.ExpectTotals(ours, 0, 0);
        }

        /// <summary>She leaves room for less than we store (sometimes none): the rest stays on the player.</summary>
        private void Filled(int round)
        {
            int room = round % 3 == 0 ? 0 : Between(1, 20), tooMuch = Between(1, 20);
            int stack = m_bench.Items.Ingredient.m_itemData.m_shared.m_maxStackSize;
            int full = m_bench.Chest.m_width * m_bench.Chest.m_height * stack;
            m_bench.Start(Between(5, 30));
            m_bench.Receive(m_bench.Chest, hers =>
            {
                hers.RemoveAll();
                for (int left = full - room; left > 0; left -= stack)
                    hers.AddItem(TestItems.New(m_bench.Items.Ingredient, Math.Min(stack, left)));
            });
            ItemDrop.ItemData item = m_bench.GiveToPlayer(room + tooMuch);
            if (round % 2 == 0) m_act.Stash(item, room + tooMuch);
            else m_act.StashInto(m_bench.Chest, item, room + tooMuch);
            m_bench.ExpectTotals(full, tooMuch, 0);
        }

        private void SeveralChests(int round)
        {
            int first = Between(5, 15), second = Between(5, 15), third = Between(5, 15);
            int took = Between(1, 4), stored = Between(1, 10);
            m_bench.Start(first, second, third);
            m_bench.Receive(m_bench.Chests[0], -took);
            m_bench.Receive(m_bench.Chests[1], stored);
            int total = first + second + third - took + stored;
            int ours = Between(total / 2, total);
            Require(m_act.Take(round, ours), $"refused to take {ours} of {total} in three chests");
            m_bench.ExpectTotals(total - ours, 0, 0);
        }

        /// <summary>Enough when we looked, not any more: refused, nothing taken.</summary>
        private void Shortage(int round)
        {
            bool fire = round % 3 == 2;  // takes one at a time
            int need = fire ? 1 : Between(2, 20);
            int left = fire ? 0 : Between(0, need - 1);
            m_bench.Start(need);
            m_bench.Receive(m_bench.Chest, left - need);
            Require(!m_act.Take(round, need), $"took {need} of {left}");
            m_bench.ExpectTotals(left, 0, 0);
        }

        private void RealShortage(int round)
        {
            int need = Between(2, 20), left = Between(0, need - 1);
            m_bench.Start(need);
            m_bench.Receive(m_bench.Chest, left - need);
            m_act.RealCraft(need);
            m_bench.ExpectTotals(left, 0, 0);
        }

        private void RealCraft(int round)
        {
            int before = Between(10, 20), delta = round % 2 == 0 ? Between(1, 10) : -Between(1, 5), ours = Between(1, 5);
            m_bench.Start(before);
            m_bench.Receive(m_bench.Chest, delta);
            m_act.RealCraft(ours);
            m_bench.ExpectTotals(before + delta - ours, 0, 1);
        }

        /// <summary>Only the data revision rises: no reload (it would create other item objects), and nothing lost.</summary>
        private void Untouched(int round)
        {
            int before = Between(5, 30), ours = Between(1, 15);
            Container chest = m_bench.Chest;
            m_bench.Start(before);
            ItemDrop.ItemData stack = chest.m_inventory.m_inventory[0];
            chest.m_nview.GetZDO().DataRevision += (uint)Between(1, 3);
            m_act.Stash(m_bench.GiveToPlayer(ours), ours);
            Require(ReferenceEquals(stack, chest.m_inventory.m_inventory[0]), "content reloaded for nothing");
            m_bench.ExpectTotals(before + ours, 0, 0);
        }

        // ---- Several frames

        /// <summary>Chest held by the other player: our stash waits in the queue, then her version and ownership arrive together.</summary>
        private IEnumerable<object> Queue()
        {
            for (int round = 0; round < QueueRounds; round++)
            {
                int before = Between(10, 20), ours = Between(1, 15);
                int delta = round % 2 == 0 ? Between(1, 10) : -Between(1, 9);
                ItemDrop.ItemData item = null;
                bool waiting = Try(() =>
                {
                    m_bench.Start(before);
                    item = m_bench.GiveToPlayer(ours);
                    m_bench.GiveToStranger(m_bench.Chest);
                    m_act.Stash(item, ours);
                    Require(QuickStashQueue.Contains(item), "stash not waiting for the chest");
                    m_bench.ExpectTotals(before, ours, 0);
                });
                for (int i = 0; i < QueueWaitFrames; i++) yield return null;
                m_bench.Receive(m_bench.Chest, delta);
                m_bench.GiveBack(m_bench.Chest);
                for (int i = 0; waiting && i < QueueMaxFrames && QuickStashQueue.Contains(item); i++) yield return null;
                if (waiting) Try(() => m_bench.ExpectTotals(before + delta + ours, 0, 0));
                m_bench.ClearPlayer();
                yield return null;
            }
            Report("chest held by her, our stash waits", QueueRounds);
        }

        /// <summary>
        /// First scenario again, our protection switched off: her items must be seen to disappear. If not, the test
        /// does not reproduce the defect and its other results mean nothing.
        /// </summary>
        private IEnumerable<object> Control()
        {
            int seen = 0;
            for (int round = 0; round < ControlRounds; round++)
            {
                int delta = Between(1, 15);
                ChestContent.Bypassed = true;
                try { StashAfter(round, delta); }
                catch (TestFailure failure) { if (failure.Difference == -delta) seen++; }
                finally { ChestContent.Bypassed = false; }
                m_bench.ClearPlayer();
                yield return null;
            }
            ControlSeen = seen == ControlRounds;
            m_say(ControlSeen
                ? $"ok    control: without the protection, her items are lost every time ({ControlRounds} rounds)"
                : $"INVALID control: without the protection, the loss shows in {seen} of {ControlRounds} rounds only");
        }
    }
}
