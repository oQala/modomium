using System;
using System.Collections.Generic;
using System.Linq;
using Modomium.Features.PickupFilter;

namespace Modomium.Tests
{
    /// <summary>Text form of <see cref="PickupFilterList"/>: lenient reading, sorted writing, round trip.</summary>
    internal static class PickupFilterListTests
    {
        private static int s_failures;

        public static int Run()
        {
            CheckParse("missing", null);
            CheckParse("empty", "");
            CheckParse("one entry", "$item_stone", "$item_stone");
            CheckParse("blank lines and spaces ignored", "\n $item_wood \n\n$item_stone\n", "$item_stone", "$item_wood");
            CheckParse("duplicate merged", "$item_wood\n$item_wood", "$item_wood");
            CheckSerialize("empty list", new string[0], "");
            CheckSerialize("ordinal sort", new[] { "$item_wood", "$item_stone", "$item_Resin" },
                "$item_Resin\n$item_stone\n$item_wood");
            var names = new[] { "$item_flint", "Modded item", "$item_stone" };
            CheckParse("round trip", PickupFilterList.Serialize(names), names);
            Console.WriteLine(s_failures == 0 ? "PickupFilterList: all tests pass" : $"PickupFilterList: {s_failures} failure(s)");
            return s_failures;
        }

        private static void CheckParse(string label, string raw, params string[] expected)
        {
            HashSet<string> names = PickupFilterList.Parse(raw);
            if (names.SetEquals(expected))
                return;
            s_failures++;
            Console.WriteLine($"FAILED {label}: expected {{{string.Join(", ", expected)}}}, got {{{string.Join(", ", names.OrderBy(n => n))}}}");
        }

        private static void CheckSerialize(string label, IEnumerable<string> names, string expected)
        {
            string raw = PickupFilterList.Serialize(names);
            if (raw == expected)
                return;
            s_failures++;
            Console.WriteLine($"FAILED {label}: expected \"{expected}\", got \"{raw}\"");
        }
    }
}
