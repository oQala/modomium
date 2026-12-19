using Modomium.I18n;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Modomium.Features.PasswordReveal
{
    /// <summary>
    /// "OK" button under the password field, aligned right (the Remember box takes the left of the same line). A child
    /// of the field and not a Unity Button, for the same reasons as the Show / Hide button. The click does exactly what
    /// Enter does: ZNet.OnPasswordEntered(field text), the path of the vanilla OnInputSubmit listener, so the Postfix of
    /// <see cref="PasswordRevealPatch"/> (remembering) applies too, and an empty password closes nothing.
    /// </summary>
    internal sealed class PasswordOkButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const string ObjectName = "Modomium_PasswordOk";
        private const float Width = 90f;
        private const float Height = 26f;
        /// <summary>Space between the bottom of the field and the top of the button (same value as the Remember box).</summary>
        private const float Gap = 6f;
        private static readonly Color s_idle = new Color(1f, 1f, 1f, 0.75f);

        private TMP_InputField m_field;
        private TMP_Text m_label;

        /// <summary>Puts the button on this field (a button already there is removed and rebuilt) and sets its label.</summary>
        internal static void Setup(TMP_InputField field)
        {
            Remove(field);
            // i18n: button under the server password field, confirms like the Enter key; 90 px wide
            Build(field).m_label.text = PasswordRevealConfig.Label(PasswordRevealConfig.OkLabel, L.T("OK"));
        }

        /// <summary>Removes the button if it is there.</summary>
        internal static void Remove(TMP_InputField field)
        {
            Transform existing = field.transform.Find(ObjectName);
            if (existing != null)
                Object.Destroy(existing.gameObject);
        }

        private static PasswordOkButton Build(TMP_InputField field)
        {
            GameObject go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(PasswordOkButton));
            go.transform.SetParent(field.transform, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(0f, -Gap);
            rect.sizeDelta = new Vector2(Width, Height);
            PasswordRevealToggle.CopyBackground(field.GetComponent<Image>(), go.GetComponent<Image>());

            PasswordOkButton button = go.GetComponent<PasswordOkButton>();
            button.m_field = field;
            button.m_label = PasswordRevealToggle.BuildLabel(go.transform, field.textComponent);
            return button;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            ZNet znet = ZNet.instance;
            // m_tempPasswordRPC is set when the dialog opens and cleared when it closes: without it, nothing to submit.
            if (znet == null || znet.m_tempPasswordRPC == null)
                return;
            znet.OnPasswordEntered(m_field.text);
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
