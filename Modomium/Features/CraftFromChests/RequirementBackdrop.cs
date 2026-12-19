using System.Collections.Generic;
using Modomium.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Rounded semi-transparent black backdrop behind the "required (total)" number of an ingredient row, to stay readable
    /// over light icons. A sibling <c>Image</c> inserted just before the text (a child would be drawn over it), resized on
    /// every pass to the text's preferred width (the vanilla rectangle is sized for a single number, overflowing). The
    /// objects created live in the instantiated prefab: destroyed by <see cref="Unload"/>.
    /// </summary>
    internal static class RequirementBackdrop
    {
        private const string Name = "ModomiumBackdrop";
        private const int Radius = 4;
        private const float PaddingY = 2f;
        private static readonly Vector3 Offset = new Vector3(0f, -2f, 0f);
        private static readonly Color Tint = new Color(0f, 0f, 0f, 0.68f);

        private static readonly List<GameObject> s_created = new List<GameObject>();

        /// <summary>Band over the whole width of the slot, at the height of the rendered text (independent of the overflow).</summary>
        public static void Fit(TMP_Text text)
        {
            Image backdrop = Find(text.transform) ?? Create(text);
            text.ForceMeshUpdate();
            Bounds bounds = text.textBounds;
            var rect = backdrop.rectTransform;
            var cell = (RectTransform)text.rectTransform.parent;
            float y = text.rectTransform.localPosition.y + bounds.center.y + Offset.y;
            rect.localPosition = new Vector3(cell.rect.center.x, y, 0f);
            rect.sizeDelta = new Vector2(cell.rect.width, bounds.size.y + PaddingY * 2f);
        }

        private static Image Find(Transform text)
        {
            Transform parent = text.parent;
            int index = text.GetSiblingIndex();
            if (index == 0) return null;
            Transform previous = parent.GetChild(index - 1);
            return previous.name == Name ? previous.GetComponent<Image>() : null;
        }

        private static Image Create(TMP_Text text)
        {
            var go = new GameObject(Name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(text.transform.parent, false);
            rect.SetSiblingIndex(text.transform.GetSiblingIndex());
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            Image image = go.GetComponent<Image>();
            image.sprite = RoundedSprite.Get(Radius);
            image.type = Image.Type.Sliced;
            image.color = Tint;
            image.raycastTarget = false;
            s_created.Add(go);
            return image;
        }

        /// <summary>Hot reload: removes the backdrops added to ingredient rows.</summary>
        public static void Unload()
        {
            foreach (var go in s_created)
                if (go != null) Object.Destroy(go);
            s_created.Clear();
        }
    }
}
