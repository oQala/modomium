using System;
using System.Collections.Generic;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>An amount of an item (by name) to find, or not found.</summary>
    internal readonly struct ItemNeed
    {
        public readonly string Item;
        public readonly int Amount;

        public ItemNeed(string item, int amount)
        {
            Item = item;
            Amount = amount;
        }

        public override string ToString() => $"{Item}:{Amount}";
    }

    /// <summary><see cref="Amount"/> of need number <see cref="Need"/> found in <see cref="Source"/> (chest index, or <see cref="WithdrawalPlan.Inventory"/>).</summary>
    internal readonly struct Withdrawal
    {
        public readonly int Need;
        public readonly int Source;
        public readonly int Amount;

        public Withdrawal(int need, int source, int amount)
        {
            Need = need;
            Source = source;
            Amount = amount;
        }
    }

    /// <summary>
    /// Where a list of needs would be taken from, need after need like the consumption: chests (nearest first) then
    /// inventory, or the reverse. What a need takes is no longer available to the next one (two requirements for the same
    /// item). Pure logic (tested in Modomium.Tests).
    /// </summary>
    internal static class WithdrawalPlan
    {
        public const int Inventory = -1;

        /// <summary>
        /// Fills <paramref name="withdrawals"/>, and <paramref name="missing"/> with what is found nowhere (empty: every need
        /// is covered). <paramref name="count"/>: amount of an item in a source.
        /// </summary>
        public static void Compute(IReadOnlyList<ItemNeed> needs, int chests, Func<int, string, int> count, bool chestsFirst,
            List<Withdrawal> withdrawals, List<ItemNeed> missing)
        {
            var used = new Dictionary<(int, string), int>();
            for (int n = 0; n < needs.Count; n++)
            {
                string item = needs[n].Item;
                int amount = needs[n].Amount;
                if (!chestsFirst) Take(Inventory);
                for (int chest = 0; chest < chests && amount > 0; chest++) Take(chest);
                if (chestsFirst) Take(Inventory);
                if (amount > 0) missing.Add(new ItemNeed(item, amount));

                void Take(int source)
                {
                    if (amount <= 0) return;
                    used.TryGetValue((source, item), out int already);
                    int taken = Math.Min(amount, count(source, item) - already);
                    if (taken <= 0) return;
                    used[(source, item)] = already + taken;
                    withdrawals.Add(new Withdrawal(n, source, taken));
                    amount -= taken;
                }
            }
        }
    }
}
