using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Scrolls the window's body when it goes past the allowed height: <c>BodyText</c> is moved into Scroll
    /// (ScrollRect, at its place and size) → Viewport (mask, transparent image receiving wheel and drag); thin draggable
    /// bar on the right (mouse without a wheel, VR pointer). Vanilla only touches the body's text and alignment
    /// (<c>UnifiedPopup.ResetUI</c>), never its place: <see cref="Unwrap"/> puts everything back.
    /// </summary>
    internal static class UpdaterPopupScroll
    {
        private const float BarWidth = 8f;
        private const float BarSpacing = 6f;
        private const float Sensitivity = 300f;  // about ten lines per notch (the Modomium window: 600, twenty)
        private static readonly Color TrackColor = new Color(0f, 0f, 0f, 0.35f);
        private static readonly Color HandleColor = new Color(0.91f, 0.84f, 0.66f, 0.85f);  // the mod's #E8D5A8

        private static GameObject s_root;
        private static TextMeshProUGUI s_body;
        private static Transform s_parent;
        private static int s_siblingIndex;
        private static Vector2 s_anchorMin, s_anchorMax, s_pivot, s_position;

        public static bool IsWrapped => s_root != null && s_body != null;

        /// <summary>Body already at its visible size (sizeDelta set); the text starts again at the top.</summary>
        public static void Wrap(TextMeshProUGUI body)
        {
            Unwrap();
            RectTransform bodyRect = body.rectTransform;
            s_body = body;
            s_parent = bodyRect.parent;
            s_siblingIndex = bodyRect.GetSiblingIndex();
            s_anchorMin = bodyRect.anchorMin;
            s_anchorMax = bodyRect.anchorMax;
            s_pivot = bodyRect.pivot;
            s_position = bodyRect.anchoredPosition;

            s_root = new GameObject("ModomiumScroll", typeof(RectTransform));
            var rootRect = (RectTransform)s_root.transform;
            rootRect.SetParent(s_parent, false);
            rootRect.SetSiblingIndex(s_siblingIndex);
            rootRect.anchorMin = s_anchorMin;
            rootRect.anchorMax = s_anchorMax;
            rootRect.pivot = s_pivot;
            rootRect.anchoredPosition = s_position;
            rootRect.sizeDelta = bodyRect.sizeDelta;

            RectTransform viewport = BuildViewport(rootRect);
            bodyRect.SetParent(viewport, false);
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = Vector2.one;
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.anchoredPosition = Vector2.zero;
            bodyRect.sizeDelta = Vector2.zero;
            Refit();

            var scroll = s_root.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = bodyRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = Sensitivity;
            scroll.verticalScrollbar = BuildScrollbar(rootRect);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        /// <summary>Content height = text height; call it again when the text changes (progress).</summary>
        public static void Refit()
        {
            if (!IsWrapped)
                return;
            RectTransform bodyRect = s_body.rectTransform;
            float height = s_body.GetPreferredValues(bodyRect.rect.width, 0f).y;
            bodyRect.sizeDelta = new Vector2(0f, height);
        }

        /// <summary>Puts the body back at its original place (size: <see cref="UpdaterPopupLayout"/>); no effect otherwise.</summary>
        public static void Unwrap()
        {
            if (s_body != null && s_parent != null)
            {
                RectTransform bodyRect = s_body.rectTransform;
                bodyRect.SetParent(s_parent, false);
                bodyRect.SetSiblingIndex(s_siblingIndex);
                bodyRect.anchorMin = s_anchorMin;
                bodyRect.anchorMax = s_anchorMax;
                bodyRect.pivot = s_pivot;
                bodyRect.anchoredPosition = s_position;
            }
            if (s_root != null)
            {
                s_root.SetActive(false);  // Destroy is deferred: the ScrollRect must not move the body until then
                Object.Destroy(s_root);
            }
            s_root = null;
            s_body = null;
            s_parent = null;
        }

        private static RectTransform BuildViewport(RectTransform root)
        {
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewport.GetComponent<Image>().color = Color.clear;
            var rect = (RectTransform)viewport.transform;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(-(BarWidth + BarSpacing), 0f);
            return rect;
        }

        private static Scrollbar BuildScrollbar(RectTransform root)
        {
            var bar = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            bar.GetComponent<Image>().color = TrackColor;
            var rect = (RectTransform)bar.transform;
            rect.SetParent(root, false);
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(BarWidth, 0f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            var handleImage = handle.GetComponent<Image>();
            handleImage.color = HandleColor;
            var handleRect = (RectTransform)handle.transform;
            handleRect.SetParent(rect, false);
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;

            var scrollbar = bar.GetComponent<Scrollbar>();
            scrollbar.handleRect = handleRect;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };  // the gamepad stays on the buttons
            return scrollbar;
        }
    }
}
