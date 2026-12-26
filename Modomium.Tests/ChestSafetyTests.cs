using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Modomium.Features.CraftFromChests;
using Modomium.Features.CraftFromChests.Audit;

namespace Modomium.Tests
{
    /// <summary>
    /// What keeps items from being lost or duplicated: withdrawal plan and shortfall (<see cref="WithdrawalPlan"/>), stale
    /// contents (<see cref="ContentStamp"/>), conservation (<see cref="ItemCounts"/>), competing writes
    /// (<see cref="WriteConflict"/>), and the bounded audit file.
    /// </summary>
    internal static class ChestSafetyTests
    {
        private static int s_failures;

        public static int Run()
        {
            RunPlan();
            RunStamp();
            RunTwoPlayers();
            RunContentBack();
            RunMovingCart();
            RunConservation();
            RunConflict();
            RunAuditLine();
            RunAuditFile();
            Console.WriteLine(s_failures == 0 ? "ChestSafety: all tests pass" : $"ChestSafety: failures: {s_failures}");
            return s_failures;
        }

        private static void Check(string name, bool ok)
        {
            if (ok) return;
            Console.WriteLine($"FAIL {name}");
            s_failures++;
        }

        // ---- Plan and shortfall

        private static void RunPlan()
        {
            var inventory = Stock("wood", 4, "stone", 2);
            var chests = new[] { Stock("wood", 3), Stock("wood", 10, "stone", 1) };

            CheckPlan("chests first, nearest first", true, inventory, chests, "0<0:3 0<1:5", "", ("wood", 8));
            CheckPlan("inventory first", false, inventory, chests, "0<i:4 0<0:3 0<1:1", "", ("wood", 8));
            CheckPlan("chests first, rest from the inventory", true, inventory, chests, "0<0:3 0<1:10 0<i:2", "", ("wood", 15));
            CheckPlan("exactly everything", true, inventory, chests, "0<0:3 0<1:10 0<i:4", "", ("wood", 17));
            CheckPlan("shortfall, chests first", true, inventory, chests, "0<0:3 0<1:10 0<i:4", "wood:3", ("wood", 20));
            CheckPlan("shortfall, inventory first", false, inventory, chests, "0<i:4 0<0:3 0<1:10", "wood:3", ("wood", 20));
            CheckPlan("one of two needs short", true, inventory, chests, "0<0:2 1<1:1 1<i:2", "stone:1", ("wood", 2), ("stone", 4));
            CheckPlan("nothing needed", true, inventory, chests, "", "", ("wood", 0));
            CheckPlan("no chest, inventory enough", true, inventory, new Dictionary<string, int>[0], "0<i:4", "", ("wood", 4));
            CheckPlan("item found nowhere", false, inventory, chests, "", "iron:1", ("iron", 1));

            // Two requirements for the same item: each one alone is covered, both together are not
            CheckPlan("shared item, covered", true, inventory, chests, "0<0:3 0<1:6 1<1:4 1<i:4", "", ("wood", 9), ("wood", 8));
            CheckPlan("shared item, short, chests first", true, inventory, chests, "0<0:3 0<1:7 1<1:3 1<i:4", "wood:3", ("wood", 10), ("wood", 10));
            CheckPlan("shared item, short, inventory first", false, inventory, chests, "0<i:4 0<0:3 0<1:3 1<1:7", "wood:3", ("wood", 10), ("wood", 10));
        }

        private static Dictionary<string, int> Stock(params object[] pairs)
        {
            var stock = new Dictionary<string, int>();
            for (int i = 0; i < pairs.Length; i += 2) stock[(string)pairs[i]] = (int)pairs[i + 1];
            return stock;
        }

        private static void CheckPlan(string name, bool chestsFirst, Dictionary<string, int> inventory, Dictionary<string, int>[] chests,
            string expected, string expectedMissing, params (string, int)[] needs)
        {
            var withdrawals = new List<Withdrawal>();
            var missing = new List<ItemNeed>();
            WithdrawalPlan.Compute(needs.Select(n => new ItemNeed(n.Item1, n.Item2)).ToList(), chests.Length,
                (source, item) => (source == WithdrawalPlan.Inventory ? inventory : chests[source]).GetValueOrDefault(item),
                chestsFirst, withdrawals, missing);
            string plan = string.Join(" ", withdrawals.Select(w => $"{w.Need}<{(w.Source == WithdrawalPlan.Inventory ? "i" : w.Source.ToString())}:{w.Amount}"));
            string left = string.Join(",", missing);
            bool ok = plan == expected && left == expectedMissing;
            Check($"plan, {name}{(ok ? "" : $": got [{plan}] missing [{left}]")}", ok);
        }

