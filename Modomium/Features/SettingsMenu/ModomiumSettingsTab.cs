using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using Valheim.SettingsGui;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// A page of the Modomium window (the <c>ISettingsTab</c> component <c>Settings</c> expects on each page): a
    /// scrolling list of sections (<see cref="SettingSection"/>) generated from the settings tagged <see cref="SettingLabel"/>.
    /// </summary>
    internal sealed class ModomiumSettingsTab : MonoBehaviour, ISettingsTab
    {
        private readonly List<SettingRow> m_rows = new List<SettingRow>();
        private readonly List<SettingSection> m_sections = new List<SettingSection>();

#pragma warning disable CS0067 // required by the interface, never raised here
        public event System.Action<string, int> SharedSettingChanged;
#pragma warning restore CS0067

        /// <summary>Creates the page (same rect as <paramref name="templatePage"/>) and fills it.</summary>
        public static ModomiumSettingsTab CreatePage(RectTransform templatePage, SettingsMenuLayout.Tab layout,
            RowTemplates templates, ConfigFile config)
        {
            var page = new GameObject(ModomiumSettingsWindow.NamePrefix + layout.Title, typeof(RectTransform));
            var rect = (RectTransform)page.transform;
            rect.SetParent(templatePage.parent, false);
            rect.SetSiblingIndex(templatePage.GetSiblingIndex() + 1);
            CopyRect(templatePage, rect);
            var content = BuildScrollView(rect, templates.Scrollbar);
            var tab = page.AddComponent<ModomiumSettingsTab>();
            tab.Fill(content, layout, templates, config);
            page.SetActive(false);
            return tab;
        }

        private static void CopyRect(RectTransform from, RectTransform to)
        {
            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.pivot = from.pivot;
            to.anchoredPosition = from.anchoredPosition;
            to.sizeDelta = from.sizeDelta;
        }

        /// <summary>
        /// Page (ScrollRect) → Viewport (mask, transparent image to catch the wheel between rows) → Content (vertical
        /// list fitted to its content); vanilla scrollbar cloned on the right, shown only when the list overflows.
        /// </summary>
        private static RectTransform BuildScrollView(RectTransform page, Scrollbar scrollbarTemplate)
        {
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewport.GetComponent<Image>().color = Color.clear;
            var viewRect = (RectTransform)viewport.transform;
            viewRect.SetParent(page, false);
            Stretch(viewRect);

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var contentRect = (RectTransform)content.transform;
            contentRect.SetParent(viewRect, false);
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = Vector2.one;
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 4f;
            layout.padding = new RectOffset(10, 10, 10, 10);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = page.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewRect;
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 600f; // twenty rows per wheel notch
            AttachScrollbar(scroll, page, scrollbarTemplate);
            return contentRect;
        }

        /// <summary>Scrollbar cloned on the page's right edge; Unity hides it and gives its width back to the viewport when all fits.</summary>
        private static void AttachScrollbar(ScrollRect scroll, RectTransform page, Scrollbar template)
        {
            if (template == null)
                return;
            var width = ((RectTransform)template.transform).rect.width;
            var bar = Instantiate(template, page);
            bar.name = "Scrollbar";
            bar.gameObject.SetActive(true);
            bar.direction = Scrollbar.Direction.BottomToTop;
            var rect = (RectTransform)bar.transform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width > 0f ? width : 12f, 0f);
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 4f;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void Fill(Transform content, SettingsMenuLayout.Tab layout, RowTemplates templates, ConfigFile config)
        {
            foreach (var section in layout.Sections)
            {
                var built = SettingSection.Build(section, config, templates, content, m_rows);
                if (built != null)
                    m_sections.Add(built);
            }
        }

        /// <summary>
        /// Rows apply each change at once (live preview); writing the cfg file waits for OK so as not to write at
        /// every slider step. Back puts the values from opening time back. Fading is recomputed afterwards: a toggle
        /// already in the right state raises no change.
        /// </summary>
        public void Initialize()
        {
            Plugin.ConfigFile.SaveOnConfigSet = false;
            foreach (var row in m_rows)
                row.Load();
            foreach (var section in m_sections)
                section.Refresh();
        }

        // Members with a default implementation in ISettingsTab: declared again, the net48 compiler refuses to inherit them.
        public void Terminate() { }

        public void OnBack()
        {
            foreach (var row in m_rows)
                row.Revert();
            Plugin.ConfigFile.SaveOnConfigSet = true;
        }
        public void OnSharedSettingChanged(string setting, int value) { }
        public void OnTabOpen(Button backButton, Button okButton)
        {
            if (SettingsMenuConfig.DumpHierarchy.Value)
                Plugin.Log.LogInfo($"SettingsMenu: tab {name} opened, {m_rows.Count} rows, active={gameObject.activeInHierarchy}");
        }

        public void OnOkAsync(OkActionCompletedHandler okActionCompletedCallback)
        {
            Plugin.ConfigFile.SaveOnConfigSet = true;
            Plugin.ConfigFile.Save();
            okActionCompletedCallback?.Invoke();
        }
    }
}
