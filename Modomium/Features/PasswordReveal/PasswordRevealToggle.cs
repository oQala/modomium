using Modomium.I18n;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Modomium.Features.PasswordReveal
{
    /// <summary>
    /// "Show / Hide" button inside the right edge of the password field (the text area of the field shrinks
    /// accordingly). Deliberately not a Unity Button: a Selectable would take the selection on click, which deactivates
    /// the field (focus lost, onEndEdit); here the click goes up to the field for the selection and stops on this
    /// component for the action. Background and font copied from the field itself to keep the game's style.
    /// </summary>
    internal sealed class PasswordRevealToggle : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const string ObjectName = "Modomium_PasswordReveal";
        private const float Width = 90f;
        private const float Margin = 4f;
        private static readonly Color s_idle = new Color(1f, 1f, 1f, 0.75f);

        /// <summary>Vanilla content type of the field, captured on the first setup to give it back on removal.</summary>
        private static TMP_InputField.ContentType? s_vanillaContentType;

        private TMP_InputField m_field;
        private TMP_Text m_label;

        /// <summary>
        /// Puts the button on this field and applies the wanted state. A button already there (previous assembly after a
        /// hot reload: its component is no longer of the expected type) is removed and rebuilt.
        /// </summary>
        internal static void Setup(TMP_InputField field)
        {
            Remove(field);
            Build(field).Apply();
        }

        /// <summary>Removes the button if it is there and gives the field back its vanilla text area and content type.</summary>
        internal static void Remove(TMP_InputField field)
        {
            Transform existing = field.transform.Find(ObjectName);
            if (existing == null)
                return;
            Object.Destroy(existing.gameObject);
            if (field.textViewport != null)
                field.textViewport.offsetMax += new Vector2(Width + Margin, 0f);
            if (s_vanillaContentType.HasValue)
            {
                field.contentType = s_vanillaContentType.Value;
                field.ForceLabelUpdate();
            }
        }

        private static PasswordRevealToggle Build(TMP_InputField field)
        {
            s_vanillaContentType ??= field.contentType;
            GameObject go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(PasswordRevealToggle));
            go.transform.SetParent(field.transform, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-Margin, 0f);
            rect.sizeDelta = new Vector2(Width, -2f * Margin);
            CopyBackground(field.GetComponent<Image>(), go.GetComponent<Image>());
            if (field.textViewport != null)
                field.textViewport.offsetMax += new Vector2(-(Width + Margin), 0f);

            PasswordRevealToggle toggle = go.GetComponent<PasswordRevealToggle>();
            toggle.m_field = field;
            toggle.m_label = BuildLabel(go.transform, field.textComponent);
            return toggle;
        }

        internal static void CopyBackground(Image source, Image target)
        {
            target.raycastTarget = true;
            if (source == null)
            {
                target.color = new Color(0f, 0f, 0f, 0.5f);
                return;
            }
            target.sprite = source.sprite;
            target.type = source.type;
            target.material = source.material;
            target.color = source.color;
        }

        /// <summary>Centered label covering the parent, font and color of the field (dimmed), shared with the Remember box.</summary>
        internal static TMP_Text BuildLabel(Transform parent, TMP_Text reference)
        {
            GameObject go = new GameObject("label", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
            if (reference != null)
            {
                label.font = reference.font;
                label.fontSharedMaterial = reference.fontSharedMaterial;
                label.fontSize = reference.fontSize;
                label.color = reference.color;
            }
            label.alignment = TextAlignmentOptions.Center;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.color *= s_idle;
            return label;
        }

        /// <summary>Matches the field (hidden / clear text) and the label to the config.</summary>
        private void Apply()
        {
            bool show = PasswordRevealConfig.ShowPassword.Value;
            m_field.contentType = show ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            m_field.ForceLabelUpdate();
            // i18n: button inside the right edge of the server password field, 90 px wide; hides the typed password
            string hide = L.T("Hide");
            // i18n: same button while the password is hidden; shows the typed password
            string reveal = L.T("Show");
            m_label.text = show ? PasswordRevealConfig.Label(PasswordRevealConfig.HideLabel, hide)
                : PasswordRevealConfig.Label(PasswordRevealConfig.ShowLabel, reveal);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            PasswordRevealConfig.ShowPassword.Value = !PasswordRevealConfig.ShowPassword.Value;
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