        // ---- Stale contents

        private static void RunStamp()
        {
            var stamp = new ContentStamp();
            byte[] ten = { 10 };
            Check("stamp: first look, copy never loaded", !stamp.IsCurrent(5, uint.MaxValue) && stamp.NeedsReload(5, uint.MaxValue, ten));
            Check("stamp: first look, copy of another revision", stamp.NeedsReload(5, 4, ten));
            Check("stamp: first look, copy already loaded", !stamp.IsCurrent(5, 5) && !stamp.NeedsReload(5, 5, ten));
            Check("stamp: same revision, nothing to look at", stamp.IsCurrent(5, 5));
            Check("stamp: moved or damaged, same array", !stamp.IsCurrent(6, 5) && !stamp.NeedsReload(6, 5, ten));
            Check("stamp: received again, equal content", !stamp.NeedsReload(7, 5, new byte[] { 10 }));
            Check("stamp: other content", stamp.NeedsReload(8, 5, new byte[] { 4 }));
            Check("stamp: other length", stamp.NeedsReload(8, 5, new byte[] { 10, 0 }));
            Check("stamp: no items stored any more", stamp.NeedsReload(8, 5, null));
            Check("stamp: equal content, but the copy has changed since", stamp.NeedsReload(8, 6, ten));
            stamp.Record(9, null);
            Check("stamp: no items stored, moved", !stamp.NeedsReload(10, 9, null) && stamp.NeedsReload(10, 9, ten));
        }

        /// <summary>A chest as the game handles it: stored amount with its revision, and the copy each player works on.</summary>
        private sealed class PlayerView
        {
            public uint Revision = 1;
            public byte[] Stored = { 10 };
            public int Copy = 10;
            public int Reloads;
            private uint m_loaded = 1;
            private bool m_open;
            private ContentStamp m_stamp;

            /// <summary>The other player's version arrives, along with ownership.</summary>
            public void Receive(PlayerView other)
            {
                Revision = other.Revision;
                Stored = (byte[])other.Stored.Clone();
            }

            /// <summary><c>ChestContent.Refresh</c>; true if the copy was stale.</summary>
            public bool Refresh()
            {
                if (m_open || m_stamp.IsCurrent(Revision, m_loaded) || !m_stamp.NeedsReload(Revision, m_loaded, Stored)) return false;
                bool stale = Copy != Stored[0];
                Reloads++;
                Check();
                return stale;
            }

            /// <summary><c>Container.CheckForChanges</c>, by the game every second or by us, then <c>ChestContent.OnChecked</c>.</summary>
            public void Check()
            {
                if (!m_open && Revision != m_loaded)
                {
                    m_loaded = Revision;
                    Copy = Stored[0];
                }
                if (Revision == m_loaded) m_stamp.Record(m_loaded, Stored);
            }

            /// <summary><c>Container.Save</c>: ours or the game's, it says nothing to the stamp.</summary>
            public void Write(int delta)
            {
                Copy += delta;
                Stored = new[] { (byte)Copy };
                m_loaded = ++Revision;
            }

            /// <summary>Cart rolling, chest damaged: same items, new revision.</summary>
            public void Move() => Revision++;

            /// <summary><c>Container.SetInUse</c>: refreshed before opening, and the "in use" mark raises the revision.</summary>
            public void SetOpen(bool open)
            {
                if (open) Refresh();
                m_open = open;
                Revision++;
            }
        }

        /// <summary>
        /// The other player puts the chest back exactly as we last saw it, while our copy has moved on: equal to an old
        /// look, not to the copy. Writing without a reload would duplicate what she took.
        /// </summary>
        private static void RunContentBack()
        {
            CheckBack("our own write", ours => ours.Write(+5));
            CheckBack("chest opened and closed here", ours =>
            {
                ours.SetOpen(true);
                ours.Write(+5);
                ours.SetOpen(false);
            });
            CheckBack("loaded by the game", ours =>
            {
                var third = new PlayerView();
                third.Receive(ours);
                third.Check();
                third.Write(+5);
                ours.Receive(third);
                ours.Check();
            });
        }

