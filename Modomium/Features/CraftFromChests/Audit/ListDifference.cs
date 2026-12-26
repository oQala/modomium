using System.Collections.Generic;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>What separates two lists meant to be identical. Pure logic (tested in Modomium.Tests).</summary>
    internal sealed class ListDifference<T> where T : class
    {
        public readonly List<T> Missing = new List<T>();
        public readonly List<T> Extra = new List<T>();
        /// <summary>First place where they differ, -1 if identical.</summary>
        public readonly int FirstAt = -1;

        public bool None => FirstAt < 0;

        public ListDifference(IReadOnlyList<T> expected, IReadOnlyList<T> actual)
        {
            var before = new HashSet<T>(expected);
            var after = new HashSet<T>(actual);
            foreach (T item in expected) if (!after.Contains(item)) Missing.Add(item);
            foreach (T item in actual) if (!before.Contains(item)) Extra.Add(item);
            for (int i = 0; i < expected.Count || i < actual.Count; i++)
            {
                if (i < expected.Count && i < actual.Count && ReferenceEquals(expected[i], actual[i])) continue;
                FirstAt = i;
                return;
            }
        }
    }
}
