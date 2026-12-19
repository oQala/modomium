using System.Collections.Generic;

namespace Modomium.Features.PickupFilter
{
    /// <summary>
    /// Item types excluded from auto-pickup, per character, identified by <c>m_shared.m_name</c> (same key as vanilla
    /// stacking, present on the ground as in the inventory). List kept in <c>Player.m_customData</c> (saved with the
    /// profile, kept on death); the cache is parsed again only if the stored value changes (other character, profile
    /// reloaded). Without the current key, the list is read from
    /// <see cref="PickupFilterConfig.LegacyKey"/>; the first change moves it to the current key.
    /// </summary>
    internal static class PickupFilter
    {
        private const string Key = "modomium.pickupFilter";

        private static string s_raw;
        private static HashSet<string> s_names = new HashSet<string>();

        public static bool Active => PickupFilterConfig.Enabled.Value;

        /// <summary>
        /// Replaces the read of <c>ItemDrop.m_autoPickup</c> in <c>Player.AutoPickup</c> (which only runs for the local
        /// player): an item dropped by the player (<c>m_autoPickup</c> false) stays excluded as in vanilla.
        /// </summary>
        public static bool AllowsAutoPickup(ItemDrop drop) =>
            drop.m_autoPickup && !Ignores(drop.m_itemData.m_shared.m_name);

        /// <summary>True if the local player excluded this item type (always false with the feature disabled).</summary>
        public static bool Ignores(string name)
        {
            Player player = Player.m_localPlayer;
            return Active && player != null && Names(player).Contains(name);
        }

        /// <summary>Excludes the item type, or allows it again if it was excluded; true if it is now excluded.</summary>
        public static bool Toggle(Player player, string name)
        {
            HashSet<string> names = Names(player);
            bool ignored = !names.Remove(name);
            if (ignored)
                names.Add(name);
            string raw = PickupFilterList.Serialize(names);
            // The legacy list is now part of the current one: removed, so that emptying the list cannot bring it back.
            string legacy = LegacyKey();
            if (legacy != null)
                player.m_customData.Remove(legacy);
            if (raw.Length == 0)
            {
                player.m_customData.Remove(Key);
                s_raw = null;
            }
            else
            {
                player.m_customData[Key] = raw;
                s_raw = raw;
            }
            return ignored;
        }

        private static HashSet<string> Names(Player player)
        {
            string raw = Raw(player.m_customData);
            // Reference comparison: a value read again from the profile is a new string (so is a value of the legacy
            // key: switching from one to the other parses again).
            if (!ReferenceEquals(raw, s_raw))
            {
                s_raw = raw;
                s_names = PickupFilterList.Parse(raw);
            }
            return s_names;
        }

        /// <summary>Stored list: current key, else legacy key, else null.</summary>
        private static string Raw(Dictionary<string, string> data)
        {
            if (data.TryGetValue(Key, out string raw))
                return raw;
            string legacy = LegacyKey();
            return legacy != null && data.TryGetValue(legacy, out raw) ? raw : null;
        }

        /// <summary>Legacy key from the settings, or null when empty.</summary>
        private static string LegacyKey()
        {
            string key = PickupFilterConfig.LegacyKey.Value?.Trim();
            return string.IsNullOrEmpty(key) ? null : key;
        }
    }
}