        private static void CheckBack(string name, Action<PlayerView> addFive)
        {
            var ours = new PlayerView();
            ours.Refresh();
            addFive(ours);
            var hers = new PlayerView();
            hers.Receive(ours);
            hers.Refresh();
            hers.Write(-5);
            ours.Receive(hers);
            Check($"content back, {name}: our copy is the stale one", ours.Copy == 15 && ours.Stored[0] == 10);
            Check($"content back, {name}: reloaded", ours.Refresh() && ours.Copy == 10);
            ours.Write(+1);
            Check($"content back, {name}: nothing duplicated", ours.Stored[0] == 11);
        }

        /// <summary>A cart moves on every frame, we look on every frame, the game checks once a second.</summary>
        private static void RunMovingCart()
        {
            var cart = new PlayerView();
            cart.Refresh();
            for (int frame = 1; frame <= 300; frame++)
            {
                cart.Move();
                if (frame % 60 == 0) cart.Check();
                if (frame % 60 != 0 || frame % 120 == 0) cart.Refresh();  // sometimes the cart moves again before our look
            }
            Check($"moving cart: never reloaded ({cart.Reloads})", cart.Reloads == 0);
            var hers = new PlayerView();
            hers.Receive(cart);
            hers.Refresh();
            hers.Write(-6);
            cart.Receive(hers);
            cart.Move();
            Check("moving cart: her change is seen all the same", cart.Refresh() && cart.Copy == 4);
        }

        private static void RunTwoPlayers()
        {
            // She takes 6 of the 10, then her version and ownership reach us before the game's next check
            var hers = new PlayerView();
            var ours = new PlayerView();
            ours.Refresh();
            hers.Write(-6);
            ours.Receive(hers);
            Check("two players: without refresh, the copy is still the old one", ours.Copy == 10);
            Check("two players: refresh sees her change", ours.Refresh() && ours.Copy == 4);
            Check("two players: a second refresh does nothing", !ours.Refresh());

            var withdrawals = new List<Withdrawal>();
            var missing = new List<ItemNeed>();
            WithdrawalPlan.Compute(new[] { new ItemNeed("wood", 5) }, 1, (source, item) => source == 0 ? ours.Copy : 0, true, withdrawals, missing);
            Check("two players: 5 wood is refused, 1 is missing", missing.Count == 1 && missing[0].Amount == 1);

            ours.Write(-4);
            Check("two players: 10 in, 6 + 4 out, nothing left", ours.Stored[0] == 0);
            Check("two players: our own write is not seen as stale", !ours.Refresh());

            // The reverse: she stores 5, which a write on the old copy would have erased
            hers.Receive(ours);
            hers.Refresh();
            hers.Write(+5);
            ours.Receive(hers);
            ours.Refresh();
            ours.Write(+1);
            Check("two players: her 5 and our 1 are both there", ours.Stored[0] == 6);
        }

        // ---- Conservation

        private static ItemCounts Counts(params (string Name, int Quality, int Amount)[] items)
        {
            var counts = new ItemCounts();
            foreach (var item in items) counts.Add(item.Name, item.Quality, item.Amount);
            return counts;
        }

        private static void RunConservation()
        {
            var full = Counts(("wood", 1, 50), ("wood", 1, 10), ("axe", 3, 1));
            var less = Counts(("wood", 1, 54), ("axe", 3, 1));
            Check("counts: stacks added up", full.Total("wood") == 60 && full.Total("iron") == 0);
            Check("counts: difference", ItemCounts.Describe(ItemCounts.Diff(full, less)) == "wood:-6");
            Check("counts: item gone, item new", ItemCounts.Describe(ItemCounts.Diff(full, Counts(("wood", 1, 60), ("bow", 1, 1)))) == "axe*3:-1,bow:+1");
            Check("counts: no difference", ItemCounts.Diff(full, full).Count == 0);

            var nothing = Counts();
            Check("conservation: withdrawal", Fault(full, less, nothing, nothing, "wood", -6, 0) == null);
            Check("conservation: wrong amount", Fault(full, less, nothing, nothing, "wood", -5, 0) != null);
            Check("conservation: another item moved", Fault(full, Counts(("wood", 1, 54)), nothing, nothing, "wood", -6, 0) != null);
            Check("conservation: withdrawal reaching the inventory", Fault(full, less, nothing, Counts(("wood", 1, 6)), "wood", -6, 0) != null);
            Check("conservation: stash", Fault(less, full, Counts(("wood", 1, 6)), nothing, "wood", 6, -6) == null);
            Check("conservation: duplicated", Fault(less, full, Counts(("wood", 1, 6)), Counts(("wood", 1, 6)), "wood", 6, -6) != null);
            Check("conservation: lost", Fault(less, less, Counts(("wood", 1, 6)), nothing, "wood", 6, -6) != null);
            Check("conservation: refused, nothing moved", Fault(less, less, full, full, "wood", 0, 0) == null);
            Check("conservation: quality changed", Fault(nothing, Counts(("axe", 1, 1)), Counts(("axe", 3, 1)), nothing, "axe", 1, -1) != null);
        }

