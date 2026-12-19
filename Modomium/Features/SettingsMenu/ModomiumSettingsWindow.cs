using System.Collections.Generic;
using Modomium.I18n;
using Modomium.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// Modomium window = the vanilla Settings prefab (frame, Apply/Back buttons, tabs) whose game tabs are replaced by
    /// ours in <c>Settings.Awake</c>, when it is opened from our buttons.
    /// </summary>
    internal static class ModomiumSettingsWindow
    {
        private static bool s_pending;
        /// <summary>Prefix of the objects we add to the prefab instance: marks a Modomium window by name.</summary>
        public const string NamePrefix = "Modomium.";

        /// <summary>
        /// Unload / hot reload: closes an open Modomium window (the same way as its Back button), its pages come from
        /// the old assembly. Recognized by name, never by a component type of the mod.
        /// </summary>
        public static void CloseAll()
        {
            if (Menu.instance != null)
                CloseIfOurs(Menu.instance.m_settingsInstance);
            if (FejdStartup.instance != null)
                CloseIfOurs(FejdStartup.instance.m_settingsPopup);
        }

        private static void CloseIfOurs(GameObject window)
        {
            if (window == null)
                return;
            var settings = window.GetComponent<Settings>();
            if (settings == null || !IsModomiumWindow(window.transform))
                return;
            if (SettingsMenuConfig.DumpHierarchy.Value)
                Plugin.Log.LogInfo("SettingsMenu: closing the Modomium window on unload");
            settings.OnBack();
        }

        private static bool IsModomiumWindow(Transform window)
        {
            foreach (var t in window.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(NamePrefix, System.StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>Same sequence as <c>Menu.OnSettings</c>, so that the Esc menu handles closing the same way.</summary>
        public static void OpenFromMenu(Menu menu)
        {
            if (SettingsMenuConfig.DumpHierarchy.Value)
                Plugin.Log.LogInfo("SettingsMenu: opening from the Esc menu");
            s_pending = true;
            menu.m_settingsInstance = Object.Instantiate(menu.m_settingsPrefab, menu.transform);
            menu.m_closeMenuState = Menu.CloseMenuState.SettingsOpen;
            s_pending = false;
        }

        /// <summary>Same sequence as <c>FejdStartup.OnButtonSettings</c>.</summary>
        public static void OpenFromMainMenu(FejdStartup startup)
        {
            if (SettingsMenuConfig.DumpHierarchy.Value)
                Plugin.Log.LogInfo("SettingsMenu: opening from the main menu");
            startup.m_mainMenu.SetActive(false);
            s_pending = true;
            startup.m_settingsPopup = Object.Instantiate(startup.m_settingsPrefab, startup.transform);
            s_pending = false;
            var settings = startup.m_settingsPopup.GetComponent<Settings>();
            settings.SettingsClosed += () =>
            {
                if (startup.m_mainMenu != null)
                    startup.m_mainMenu.SetActive(true);
            };
        }

        /// <summary>Prefix of <c>Settings.Awake</c>: before <c>InitializeTabs</c>, which reads <c>TabHandler.m_tabs</c>.</summary>
        public static void OnSettingsAwake(Settings settings)
        {
            if (!s_pending)
                return;
            s_pending = false;
            if (SettingsMenuConfig.DumpHierarchy.Value)
                HierarchyDump.Log(settings.transform);
            // Same search as Settings.InitializeTabs: without inactive objects, otherwise we get the TabHandler of the
            // Gamepad page's Controller/Mouse sub-tabs (inactive), which comes before the main bar.
            var tabHandler = settings.GetComponentInChildren<TabHandler>();
            if (tabHandler == null || tabHandler.m_tabs.Count == 0)
            {
                Plugin.Log.LogWarning("SettingsMenu: TabHandler or vanilla tabs not found, vanilla window kept");
                return;
            }
            var templates = RowTemplates.FromVanilla(settings);
            if (templates == null)
                return;
            ReplaceTabs(tabHandler, templates);
            SetTitle(settings);
            if (SettingsMenuConfig.DumpHierarchy.Value)
            {
                LogTabs("after replacement", tabHandler);
                HierarchyDump.Log(tabHandler.m_tabs[0].m_page, 8);
                HierarchyDump.Log(templates.ToggleRow.transform, 8);
            }
        }

        /// <summary>
        /// The frame's "Settings" title (<c>Panel/Title</c>, "$menu_settings") becomes "Modomium x.y.z": the only place
        /// showing the mod's version. The instance is all ours and destroyed on close, nothing to restore; removed from
        /// the Localization cache so that relocalizing does not put the vanilla title back.
        /// </summary>
        private static void SetTitle(Settings settings)
        {
            var title = settings.transform.Find("Panel/Title");
            var text = title != null ? title.GetComponent<TMP_Text>() : null;
            if (text == null)
            {
                Plugin.Log.LogWarning("SettingsMenu: title \"Panel/Title\" not found, vanilla title kept");
                return;
            }
            text.text = $"{Plugin.Name} {Plugin.Version}";
            Localization.instance.RemoveTextFromCache(text);
        }

        /// <summary>Diagnostics: state of each tab of the TabHandler and of its sibling buttons.</summary>
        public static void LogTabs(string moment, TabHandler tabHandler)
        {
            var sb = new System.Text.StringBuilder("SettingsMenu: tabs ").Append(moment).Append(": ");
            foreach (var tab in tabHandler.m_tabs)
                sb.Append(tab.m_button ? tab.m_button.name : "?").Append(tab.m_button && tab.m_button.gameObject.activeSelf ? "" : "(button inactive)")
                  .Append(" → ").Append(tab.m_page ? tab.m_page.name : "?").Append(tab.m_page && tab.m_page.gameObject.activeSelf ? "" : "(page inactive)").Append("; ");
            sb.Append("sibling buttons: ");
            foreach (Transform child in tabHandler.transform)
                sb.Append(child.name).Append(child.gameObject.activeSelf ? " " : "(inactive) ");
            Plugin.Log.LogInfo(sb.ToString());
        }

        private static void ReplaceTabs(TabHandler tabHandler, RowTemplates templates)
        {
            var vanilla = new List<TabHandler.Tab>(tabHandler.m_tabs);
            // Some tabs have no button (RadialTab, opened from the Gamepad page): keep only those with one.
            var buttons = vanilla.FindAll(t => t.m_button != null);
            if (buttons.Count == 0)
            {
                Plugin.Log.LogWarning("SettingsMenu: no vanilla tab with a button, vanilla window kept");
                return;
            }
            var templateButton = buttons[0].m_button;
            var templatePage = PageOf<Valheim.SettingsGui.AccessibilitySettings>(vanilla) ?? buttons[0].m_page;
            var buttonIndex = buttons[buttons.Count - 1].m_button.transform.GetSiblingIndex();
            tabHandler.m_tabs.Clear();
            foreach (var layout in SettingsMenuLayout.Tabs)
            {
                var page = ModomiumSettingsTab.CreatePage(templatePage, layout, templates, Plugin.ConfigFile);
                var button = CloneTabButton(templateButton, layout.Title, ++buttonIndex);
                tabHandler.m_tabs.Add(new TabHandler.Tab
                {
                    m_button = button,
                    m_page = (RectTransform)page.transform,
                    m_default = tabHandler.m_tabs.Count == 0,
                    m_onClick = new UnityEvent(),
                });
            }
            // After cloning: the templates must stay active during Instantiate.
            foreach (var tab in vanilla)
            {
                if (tab.m_button != null)
                    tab.m_button.gameObject.SetActive(false);
                if (tab.m_page != null)
                    tab.m_page.gameObject.SetActive(false);
            }
        }

        private static RectTransform PageOf<T>(List<TabHandler.Tab> tabs) where T : Component
        {
            foreach (var tab in tabs)
                if (tab.m_page != null && tab.m_page.GetComponent<T>() != null)
                    return tab.m_page;
            return null;
        }

        /// <summary>Tab button named after the English title (stable), showing the translated one.</summary>
        private static Button CloneTabButton(Button template, string title, int siblingIndex)
        {
            var button = Object.Instantiate(template, template.transform.parent);
            button.name = NamePrefix + "Tab." + title;
            button.transform.SetSiblingIndex(siblingIndex);
            button.gameObject.SetActive(true);
            button.interactable = true;
            ClonedControls.NewOnClick(button);
            // Only "Label" and "Selected/LabelSelected": "KeyHint/Text" is the key hint.
            var shown = L.Lookup(title);
            foreach (var text in button.GetComponentsInChildren<TMP_Text>(true))
                if (text.name.Contains("Label"))
                    text.text = shown;
            // "Q" key hint (TabLeft) of the first vanilla button: Q/E do switch tabs, but the hint is not wanted here.
            var hint = button.transform.Find("KeyHint");
            if (hint != null)
                Object.Destroy(hint.gameObject);
            return button;
        }
    }
}
