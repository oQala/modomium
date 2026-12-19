using Valheim.SettingsGui;

namespace Modomium.Features.GraphicsPreview
{
    /// <summary>
    /// Preview state: the manager's settings are stored when the tab opens, applied again on each change (merged per
    /// frame), restored when it closes without OK. Applying goes through the manager's fields
    /// (<c>m_currentPlayerSettings</c>, <c>m_currentPresetID</c>) then <c>ApplyGraphicsSettingsToCurrentSession</c>,
    /// exactly what OK does minus writing the preferences: nothing leaks if the window is cancelled.
    /// </summary>
    internal static class GraphicsPreview
    {
        private static bool s_active;
        private static bool s_dirty;
        private static bool s_applying;
        private static GraphicsSettingsState s_savedRaw;
        private static int s_savedPresetId;

        /// <summary>True while we apply: <c>GraphicsSettings.UpdateUI</c> must then be skipped.</summary>
        public static bool Applying => s_applying;

        public static void Begin()
        {
            var manager = GraphicsSettingsManager.Instance;
            if (manager == null)
                return;
            s_savedRaw = manager.m_currentPlayerSettings;
            s_savedPresetId = manager.m_currentPresetID;
            s_active = true;
            s_dirty = false;
        }

        public static void MarkDirty()
        {
            if (s_active)
                s_dirty = true;
        }

        /// <summary>Applies the tab's current state if a setting changed since the last frame.</summary>
        public static void Flush(GraphicsSettings tab)
        {
            if (!s_active || !s_dirty)
                return;
            s_dirty = false;
            var manager = GraphicsSettingsManager.Instance;
            if (manager == null)
                return;
            var config = manager.GetCurrentGraphicsModeConfiguration();
            var preset = tab.m_currentPresetModified ? null : tab.GetCurrentPreset(config);
            Apply(tab.m_currentSettingsRaw, preset != null ? preset.m_type.ID : GraphicsSettingsManager.c_customPresetId);
        }

        /// <summary>OK: the game saves and applies by itself, nothing left to restore.</summary>
        public static void Confirm() => s_active = false;

        /// <summary>Closed without OK: back to the stored settings.</summary>
        public static void End()
        {
            if (!s_active)
                return;
            s_active = false;
            Apply(s_savedRaw, s_savedPresetId);
        }

        private static void Apply(GraphicsSettingsState raw, int presetId)
        {
            var manager = GraphicsSettingsManager.Instance;
            if (manager == null)
                return;
            manager.m_currentPlayerSettings = raw;
            manager.m_currentPresetID = presetId;
            s_applying = true;
            try { manager.ApplyGraphicsSettingsToCurrentSession(); }
            finally { s_applying = false; }
        }

        public static void Unload() => End();
    }
}
