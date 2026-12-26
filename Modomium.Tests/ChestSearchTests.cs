using System;
using System.Collections.Generic;
using System.Linq;
using Modomium.Features.CraftFromChests;
using Modomium.Features.CraftFromChests.Audit;

namespace Modomium.Tests
{
    /// <summary>Shortcuts of the chest search: amounts by item (<see cref="StockIndex"/>) and the comparison that checks them in game (<see cref="ListDifference{T}"/>).</summary>
    internal static class ChestSearchTests
    {
        private static int s_failures;

        private readonly struct Stack
        {
            public readonly string Name;
            public readonly int Quality;
            public readonly int WorldLevel;
            public readonly int Amount;

            public Stack(string name, int quality, int worldLevel, int amount)
            {
                Name = name;
                Quality = quality;
                WorldLevel = worldLevel;
                Amount = amount;
            }
        }

        public static int Run()
        {
            RunIndex();
            RunIndexAgainstCount();
            RunDifference();
            Console.WriteLine(s_failures == 0 ? "ChestSearch: all tests pass" : $"ChestSearch: failures: {s_failures}");
            return s_failures;
        }

        private static void Check(string name, bool ok)
        {
            if (ok) return;
            Console.WriteLine($"FAIL {name}");
            s_failures++;
        }

        private static StockIndex Index(int worldLevel, IEnumerable<Stack> stacks)
        {
            var index = new StockIndex();
            index.Begin(worldLevel);
            foreach (Stack s in stacks) index.Add(s.Name, s.Quality, s.WorldLevel, s.Amount);
            index.End();
            return index;
        }

        private static void RunIndex()
        {
            var index = Index(0, new[] { new Stack("wood", 1, 0, 50), new Stack("wood", 1, 0, 7), new Stack("axe", 1, 0, 1), new Stack("axe", 3, 0, 2) });
            Check("index: stacks added up", index.Count("wood", -1) == 57 && index.Count("wood", 1) == 57);
            Check("index: by quality", index.Count("axe", 1) == 1 && index.Count("axe", 3) == 2 && index.Count("axe", 2) == 0);
            Check("index: all qualities", index.Count("axe", -1) == 3);
            Check("index: unknown item", index.Count("iron", -1) == 0);
            Check("index: name matched exactly", index.Count("Wood", -1) == 0);

            Check("index: valid once filled", index.IsValid(0));
            Check("index: another world level", !index.IsValid(1));
            index.Invalidate();
            Check("index: invalidated", !index.IsValid(0));
            index.Begin(0);
            index.Add("wood", 1, 0, 3);
            Check("index: interrupted while being filled", !index.IsValid(0));
            index.End();
            Check("index: starts from nothing", index.Count("wood", -1) == 3 && index.Count("axe", -1) == 0);
            Check("index: never filled", !new StockIndex().IsValid(0));
        }

        /// <summary>Same answer as <c>Inventory.CountItems</c>, whose filter is written again here.</summary>
        private static void RunIndexAgainstCount()
        {
            var random = new Random(20261226);
            string[] names = { "wood", "stone", "axe", "bow" };
            for (int round = 0; round < 200; round++)
            {
                int worldLevel = random.Next(0, 3);
                var stacks = Enumerable.Range(0, random.Next(0, 40)).Select(_ =>
                    new Stack(names[random.Next(names.Length)], random.Next(0, 5), random.Next(0, 4), random.Next(1, 51))).ToList();
                StockIndex index = Index(worldLevel, stacks);
                foreach (string name in names)
                    for (int quality = -1; quality < 6; quality++)
                    {
                        int direct = stacks.Where(s => s.Name == name && (quality < 0 || quality == s.Quality) && s.WorldLevel >= worldLevel).Sum(s => s.Amount);
                        Check($"index: round {round}, {name} quality {quality}", index.Count(name, quality) == direct);
                    }
            }
        }

        private static void RunDifference()
        {
            Check("lists: identical", Compare("a b c", "a b c") == "-1  ");
            Check("lists: both empty", Compare("", "") == "-1  ");
            Check("lists: one missing at the end", Compare("a b c", "a b") == "2 c ");
            Check("lists: one too many", Compare("a c", "a b c") == "1  b");
            Check("lists: only the order", Compare("a b c", "a c b") == "1  ");
            Check("lists: one replaced", Compare("a b c", "a d c") == "1 b d");
        }

        private static string Compare(string expected, string actual)
        {
            // Interned: the comparison is by reference, as for chests
            List<string> Read(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(string.Intern).ToList();
            var difference = new ListDifference<string>(Read(expected), Read(actual));
            return $"{difference.FirstAt} {string.Join(",", difference.Missing)} {string.Join(",", difference.Extra)}";
        }
    }
}
