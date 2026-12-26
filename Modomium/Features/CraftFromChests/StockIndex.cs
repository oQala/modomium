using System.Collections.Generic;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Amounts held by a set of chests, by item name and quality, with the filters of <c>Inventory.CountItems</c> (world
    /// level included): each count is one lookup instead of going through every stack. Whoever changes a chest or the set
    /// calls <see cref="Invalidate"/>. Only for counting: what is about to be consumed is read in the chests themselves.
    /// Pure logic (tested in Modomium.Tests).
    /// </summary>
    internal sealed class StockIndex
    {
        private const int AnyQuality = -1;

        private readonly Dictionary<(string Name, int Quality), int> m_amounts = new Dictionary<(string Name, int Quality), int>();
        private int m_worldLevel;
        private bool m_valid;

        public bool IsValid(int worldLevel) => m_valid && m_worldLevel == worldLevel;

        public void Invalidate() => m_valid = false;

        /// <summary>Starts over; not valid before <see cref="End"/> (an exception in between leaves it to be redone).</summary>
        public void Begin(int worldLevel)
        {
            m_valid = false;
            m_worldLevel = worldLevel;
            m_amounts.Clear();
        }

        public void Add(string name, int quality, int itemWorldLevel, int amount)
        {
            if (itemWorldLevel < m_worldLevel) return;
            AddTo((name, AnyQuality), amount);
            if (quality >= 0) AddTo((name, quality), amount);
        }

        public void End() => m_valid = true;

        /// <summary>Amount of <paramref name="name"/> (negative quality: all).</summary>
        public int Count(string name, int quality)
        {
            m_amounts.TryGetValue((name, quality < 0 ? AnyQuality : quality), out int amount);
            return amount;
        }

        private void AddTo((string, int) key, int amount)
        {
            m_amounts.TryGetValue(key, out int current);
            m_amounts[key] = current + amount;
        }
    }
}
