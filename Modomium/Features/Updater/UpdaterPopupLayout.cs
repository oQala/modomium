using TMPro;
using UnityEngine;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Enlarges the <c>UnifiedPopup</c> window while it shows the changelog. Measured in game: body <c>BodyText</c>
    /// stretched in width, fixed height 140, centered in <c>Popup</c> (400×300, centered, not stretched) under a
    /// full-screen <c>PopupBlockingBackground</c>. Body font size fixed (the prefab shrinks it to make the text fit),
    /// panel width × <c>PopupScale</c>, body height = preferred height of the text measured at that width, panel raised
    /// by as much (header + buttons chrome constant), capped at 90% of the canvas (the body then scrolls:
    /// <see cref="UpdaterPopupScroll"/>). The instance is a singleton reused by vanilla windows: everything is restored
    /// before the <c>Pop()</c>.
    /// </summary>
    internal static class UpdaterPopupLayout
    {
        private const float BodyMargin = 8f;
        private const float MaxCanvasShare = 0.9f;

        private static TextMeshProUGUI s_body;
        private static RectTransform s_panel;
        private static bool s_autoSizing;
        private static float s_fontSize;
        private static TextOverflowModes s_overflow;
        private static Vector2 s_bodySize, s_panelSize;

        public static bool IsApplied => s_panel != null;

        /// <summary>Call it right after the <c>Push</c> of our window (text set).</summary>
        public static void Apply()
        {
            UnifiedPopup popup = UnifiedPopup.instance;
            if (popup == null || popup.bodyText == null)
                return;
            if (s_panel != null || s_body != null)
                Restore();  // previous window taken away without an answer
            RectTransform panel = FindPanel(popup);
            if (panel == null)
                return;
            s_body = popup.bodyText;
            s_panel = panel;
            s_autoSizing = s_body.enableAutoSizing;
            s_fontSize = s_body.fontSize;
            s_overflow = s_body.overflowMode;
            s_bodySize = s_body.rectTransform.sizeDelta;
            s_panelSize = panel.sizeDelta;
            Resize(s_body, panel);
        }

        /// <summary>Puts back everything touched; no effect if nothing was (destroyed objects ignored).</summary>
        public static void Restore()
        {
            UpdaterPopupScroll.Unwrap();
            if (s_body != null)
            {
                s_body.enableAutoSizing = s_autoSizing;
                s_body.fontSize = s_fontSize;
                s_body.overflowMode = s_overflow;
                s_body.rectTransform.sizeDelta = s_bodySize;
            }
            if (s_panel != null)
                s_panel.sizeDelta = s_panelSize;
            s_body = null;
            s_panel = null;
        }

        /// <summary>First ancestor of the body not stretched on either axis ("Popup"), at most <c>popupUIParent</c>.</summary>
        private static RectTransform FindPanel(UnifiedPopup popup)
        {
            for (Transform t = popup.bodyText.transform.parent; t != null; t = t.parent)
            {
                if (t is RectTransform rect && !Stretched(rect, 0) && !Stretched(rect, 1))
                    return rect;
                if (popup.popupUIParent != null && t == popup.popupUIParent.transform)
                    break;
            }
            Plugin.Log.LogWarning("Updater: window panel not found, vanilla size kept");
            return null;
        }

        private static bool Stretched(RectTransform rect, int axis)
        {
            return !Mathf.Approximately(rect.anchorMin[axis], rect.anchorMax[axis]);
        }

        private static void Resize(TextMeshProUGUI body, RectTransform panel)
        {
            body.enableAutoSizing = false;
            body.fontSize = UpdaterConfig.PopupFontSize.Value;
            // Width first: the preferred height depends on line wrapping at the final width.
            panel.sizeDelta = new Vector2(s_panelSize.x * UpdaterConfig.PopupScale.Value, s_panelSize.y);
            body.ForceMeshUpdate();
            float chrome = s_panelSize.y - body.rectTransform.rect.height;
            float wanted = body.preferredHeight + BodyMargin;
            float maxPanel = CanvasHeight(panel) * MaxCanvasShare;
            float bodyHeight = Mathf.Min(wanted, maxPanel - chrome);
            body.rectTransform.sizeDelta = new Vector2(s_bodySize.x, bodyHeight);
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, chrome + bodyHeight);
            if (bodyHeight < wanted)
            {
                body.overflowMode = TextOverflowModes.Overflow;
                UpdaterPopupScroll.Wrap(body);
            }
        }

        private static float CanvasHeight(RectTransform panel)
        {
            Canvas canvas = panel.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            return root != null ? root.rect.height : Screen.height;
        }
    }
}
