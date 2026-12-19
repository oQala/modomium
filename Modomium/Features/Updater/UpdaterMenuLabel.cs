using Modomium.I18n;
using Modomium.Ui;
using TMPro;
using UnityEngine;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// "Modomium x » y available" line in the main menu, a clone of the vanilla version label
    /// (<c>FejdStartup.m_versionLabel</c>) placed just above it (the vanilla one is at the bottom edge of the screen,
    /// below it would leave the window). Nothing while there is no update: the mod's version is the title of the
    /// Modomium window of the Settings.
    /// </summary>
    internal static class UpdaterMenuLabel
    {
        /// <summary>Name of the cloned GameObject: the only reliable key across a hot reload.</summary>
        public const string LabelName = "ModomiumUpdateLabel";

        /// <summary>Text for the current state, empty if there is nothing to show.</summary>
        public static string CurrentText()
        {
            string version = UpdateState.Version;
            if (UpdateState.Downloaded)
                // i18n: main menu line under the game version; {0} is the new mod version; keep the tags
                return L.T("Modomium <color=#E8D5A8>{0}</color> downloaded: installed at the next launch", version);
            if (UpdateState.Downloading && UpdateState.RelaunchRequested)
                // i18n: main menu line under the game version; {0} is the new mod version; keep the tags
                return L.T("Modomium <color=#E8D5A8>{0}</color>: downloading… the game will restart", version);
            if (UpdateState.Downloading)
                // i18n: main menu line under the game version; {0} is the new mod version; keep the tags
                return L.T("Modomium <color=#E8D5A8>{0}</color>: downloading…", version);
            if (UpdateState.Available)  // "→" is missing from the game's font (replaced by a space)
                // i18n: main menu line under the game version; {0} is "installed version » new version", e.g. 1.3.0 » 1.4.0
                return L.T("Modomium {0} available", $"{PluginVersion.Value} » <color=#E8D5A8>{version}</color>");
            return "";
        }

        /// <summary>Puts or updates the line (main thread).</summary>
        public static void Apply(FejdStartup startup, string text)
        {
            if (startup == null || startup.m_versionLabel == null)
                return;
            TMP_Text label = Find(startup.m_versionLabel.transform.parent) ?? Clone(startup.m_versionLabel);
            label.text = text;
            label.gameObject.SetActive(text.Length > 0);
        }

        internal static void Unload()
        {
            if (FejdStartup.instance == null || FejdStartup.instance.m_versionLabel == null)
                return;
            // Immediate: the new plugin puts its own back in the same frame.
            MenuButtons.DestroyNamed(FejdStartup.instance.m_versionLabel.transform.parent, LabelName, immediate: true);
        }

        private static TMP_Text Find(Transform parent)
        {
            foreach (var text in parent.GetComponentsInChildren<TMP_Text>(true))
                if (text.name == LabelName)
                    return text;
            return null;
        }

        private static TMP_Text Clone(TMP_Text template)
        {
            TMP_Text label = Object.Instantiate(template, template.transform.parent);
            label.name = LabelName;
            label.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
            label.richText = true;
            // One row growing to the left from the right edge, like the vanilla label: the template's rect is only as
            // wide as the game version, wrapped the line on three rows over the Merch Store button
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.horizontalAlignment = HorizontalAlignmentOptions.Right;
            var rect = label.GetComponent<RectTransform>();
            var templateRect = template.GetComponent<RectTransform>();
            // Same pivot and anchors as the template: + 0.8 height = just above, a few pixels clear of the Merch Store
            // image (a full height left 3 px at 1920x1080)
            if (rect != null && templateRect != null)
                rect.anchoredPosition = templateRect.anchoredPosition + new Vector2(0f, templateRect.rect.height * 0.8f);
            return label;
        }
    }
}
