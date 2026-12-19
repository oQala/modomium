using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// One .cfg section in a page: a title (carrying the section's toggle if it has a tagged <c>Enabled</c> setting,
    /// plain text otherwise), then its other settings indented in a group faded and inert while the section is
    /// disabled, advanced settings folded under <see cref="AdvancedFold"/>.
    /// Hierarchy: Content → [title, Options (VerticalLayoutGroup + CanvasGroup) → [rows, fold, Advanced → [rows]]].
    /// </summary>
    internal sealed class SettingSection
    {
        private const string EnabledKey = "Enabled";
        private const float Indent = 24f;
        private const float AdvancedIndent = 48f;
        private const float DisabledAlpha = 0.4f;
        private const float Spacing = 4f;

        private ToggleRow m_enabled;
        private CanvasGroup m_options;

        /// <summary>Builds the section under <paramref name="content"/>; null if it has no tagged setting.</summary>
        public static SettingSection Build(string section, ConfigFile config, RowTemplates templates, Transform content,
            List<SettingRow> rows)
        {
            var entries = EntriesOf(config, section);
            if (entries.Count == 0)
                return null;
            var built = new SettingSection();
            var title = SettingsMenuLayout.SectionTitle(section);
            if (entries[0].Definition.Key == EnabledKey && entries[0] is ConfigEntry<bool> enabled)
            {
                built.m_enabled = SettingRows.CreateSectionToggle(enabled, SettingLabel.Of(enabled), title, templates, content);
                entries.RemoveAt(0);
            }
            if (built.m_enabled != null)
            {
                rows.Add(built.m_enabled);
                built.m_enabled.Changed += _ => built.Refresh();
            }
            else
                SettingRows.CreateHeader(content, templates.LabelSample, section, title);
            if (entries.Count > 0)
                built.m_options = BuildOptions(section, entries, templates, content, rows);
            return built;
        }

        /// <summary>Tagged settings of the section: <c>Enabled</c> first, then declaration order (Bind order).</summary>
        private static List<ConfigEntryBase> EntriesOf(ConfigFile config, string section)
        {
            var entries = new List<ConfigEntryBase>();
            foreach (var pair in config)
            {
                if (pair.Key.Section != section || SettingLabel.Of(pair.Value) == null)
                    continue;
                if (pair.Key.Key == EnabledKey)
                    entries.Insert(0, pair.Value);
                else
                    entries.Add(pair.Value);
            }
            return entries;
        }

        private static CanvasGroup BuildOptions(string section, List<ConfigEntryBase> entries, RowTemplates templates,
            Transform content, List<SettingRow> rows)
        {
            var options = CreateGroup(section + ".Options", content);
            GameObject advanced = null;
            foreach (var entry in entries)
            {
                var label = SettingLabel.Of(entry);
                if (label.Advanced && advanced == null)
                    advanced = CreateGroup(section + ".Advanced", options.transform);
                var parent = label.Advanced ? advanced.transform : options.transform;
                var row = SettingRows.Create(entry, label, templates, parent, label.Advanced ? AdvancedIndent : Indent);
                if (row != null)
                    rows.Add(row);
            }
            var group = options.AddComponent<CanvasGroup>();
            if (advanced != null && templates.LabelSample != null)
                AdvancedFold.Create(advanced, templates.LabelSample, Indent, group);
            return group;
        }

        /// <summary>
        /// Nested vertical list: the parent VerticalLayoutGroup reads its preferred height and recomputes it when it
        /// is shown or hidden (fold), which the content's ContentSizeFitter and the ScrollRect follow.
        /// </summary>
        private static GameObject CreateGroup(string name, Transform parent)
        {
            var group = new GameObject(ModomiumSettingsWindow.NamePrefix + name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            group.transform.SetParent(parent, false);
            var layout = group.GetComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = Spacing;
            return group;
        }

        /// <summary>Fades and freezes the settings while the section's toggle is off.</summary>
        public void Refresh()
        {
            if (m_enabled == null || m_options == null)
                return;
            var on = m_enabled.IsOn;
            m_options.alpha = on ? 1f : DisabledAlpha;
            m_options.interactable = on;
        }
    }
}
