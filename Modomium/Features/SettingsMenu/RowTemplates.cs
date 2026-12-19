using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Valheim.SettingsGui;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// Vanilla rows cloned to keep the game's style: a toggle row and a slider row of the Accessibility tab (publicized
    /// serialized fields, more reliable than object names).
    /// </summary>
    internal sealed class RowTemplates
    {
        public GameObject ToggleRow;
        public GameObject SliderRow;
        /// <summary>Path of the value text in <see cref="SliderRow"/>, null if it is elsewhere.</summary>
        public string SliderValuePath;
        /// <summary>Reference text (font, material) for the section headers.</summary>
        public TMP_Text LabelSample;
        /// <summary>Tooltip panel (copy of the Accessibility page's, last child of the window), null if missing.</summary>
        public GameObject Tooltip;
        /// <summary>Vanilla vertical scrollbar to clone, null if missing.</summary>
        public Scrollbar Scrollbar;

        public static RowTemplates FromVanilla(Settings settings)
        {
            var page = settings.GetComponentInChildren<AccessibilitySettings>(true);
            if (page == null)
            {
                Plugin.Log.LogWarning("SettingsMenu: Accessibility tab not found in the Settings prefab");
                return null;
            }
            if (page.m_toggleRun == null || page.m_guiScaleSlider == null)
            {
                Plugin.Log.LogWarning("SettingsMenu: m_toggleRun or m_guiScaleSlider missing in AccessibilitySettings");
                return null;
            }
            var t = new RowTemplates
            {
                ToggleRow = ClimbToRow(page.m_toggleRun.transform, page.transform),
                SliderRow = ClimbToRow(page.m_guiScaleSlider.transform, page.transform),
            };
            t.SliderValuePath = page.m_guiScaleText == null ? null : RelativePath(page.m_guiScaleText.transform, t.SliderRow.transform);
            t.LabelSample = FindLabel(t.ToggleRow.transform);
            if (t.LabelSample == null)
                Plugin.Log.LogWarning($"SettingsMenu: no TMP_Text in the toggle row \"{t.ToggleRow.name}\"");
            t.Tooltip = CloneTooltipPanel(page.transform, settings.transform);
            t.Scrollbar = FindScrollbar(settings);
            return t;
        }

        /// <summary>Scrollbar of the Graphics page's list, otherwise the one of its resolution list (inactive dialog).</summary>
        private static Scrollbar FindScrollbar(Settings settings)
        {
            var graphics = settings.GetComponentInChildren<GraphicsSettings>(true);
            if (graphics == null)
            {
                Plugin.Log.LogWarning("SettingsMenu: Graphics tab not found, pages without a scrollbar");
                return null;
            }
            var list = graphics.m_settingsListScrollRectEnsureVisible == null
                ? null : graphics.m_settingsListScrollRectEnsureVisible.GetComponent<ScrollRect>();
            var fromList = list != null && list.verticalScrollbar != null;
            var bar = fromList ? list.verticalScrollbar : graphics.m_resolutionListScroll;
            if (bar == null)
                Plugin.Log.LogWarning("SettingsMenu: no scrollbar in GraphicsSettings, pages without a scrollbar");
            else if (SettingsMenuConfig.DumpHierarchy.Value)
                Plugin.Log.LogInfo($"SettingsMenu: template scrollbar \"{bar.name}\" ({(fromList ? "list" : "resolutions")})");
            return bar;
        }

        /// <summary>
        /// The page's "SettingsTooltip" panel, copied as the window's last child: above the pages, but also above the tab
        /// bar, drawn after them. Copied in place first, then moved with its size on screen kept (the game places it in
        /// world coordinates).
        /// </summary>
        private static GameObject CloneTooltipPanel(Transform page, Transform window)
        {
            var panel = page.Find("SettingsTooltip");
            if (panel == null)
            {
                Plugin.Log.LogWarning("SettingsMenu: no SettingsTooltip panel on the Accessibility page, no tooltips");
                return null;
            }
            var clone = Object.Instantiate(panel.gameObject, page.parent);
            clone.name = ModomiumSettingsWindow.NamePrefix + "SettingsTooltip";
            clone.SetActive(false);
            clone.transform.SetParent(window, true);
            clone.transform.SetAsLastSibling();
            return clone;
        }

        /// <summary>Climbs from the control to its "row": the highest ancestor (below the page) holding a single control.</summary>
        private static GameObject ClimbToRow(Transform control, Transform page)
        {
            var row = control;
            while (row.parent != null && row.parent != page
                   && row.parent.GetComponentsInChildren<Selectable>(true).Length == 1)
                row = row.parent;
            return row.gameObject;
        }

        private static string RelativePath(Transform target, Transform root)
        {
            var path = "";
            for (var t = target; t != null; t = t.parent)
            {
                if (t == root)
                    return path;
                path = path.Length == 0 ? t.name : t.name + "/" + path;
            }
            return null;
        }

        /// <summary>The "Label" TMP_Text of a row, otherwise the first one found.</summary>
        public static TMP_Text FindLabel(Transform row)
        {
            var texts = row.GetComponentsInChildren<TMP_Text>(true);
            foreach (var text in texts)
                if (text.name.ToLowerInvariant().Contains("label"))
                    return text;
            return texts.Length > 0 ? texts[0] : null;
        }
    }
}
