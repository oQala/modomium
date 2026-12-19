using Modomium.I18n;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// Clickable "› Advanced settings" row that shows or hides the group of a section's advanced settings (folded when
    /// created, so each time the window opens). The chevron is a "&gt;" turned a quarter once unfolded: present in
    /// every font, unlike the ▸ ▾ triangles. Grey at rest, label colour on hover; inert while the section is disabled
    /// (<see cref="CanvasGroup.interactable"/>).
    /// </summary>
    internal sealed class AdvancedFold : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const float ArrowWidth = 14f;
        private static readonly Color s_idle = new Color(0.72f, 0.72f, 0.72f, 1f);

        private GameObject m_group;
        private CanvasGroup m_section;
        private TMP_Text m_label;
        private TMP_Text m_arrow;
        private Color m_hover;
        private bool m_open;

        /// <summary>
        /// Creates the row right before <paramref name="group"/> (same parent) and hides that group: call it once the
        /// group's rows are built, so that they initialize (Awake) while it is still active.
        /// </summary>
        public static void Create(GameObject group, TMP_Text sample, float indent, CanvasGroup section)
        {
            var row = new GameObject(ModomiumSettingsWindow.NamePrefix + "AdvancedFold", typeof(RectTransform), typeof(Image));
            row.transform.SetParent(group.transform.parent, false);
            row.transform.SetSiblingIndex(group.transform.GetSiblingIndex());
            row.GetComponent<Image>().color = Color.clear; // catches clicks over the whole width of the row
            row.AddComponent<LayoutElement>().preferredHeight = SettingRows.RowHeight;
            var fold = row.AddComponent<AdvancedFold>();
            fold.m_group = group;
            fold.m_section = section;
            fold.m_hover = sample.color;
            fold.m_arrow = CreateText(sample, row.transform, "Arrow", ">", indent, ArrowWidth, TextAlignmentOptions.Center);
            // i18n: clickable row that unfolds the rarely needed settings of a section
            var title = L.T("Advanced settings");
            fold.m_label = CreateText(sample, row.transform, "Label", title, indent + ArrowWidth + 4f, 300f, TextAlignmentOptions.MidlineLeft);
            fold.SetOpen(false);
            fold.SetColor(s_idle);
        }

        private static TMP_Text CreateText(TMP_Text sample, Transform parent, string name, string text, float x, float width,
            TextAlignmentOptions alignment)
        {
            var clone = Instantiate(sample, parent);
            clone.name = name;
            clone.gameObject.SetActive(true);
            clone.text = text;
            clone.alignment = alignment;
            clone.raycastTarget = false;
            var rect = clone.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, 0f);
            rect.anchoredPosition = new Vector2(x + width / 2f, 0f);
            return clone;
        }

        private bool Interactable => m_section == null || m_section.interactable;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Interactable)
                SetOpen(!m_open);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Interactable)
                SetColor(m_hover);
        }

        public void OnPointerExit(PointerEventData eventData) => SetColor(s_idle);

        private void SetOpen(bool open)
        {
            m_open = open;
            m_arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, open ? -90f : 0f);
            if (m_group == null)
                return;
            m_group.SetActive(open);
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

        private void SetColor(Color color)
        {
            m_label.color = color;
            m_arrow.color = color;
        }
    }
}
