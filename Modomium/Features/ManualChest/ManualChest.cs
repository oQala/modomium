namespace Modomium.Features.ManualChest
{
    /// <summary>
    /// "Manual chest" flag carried by the chest's ZDO (custom key, replicated like any ZDO value, unseen by the
    /// vanilla game; model: <c>Container.RPC_Discovered</c>). Default: automatic chest.
    /// Writing requires owning the ZDO: the only caller is the button of the chest open in the UI, which we then own
    /// (vanilla shows the panel only once ownership is received); ownership is never forced.
    /// A chest that has never been written by this version falls back to <see cref="ManualChestConfig.LegacyKey"/>.
    /// </summary>
    internal static class ManualChest
    {
        private static readonly int s_hash = "modomium_manual".GetStableHashCode();

        private static string s_legacyKey = "";
        private static bool s_hasLegacy;
        private static int s_legacyHash;

        public static bool IsManual(Container container)
        {
            var nview = container != null ? container.m_nview : null;
            if (nview == null || !nview.IsValid()) return false;
            ZDO zdo = nview.GetZDO();
            // GetBool(out) tells an absent key from a stored false (both read as false by GetBool(hash)).
            if (zdo.GetBool(s_hash, out bool manual)) return manual;
            return LegacyHash(out int legacy) && zdo.GetBool(legacy);
        }

        /// <summary>Always writes the current key, false included: the legacy value is no longer read afterwards.</summary>
        public static void SetManual(Container container, bool manual)
        {
            var nview = container != null ? container.m_nview : null;
            if (nview == null || !nview.IsValid()) return;
            if (!nview.IsOwner())
            {
                Plugin.Log.LogWarning($"ManualChest: {container.m_name} not ours, flag unchanged");
                return;
            }
            nview.GetZDO().Set(s_hash, manual);
            Plugin.Log.LogInfo($"ManualChest: {container.m_name} → {(manual ? "manual" : "automatic")}");
        }

        /// <summary>Hash of the legacy key, recomputed only when the setting changes; false when it is empty.</summary>
        private static bool LegacyHash(out int hash)
        {
            string key = ManualChestConfig.LegacyKey.Value ?? "";
            if (key != s_legacyKey)
            {
                s_legacyKey = key;
                s_hasLegacy = key.Trim().Length > 0;
                s_legacyHash = s_hasLegacy ? key.Trim().GetStableHashCode() : 0;
            }
            hash = s_legacyHash;
            return s_hasLegacy;
        }
    }
}
