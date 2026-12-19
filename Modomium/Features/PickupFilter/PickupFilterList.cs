using System.Collections.Generic;
using System.Linq;

namespace Modomium.Features.PickupFilter
{
    /// <summary>
    /// Text form of the list of ignored items (value in <c>Player.m_customData</c>): item names (<c>$item_…</c>) sorted,
    /// one per line. Pure logic (no Unity/Valheim dependency), tested by <c>Modomium.Tests</c>.
    /// </summary>
    internal static class PickupFilterList
    {
        private const char Separator = '\n';

        public static HashSet<string> Parse(string raw)
        {
            var names = new HashSet<string>();
            if (string.IsNullOrEmpty(raw))
                return names;
            foreach (string name in raw.Split(Separator))
            {
                string trimmed = name.Trim();
                if (trimmed.Length > 0)
                    names.Add(trimmed);
            }
            return names;
        }

        /// <summary>Empty string for an empty list; stable order (ordinal sort) from one save to the next.</summary>
        public static string Serialize(IEnumerable<string> names) =>
            string.Join(Separator.ToString(), names.OrderBy(name => name, System.StringComparer.Ordinal));
    }
}
