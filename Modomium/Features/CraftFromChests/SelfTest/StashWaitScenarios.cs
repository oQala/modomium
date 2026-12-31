using System;
using System.Collections.Generic;
using System.Linq;
using Modomium.Features.QuickStash;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.SelfTest
{
    /// <summary>
    /// What may happen while a stash waits for its chest, held by a player who does not answer. Each round: the stash
    /// waits, something happens, the wait must end, and the first chest coming back to us afterwards must change nothing.
    /// </summary>
    internal sealed class StashWaitScenarios
    {
        private const int Rounds = 4;
        private const float ShortDelay = 0.1f;

        /// <summary>One round. Amounts are those of the ingredient.</summary>
        private sealed class Case
        {
            /// <summary>In each chest at the start; the first one is held by the other player.</summary>
            public int[] Chests;
            /// <summary>Nobody holds the first chest, instead of the other player.</summary>
            public bool Ownerless;
            public int Ours;
            /// <summary>Seconds of wait before <see cref="Happens"/>, and for the wait to end after it.</summary>
            public float Delay = ShortDelay, EndsWithin = 1f;
            public Action<ItemDrop.ItemData> Happens = item => { };
            public Action Restore = () => { };
            public int InChests, OnPlayer;
            /// <summary>In the second chest at the end; -1: not checked.</summary>
            public int InSecond = -1;
        }

        private readonly TestBench m_bench;
        private readonly TestActions m_act;
        private readonly ChestTestScenarios m_test;

        private Container Chest => m_bench.Chest;

        public StashWaitScenarios(TestBench bench, TestActions act, ChestTestScenarios test)
        {
            m_bench = bench;
            m_act = act;
            m_test = test;
        }

        public IEnumerable<object> Steps()
        {
            var cases = new (string Name, int Count, Func<int, Case> Make)[]
            {
                ("wait: chest turned manual", Rounds, round => Stays(
                    item => SetManual(true), () => SetManual(false))),
                ("wait: too far when it becomes ours", Rounds, round => TooFar()),
                ("wait: opened by someone else, another chest", Rounds, round => Elsewhere(
                    item => SetOpen(true), () => SetOpen(false))),
                ("wait: refused, another chest", Rounds, round => Elsewhere(
                    item => ChestReservation.NoteRefusal(Chest), () => { })),
                ("wait: refused, no other chest", Rounds, round => Stays(
                    item => ChestReservation.NoteRefusal(Chest), () => { })),
                ("wait: fuller than planned, rest in another chest", Rounds, round => Fuller()),
                ("wait: clicked again", Rounds, round => Stays(
                    item => ChestTestScenarios.Require(m_act.Stash(item, item.m_stack), "second click not handled"), () => { })),
                ("wait: part of the stack used", Rounds, round => PartUsed()),
                ("wait: stack grown meanwhile", Rounds, round => Grown()),
                ("wait: chest without an owner at the click", Rounds, round => Ownerless()),
                ("wait: three seconds, then ours", 1, round => LongWait()),
                ("wait: never ours, given up", 1, round => Never()),
            };
            foreach (var (name, count, make) in cases)
            {
                for (int round = 0; round < count; round++)
                    foreach (object step in Play(() => make(round))) yield return step;
                m_test.Report(name, count);
            }
        }

        private IEnumerable<object> Play(Func<Case> make)
        {
            Case c = null;
            ItemDrop.ItemData item = null;
            bool ok = m_test.Try(() =>
            {
                c = make();
                m_bench.Start(c.Chests);
                item = m_bench.GiveToPlayer(c.Ours);
                if (c.Ownerless) Chest.m_nview.GetZDO().SetOwner(0L);
                else m_bench.GiveToStranger(Chest);
                m_act.Stash(item, c.Ours);
                ChestTestScenarios.Require(QuickStashQueue.Contains(item), "stash not waiting for the chest");
            });
            if (!ok) yield break;
            for (float until = Time.time + c.Delay; Time.time < until;) yield return null;
            ok = m_test.Try(() =>
            {
                ChestTestScenarios.Require(QuickStashQueue.Contains(item), "stopped waiting too soon");
                m_bench.ExpectTotals(c.Chests.Sum(), c.Ours, 0);
                c.Happens(item);
            });
            for (float until = Time.time + c.EndsWithin; QuickStashQueue.Contains(item) && Time.time < until;) yield return null;
            bool ended = !QuickStashQueue.CancelByClick(item);
            m_bench.GiveBack(Chest);
            yield return null;
            yield return null;
            c.Restore();
            if (ok) m_test.Try(() => Verify(c, ended));
            m_bench.ClearPlayer();
            yield return null;
        }

        private void Verify(Case c, bool ended)
        {
            ChestTestScenarios.Require(ended, "still waiting");
            m_bench.ExpectTotals(c.InChests, c.OnPlayer, 0);
            if (c.InSecond < 0) return;
            int second = m_bench.Chests[1].m_inventory.CountItems(m_bench.Ingredient);
            ChestTestScenarios.Require(second == c.InSecond, $"second chest holds {second} instead of {c.InSecond}");
        }

        // ---- Cases

        /// <summary>Nothing moves.</summary>
        private Case Stays(Action<ItemDrop.ItemData> happens, Action restore)
        {
            int before = m_test.Between(5, 20), ours = m_test.Between(1, 15);
            return new Case { Chests = new[] { before }, Ours = ours, Happens = happens, Restore = restore, InChests = before, OnPlayer = ours };
        }

        /// <summary>Everything goes to the second chest.</summary>
        private Case Elsewhere(Action<ItemDrop.ItemData> happens, Action restore)
        {
            int first = m_test.Between(5, 20), second = m_test.Between(5, 20), ours = m_test.Between(1, 15);
            return new Case
            {
                Chests = new[] { first, second }, Ours = ours, Happens = happens, Restore = restore,
                InChests = first + second + ours, InSecond = second + ours,
            };
        }

        /// <summary>The only check left is then the one made on the frame of the write.</summary>
        private Case TooFar()
        {
            Vector3 away = Vector3.up * (CraftFromChestsConfig.Range.Value + 20f);
            return Stays(item =>
            {
                Chest.transform.position += away;
                m_bench.GiveBack(Chest);
            }, () => Chest.transform.position -= away);
        }

        private Case Fuller()
        {
            int room = m_test.Between(1, 5), second = m_test.Between(5, 20), ours = room + m_test.Between(1, 10);
            return new Case
            {
                Chests = new[] { m_test.Between(5, 20), second }, Ours = ours,
                Happens = item =>
                {
                    m_bench.FillUp(Chest, room);
                    m_bench.GiveBack(Chest);
                },
                InChests = m_bench.Capacity + second + ours - room, InSecond = second + ours - room,
            };
        }

        private Case PartUsed()
        {
            int before = m_test.Between(5, 20), ours = m_test.Between(2, 15);
            return new Case
            {
                Chests = new[] { before }, Ours = ours, InChests = before, OnPlayer = ours - 1,
                Happens = item =>
                {
                    m_bench.Player.m_inventory.RemoveItem(item, 1);
                    m_bench.GiveBack(Chest);
                },
            };
        }

        private Case Grown()
        {
            int before = m_test.Between(5, 20), ours = m_test.Between(1, 15), more = m_test.Between(1, 5);
            return new Case
            {
                Chests = new[] { before }, Ours = ours, InChests = before + ours, OnPlayer = more,
                Happens = item =>
                {
                    item.m_stack += more;
                    m_bench.GiveBack(Chest);
                },
            };
        }

        private Case LongWait()
        {
            int before = m_test.Between(5, 20), ours = m_test.Between(1, 15);
            return new Case
            {
                Chests = new[] { before }, Ours = ours, Delay = 3f, Happens = item => m_bench.GiveBack(Chest), InChests = before + ours,
            };
        }

        private Case Ownerless()
        {
            Case c = LongWait();
            c.Ownerless = true;
            c.Delay = ShortDelay;
            return c;
        }

        private Case Never()
        {
            Case c = Stays(item => { }, () => { });
            c.Delay = StashRules.MaxWait - 0.5f;
            return c;
        }

        // ---- What the other player does

        /// <summary>The flag is only written by the owner: ours for a moment, within the frame.</summary>
        private void SetManual(bool manual)
        {
            m_bench.GiveBack(Chest);
            ManualChest.ManualChest.SetManual(Chest, manual);
            if (manual) m_bench.GiveToStranger(Chest);
        }

        private void SetOpen(bool open) => Chest.m_nview.GetZDO().Set(ZDOVars.s_inUse, open ? 1 : 0);
    }
}