        private static string Fault(ItemCounts chestBefore, ItemCounts chestAfter, ItemCounts inventoryBefore, ItemCounts inventoryAfter,
            string name, int chest, int inventory) =>
            ItemCounts.Fault(ItemCounts.Diff(chestBefore, chestAfter), ItemCounts.Diff(inventoryBefore, inventoryAfter), name, chest, inventory);

        // ---- Competing writes

        private static void RunConflict()
        {
            // We wrote revision 10 → 11 as the owner since owner revision 5
            var ours = new WriteMemo(10, 11, 5, new byte[] { 1, 2, 3 });
            Check("conflict: older version still on its way", !WriteConflict.IsConflict(ours, 10, 5));
            Check("conflict: same revision", WriteConflict.IsConflict(ours, 11, 5));
            Check("conflict: same revision, even with a newer owner", WriteConflict.IsConflict(ours, 11, 6));
            Check("conflict: later version, chest handed over", !WriteConflict.IsConflict(ours, 12, 6));
            Check("conflict: later version, chest never handed over", WriteConflict.IsConflict(ours, 12, 5));
            Check("conflict: content found", WriteConflict.Contains(new byte[] { 9, 1, 1, 2, 3, 9 }, ours.Items));
            Check("conflict: content at the end", WriteConflict.Contains(new byte[] { 1, 2, 1, 2, 3 }, ours.Items));
            Check("conflict: content absent", !WriteConflict.Contains(new byte[] { 1, 2, 9, 3 }, ours.Items));
            Check("conflict: shorter than the content", !WriteConflict.Contains(new byte[] { 1 }, ours.Items));
        }

        // ---- Audit file

        private static void RunAuditLine()
        {
            string line = new AuditLine("write").Add("item", "$item_wood").Add("qty", -6).Add("dist", 3.5).Add("why", "two words\n")
                .Add("none", "").AddMs("ms", 0.0126f).At(new DateTime(2026, 12, 26, 21, 3, 4, 5));
            Check($"audit line: {line}", line == "2026-12-26T21:03:04.005 write item=$item_wood qty=-6 dist=3.5 why=two_words_ none=- ms=13");
        }

        private static void RunAuditFile()
        {
            string folder = Path.Combine(Path.GetTempPath(), "modomium-audit-" + Guid.NewGuid().ToString("N"));
            try
            {
                var day = new DateTime(2026, 12, 26);
                for (int i = 0; i < 5; i++)
                {
                    AuditFile file = AuditFile.Create(folder, day.AddMinutes(i), 1000, 3);
                    file.Append("t session n=" + i);
                    file.Flush();
                }
                string[] kept = Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
                Check("audit file: the 3 latest are kept", kept.Length == 3 && kept[0] == "audit-2026-12-26_00-02-00.log");

                AuditFile bounded = AuditFile.Create(folder, day.AddHours(1), 100, 3);
                for (int i = 0; i < 50; i++) bounded.Append("time event n=" + i);
                Check("audit file: nothing written before the flush", !File.Exists(bounded.FilePath));
                bounded.Flush();
                string[] lines = File.ReadAllLines(bounded.FilePath, Encoding.UTF8);
                Check("audit file: bounded, says so once", lines.Length == 7 && lines[5] == "time event n=5" && lines[6] == "time truncated max_bytes=100");

                AuditFile resumed = AuditFile.Resume(Path.Combine(folder, kept[2]), 1000);
                resumed.Append("t session n=again");
                resumed.Flush();
                Check("audit file: resumed after a hot reload", File.ReadAllLines(resumed.FilePath).Length == 2);
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
