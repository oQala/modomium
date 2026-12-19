using BepInEx.Configuration;
using Modomium.I18n;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Valheim.SettingsGui;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// Builds rows and headers by cloning the vanilla templates.
    /// Geometry of a template (Accessibility tab, GridLayoutGroup cell): the root is a 0×0 point the control starts
    /// from (toggle centred on it, slider bar 300 px to the right); the label, 300 px wide, hangs on its left (pos −16,
    /// right pivot) and the slider's value text on the right of the bar. A template placed as is under a
    /// VerticalLayoutGroup is stretched to the full width: the label ends up left of the page, the value on the right,
    /// both clipped by the Viewport mask. Hence one full-width container per row, with the control at a fixed x and
    /// the label left-aligned from a given indent (0 for a section title, more for the settings under it).
    /// </summary>
    internal static class SettingRows
    {
        public const float RowHeight = 30f;
        /// <summary>X of the control in the row: the label (+ 16 px gap) fits on its left.</summary>
        private const float ControlX = 400f;
        private const float ControlWidth = 300f;
        private const float ControlHeight = 20f;
        private const float LabelGap = 16f;
        private const float HeaderScale = 1.15f;

        /// <summary>Text, tooltip title and placement of a row.</summary>
        private struct RowText
        {
            public string Text;
            public string TooltipTitle;
            public float Indent;
            public float Height;
        }

        public static SettingRow Create(ConfigEntryBase entry, SettingLabel label, RowTemplates templates, Transform parent,
            float indent)
        {
            var text = new RowText { Text = label.Display, TooltipTitle = L.Lookup(label.Label), Indent = indent, Height = RowHeight };
            if (entry is ConfigEntry<bool> boolEntry)
                return CreateToggle(boolEntry, text, templates, parent, out _);
            if (entry.SettingType == typeof(float) || entry.SettingType == typeof(int))
                return CreateSlider(entry, label, text, templates, parent);
            Plugin.Log.LogWarning($"SettingsMenu: unsupported type for {entry.Definition} ({entry.SettingType.Name})");
            return null;
        }

        /// <summary>
        /// Section title carrying the section's toggle: bold text at header size, toggle at its usual place, tooltip =
        /// title + the setting's description. Restart note in a smaller size.
        /// </summary>
        public static ToggleRow CreateSectionToggle(ConfigEntry<bool> entry, SettingLabel label, string title,
            RowTemplates templates, Transform parent)
        {
            // i18n: section title {0} of a setting that takes effect at the next game start
            var display = label.RestartRequired ? L.T("<b>{0}</b> <size=85%>(requires restart)</size>", title) : $"<b>{title}</b>";
            var text = new RowText { Text = display, TooltipTitle = title, Indent = 0f, Height = HeaderHeight(templates.LabelSample) };
            var row = CreateToggle(entry, text, templates, parent, out var labelText);
            if (labelText != null && templates.LabelSample != null)
            {
                labelText.fontStyle = FontStyles.Normal;
                labelText.fontSize = templates.LabelSample.fontSize * HeaderScale;
            }
            return row;
        }

        /// <summary>Section title without a toggle (section without an "Enabled" setting).</summary>
        public static void CreateHeader(Transform parent, TMP_Text sample, string section, string title)
        {
            if (sample == null)
                return;
            var header = Object.Instantiate(sample, parent);
            header.name = ModomiumSettingsWindow.NamePrefix + "Header." + section;
            header.gameObject.SetActive(true);
            header.text = title;
            header.fontStyle = FontStyles.Bold;
            header.fontSize = sample.fontSize * HeaderScale;
            header.alignment = TextAlignmentOptions.MidlineLeft;
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = HeaderHeight(sample);
        }

        private static float HeaderHeight(TMP_Text sample) => sample == null ? RowHeight : sample.fontSize * HeaderScale + 16f;

        private static ToggleRow CreateToggle(ConfigEntry<bool> entry, RowText text, RowTemplates templates, Transform parent,
            out TMP_Text label)
        {
            var row = Clone(templates.ToggleRow, parent, entry, text, templates.Tooltip, out label);
            var toggle = row.GetComponentInChildren<Toggle>(true);
            if (toggle != null)
                return new ToggleRow(entry, toggle);
            Plugin.Log.LogWarning($"SettingsMenu: no Toggle in the clone of \"{templates.ToggleRow.name}\"");
            return null;
        }

        private static SettingRow CreateSlider(ConfigEntryBase entry, SettingLabel label, RowText text, RowTemplates templates,
            Transform parent)
        {
            var row = Clone(templates.SliderRow, parent, entry, text, templates.Tooltip, out _);
            var slider = row.GetComponentInChildren<Slider>(true);
            if (slider == null)
            {
                Plugin.Log.LogWarning($"SettingsMenu: no Slider in the clone of \"{templates.SliderRow.name}\"");
                return null;
            }
            if (label.LivePreview)
                slider.gameObject.AddComponent<SliderPeek>();
            return new SliderRow(entry, slider, FindOrCreateValueText(row.transform, templates));
        }

        /// <summary>Row container (full width, fixed height) holding the template's clone at <see cref="ControlX"/>.</summary>
        private static GameObject Clone(GameObject template, Transform parent, ConfigEntryBase entry, RowText text,
            GameObject tooltipPanel, out TMP_Text label)
        {
            var row = new GameObject(ModomiumSettingsWindow.NamePrefix + entry.Definition.Section + "." + entry.Definition.Key,
                typeof(RectTransform));
            row.transform.SetParent(parent, false);
            row.AddComponent<LayoutElement>().preferredHeight = text.Height;

            var control = Object.Instantiate(template, row.transform);
            control.SetActive(true);
            PlaceControl((RectTransform)control.transform);
            label = RowTemplates.FindLabel(control.transform);
            if (label != null)
            {
                label.text = text.Text;
                PlaceLabel(label, text.Indent);
            }
            AttachTooltip(control, text.TooltipTitle, entry, tooltipPanel);
            return row;
        }

        /// <summary>
        /// Vanilla tooltip: the clone still points (m_tooltip) at the panel of the Accessibility page, inactive; it is
        /// redirected to our copy of the panel. Sliders have none in the prefab: one is added.
        /// </summary>
        private static void AttachTooltip(GameObject control, string title, ConfigEntryBase entry, GameObject panel)
        {
            if (panel == null)
                return;
            var tooltip = control.GetComponent<SettingsTooltip>() ?? control.AddComponent<SettingsTooltip>();
            tooltip.m_tooltip = panel;
            tooltip.SetTexts(title, L.Lookup(entry.Description.Description));
        }

        private static void PlaceControl(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(ControlX, 0f);
            rect.sizeDelta = new Vector2(ControlWidth, ControlHeight);
        }

        /// <summary>
        /// Label left-aligned from <paramref name="indent"/> (from the row's left edge) to 16 px before the control,
        /// full height. It is a child of the control, hence coordinates relative to the control's left edge.
        /// </summary>
        private static void PlaceLabel(TMP_Text label, float indent)
        {
            label.alignment = TextAlignmentOptions.MidlineLeft;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(indent - ControlX, 0f);
            rect.sizeDelta = new Vector2(ControlX - LabelGap - indent, 0f);
        }

        /// <summary>Value text of the slider: the template's, otherwise one created right of the bar.</summary>
        private static TMP_Text FindOrCreateValueText(Transform row, RowTemplates templates)
        {
            var control = row.GetChild(0);
            if (templates.SliderValuePath != null)
            {
                var found = control.Find(templates.SliderValuePath);
                if (found != null && found.GetComponent<TMP_Text>() is TMP_Text text)
                    return text;
            }
            var label = RowTemplates.FindLabel(control);
            foreach (var t in control.GetComponentsInChildren<TMP_Text>(true))
                if (t != label)
                    return t;
            if (label == null)
                return null;
            var value = Object.Instantiate(label, control);
            value.name = "Value";
            value.alignment = TextAlignmentOptions.MidlineLeft;
            var rect = value.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(10f, 0f);
            rect.sizeDelta = new Vector2(90f, ControlHeight);
            return value;
        }
    }
}
