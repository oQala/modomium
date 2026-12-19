using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.VrWindow
{
    /// <summary>Software cursor (white arrow with a black border, drawn at load time) on a canvas of the captured HUD,
    /// above everything: the hardware cursor does not show in the headset.</summary>
    internal static class CursorSprite
    {
        private const int Size = 32, Margin = 2;

        public static RectTransform Create(Transform parent, Camera camera)
        {
            var go = new GameObject("Modomium VrWindow cursor");
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = short.MaxValue;
            var image = new GameObject("arrow").AddComponent<RawImage>();
            image.gameObject.layer = go.layer;
            image.transform.SetParent(go.transform, false);
            image.texture = Arrow();
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.pivot = new Vector2((float)Margin / Size, 1f - (float)Margin / Size);  // on the tip
            rect.sizeDelta = new Vector2(Size, Size);
            return rect;
        }

        private static Texture2D Arrow()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int row = Size - 1 - y;  // row 0 = top of the arrow
                    pixels[y * Size + x] = Inside(x, row, 0) ? new Color32(255, 255, 255, 255)
                        : Inside(x, row, 2) ? new Color32(0, 0, 0, 255) : new Color32(0, 0, 0, 0);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        /// <summary>Arrow: triangle with its tip at (Margin, Margin) and a vertical left edge, widened by
        /// <paramref name="grow"/> pixels for the border.</summary>
        private static bool Inside(int x, int row, int grow)
        {
            int ax = x - Margin, ar = row - Margin;
            return ar >= -grow && ar <= 22 + grow && ax >= -grow && ax <= ar * 0.62 + grow;
        }
    }
}
