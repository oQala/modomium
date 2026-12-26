using System.Collections.Generic;
using System.Linq;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>
    /// Amounts held by an inventory, by item name and quality: differences between two moments, and conservation of a
    /// transfer. Pure logic (tested in Modomium.Tests).
    /// </summary>
    internal sealed class ItemCounts
    {
        private readonly Dictionary<(string Name, int Quality), int> m_amounts = new Dictionary<(string Name, int Quality), int>();

        public void Add(string name, int quality, int amount)
        {
            m_amounts.TryGetValue((name, quality), out int current);
            m_amounts[(name, quality)] = current + amount;
        }

        /// <summary>Amount of an item, all qualities together.</summary>
        public int Total(string name) => m_amounts.Where(pair => pair.Key.Name == name).Sum(pair => pair.Value);

        /// <summary>What changed from <paramref name="before"/> to <paramref name="after"/>, by item and quality (no zero).</summary>
        public static Dictionary<(string Name, int Quality), int> Diff(ItemCounts before, ItemCounts after)
        {
            var diff = new Dictionary<(string Name, int Quality), int>();
            foreach (var pair in after.m_amounts)
            {
                before.m_amounts.TryGetValue(pair.Key, out int was);
                if (pair.Value != was) diff[pair.Key] = pair.Value - was;
            }
            foreach (var pair in before.m_amounts)
                if (pair.Value != 0 && !after.m_amounts.ContainsKey(pair.Key)) diff[pair.Key] = -pair.Value;
            return diff;
        }

        /// <summary>"$item_wood:-6,$item_sword*3:+1" (quality after the star, omitted when 1); "" without a difference.</summary>
        public static string Describe(Dictionary<(string Name, int Quality), int> diff) =>
            string.Join(",", diff.OrderBy(pair => pair.Key.Name, System.StringComparer.Ordinal).ThenBy(pair => pair.Key.Quality)
                .Select(pair => pair.Key.Name + (pair.Key.Quality == 1 ? "" : "*" + pair.Key.Quality) + ":"
                    + (pair.Value > 0 ? "+" : "") + pair.Value));

        /// <summary>
        /// Checks a transfer of <paramref name="name"/>: the chest changed by <paramref name="chestExpected"/>, the inventory
        /// by <paramref name="inventoryExpected"/>, no other item moved, and between the two each quality is conserved.
        /// Null when all is well, otherwise what is wrong.
        /// </summary>
        public static string Fault(Dictionary<(string Name, int Quality), int> chest, Dictionary<(string Name, int Quality), int> inventory,
            string name, int chestExpected, int inventoryExpected)
        {
            string fault = SideFault("chest", chest, name, chestExpected) ?? SideFault("inventory", inventory, name, inventoryExpected);
            if (fault != null || chestExpected != -inventoryExpected) return fault;
            foreach (var pair in chest)
            {
                inventory.TryGetValue(pair.Key, out int other);
                if (pair.Value != -other) return $"quality {pair.Key.Quality} not conserved";
            }
            return null;
        }

        private static string SideFault(string side, Dictionary<(string Name, int Quality), int> diff, string name, int expected)
        {
            int moved = 0;
            foreach (var pair in diff)
            {
                if (pair.Key.Name != name) return $"{side}: {pair.Key.Name} changed by {pair.Value}";
                moved += pair.Value;
            }
            return moved == expected ? null : $"{side}: changed by {moved} instead of {expected}";
        }
    }
}
