using Modomium.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>"Modomium" button cloned from the Settings button, right after it, in the Esc menu and the main menu.</summary>
    internal static class ModomiumMenuButton
    {
        private const string Title = "Modomium";  // the mod's name, not translated
        /// <summary>Name of the cloned GameObject: the only reliable key across hot reloads (the mod's types change assembly).</summary>
        public const string ButtonName = "ModomiumMenuButton";

        /// <summary>
        /// Hot reload: adds the button to the menus already in the scene (the <c>Start</c> patches will not run
        /// again). First closes a Modomium window left open by the previous version.
        /// </summary>
        public static void Install()
        {
            if (!SettingsMenuConfig.Enabled.Value)
                return;
            ModomiumSettingsWindow.CloseAll();
            if (Menu.instance != null)
                AddToMenu(Menu.instance);
            if (FejdStartup.instance != null)
                AddToMainMenu(FejdStartup.instance);
        }

        /// <summary>Plugin unload (hot reload): closes the Modomium window, then removes the buttons.</summary>
        internal static void Unload()
        {
            ModomiumSettingsWindow.CloseAll();
            RemoveAll();
        }

        /// <summary>Removes our buttons from both menus: their listeners point at the code of the dying assembly.</summary>
        public static void RemoveAll()
        {
            if (Menu.instance != null && Menu.instance.m_settingsButton != null)
                MenuButtons.DestroyNamed(Menu.instance.m_settingsButton.transform.parent, ButtonName);
            if (FejdStartup.instance != null && FejdStartup.instance.m_menuList != null)
                MenuButtons.DestroyNamed(FejdStartup.instance.m_menuList.transform, ButtonName);
        }

        public static void AddToMenu(Menu menu)
        {
            if (menu.m_settingsButton == null)
            {
                Plugin.Log.LogWarning("SettingsMenu: Menu.m_settingsButton missing, no Modomium button in the Esc menu");
                return;
            }
            Clone(menu.m_settingsButton, () => ModomiumSettingsWindow.OpenFromMenu(menu));
        }

        public static void AddToMainMenu(FejdStartup startup)
        {
            var settingsButton = FindSettingsButton(startup);
            if (settingsButton == null)
            {
                Plugin.Log.LogWarning("SettingsMenu: Settings button not found in FejdStartup.m_menuList");
                return;
            }
            Clone(settingsButton, () => ModomiumSettingsWindow.OpenFromMainMenu(startup));
        }

        /// <summary>The button with a persistent listener (wired in the prefab) calling <c>OnButtonSettings</c>.</summary>
        private static Button FindSettingsButton(FejdStartup startup) => startup.m_menuList == null ? null
            : MenuButtons.FindByPersistentListener(startup.m_menuList.transform, nameof(FejdStartup.OnButtonSettings));

        /// <summary>An existing clone (previous version of the mod) is destroyed, never reused: recreating is idempotent.</summary>
        private static void Clone(Button template, UnityEngine.Events.UnityAction onClick)
        {
            MenuButtons.DestroyNamed(template.transform.parent, ButtonName);
            var button = Object.Instantiate(template, template.transform.parent);
            button.name = ButtonName;
            button.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
            button.gameObject.SetActive(true);
            ClonedControls.NewOnClick(button).AddListener(onClick);
            var texts = button.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length == 0)
                Plugin.Log.LogWarning($"SettingsMenu: no TMP_Text in the button \"{template.name}\", label not set");
            foreach (var text in texts)
                text.text = Title;
        }
    }
}
