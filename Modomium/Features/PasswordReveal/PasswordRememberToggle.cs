using Modomium.I18n;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Modomium.Features.PasswordReveal
{
    /// <summary>
    /// "Remember" checkbox under the password field (a child of the field, like the Show / Hide button, and for the
    /// same reason not a Unity Toggle: a Selectable would steal the field's focus). Square in the field's style, solid
    /// mark when checked, label on the right. The state is read by <see cref="PasswordRevealPatch"/> on submission,
    /// after the dialog has closed: hence the static <see cref="Checked"/>.
    /// </summary>
    internal sealed class PasswordRememberToggle : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const string ObjectName = "Modomium_PasswordRemember";
        private const float Height = 22f;
        private const float Gap = 6f;
        private const float BoxSize = 18f;
        private const float MarkSize = 10f;
        private const float LabelWidth = 200f;
        private static readonly Color s_idle = new Color(1f, 1f, 1f, 0.75f);

        /// <summary>State of the box, valid after <see cref="Setup"/> until the dialog opens again.</summary>
        internal static bool Checked { get; private set; }

        private Image m_mark;
        private TMP_Text m_label;

        /// <summary>Puts the box on the field (a box already there is removed and rebuilt), then sets the requested state.</summary>
        internal static void Setup(TMP_InputField field, bool isChecked)
        {
            Remove(field);
            Checked = isChecked;
            Build(field).Apply();
        }

        /// <summary>Removes the box if it is there.</summary>
        internal static void Remove(TMP_InputField field)
        {
            Transform existing = field.transform.Find(ObjectName);
            if (existing != null)
                Object.Destroy(existing.gameObject);
        }

        private static PasswordRememberToggle Build(TMP_InputField field)
        {
            GameObject go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(PasswordRememberToggle));
            go.transform.SetParent(field.transform, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(0f, -Gap);
            rect.sizeDelta = new Vector2(BoxSize + Gap + LabelWidth, Height);
            Image hit = go.GetComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            PasswordRememberToggle toggle = go.GetComponent<PasswordRememberToggle>();
            RectTransform box = BuildBox(go.transform, field.GetComponent<Image>());
            toggle.m_mark = BuildMark(box, field.textComponent);
            toggle.m_label = BuildLabel(go.transform, field.textComponent);
            return toggle;
        }

        private static RectTransform BuildBox(Transform parent, Image reference)
        {
            GameObject go = new GameObject("box", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(BoxSize, BoxSize);
            PasswordRevealToggle.CopyBackground(reference, go.GetComponent<Image>());
            go.GetComponent<Image>().raycastTarget = false;
            return rect;
        }

        private static Image BuildMark(Transform parent, TMP_Text reference)
        {
            GameObject go = new GameObject("mark", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(MarkSize, MarkSize);
            Image mark = go.GetComponent<Image>();
            mark.color = reference != null ? reference.color : Color.white;
            mark.raycastTarget = false;
            return mark;
        }

        private static TMP_Text BuildLabel(Transform parent, TMP_Text reference)
        {
            TMP_Text label = PasswordRevealToggle.BuildLabel(parent, reference);
            RectTransform rect = label.rectTransform;
            rect.offsetMin = new Vector2(BoxSize + Gap, 0f);
            label.alignment = TextAlignmentOptions.Left;
            return label;
        }

        private void Apply()
        {
            m_mark.enabled = Checked;
            // i18n: checkbox under the server password field: remember the password for this server
            m_label.text = PasswordRevealConfig.Label(PasswordRevealConfig.RememberLabel, L.T("Remember"));
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            Checked = !Checked;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            m_label.color = new Color(m_label.color.r, m_label.color.g, m_label.color.b, 1f);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_label.color = new Color(m_label.color.r, m_label.color.g, m_label.color.b, s_idle.a);
        }
    }
}
