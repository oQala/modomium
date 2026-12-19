using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Value of a window setting at the top left, written again every frame while a key is held, then faded out. Our
    /// own canvas rather than the game's top-left message: its queue shows only one message per second and
    /// <c>MessageHud</c> does not exist in the main menu. The canvas is captured into the headset HUD like the others
    /// (<see cref="UiCapture"/>); created again after a scene change. Callers pass text already translated.
    /// </summary>
    internal static class SettingNote
    {
        private const float HoldSeconds = 2.5f, FadeSeconds = 1f;
        private static GameObject s_root;
        private static TextMeshProUGUI s_text;
        private static float s_shownAt = -100f, s_hold = HoldSeconds;

        /// <param name="hold">Display time (s) before the fade.</param>
        public static void Show(string text, float hold = HoldSeconds)
        {
            if (s_text == null && !Create())
                return;
            s_text.text = text;
            s_text.alpha = 1f;
            s_shownAt = Time.unscaledTime;
            s_hold = hold;
            s_root.SetActive(true);
        }

        /// <summary>Fade, every frame.</summary>
        public static void Tick()
        {
            if (s_text == null || !s_root.activeSelf)
                return;
            float alpha = Mathf.Clamp01(1f - (Time.unscaledTime - s_shownAt - s_hold) / FadeSeconds);
            s_text.alpha = alpha;
            if (alpha <= 0f)
                s_root.SetActive(false);
        }

        public static void Destroy()
        {
            if (s_root != null)
                Object.Destroy(s_root);
            s_root = null;
            s_text = null;
        }

        private static bool Create()
        {
            var reference = ReferenceText();
            if (reference == null)
                return false;
            s_root = new GameObject("Modomium VrWindow note", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = s_root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = s_root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var go = new GameObject("text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(s_root.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(60f, -60f);
            rect.sizeDelta = new Vector2(1800f, 240f);  // test toggles: three lines
            s_text = go.GetComponent<TextMeshProUGUI>();
            s_text.font = reference.font;
            s_text.fontSharedMaterial = reference.fontSharedMaterial;
            s_text.fontSize = 30f;
            s_text.color = new Color(1f, 0.92f, 0.75f);
            s_text.alignment = TextAlignmentOptions.TopLeft;
            s_text.raycastTarget = false;
            return true;
        }

        /// <summary>Font of the game's top-left message, otherwise of any text in the scene.</summary>
        private static TMP_Text ReferenceText()
        {
            if (MessageHud.instance != null && MessageHud.instance.m_messageText != null)
                return MessageHud.instance.m_messageText;
            foreach (var text in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (text.font != null)
                    return text;
            return null;
        }
    }
}
