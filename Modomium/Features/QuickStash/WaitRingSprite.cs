using UnityEngine;

namespace Modomium.Features.QuickStash
{
    /// <summary>
    /// Ring of a waiting slot: a light arc fading towards its tail, on a full dark ring that keeps it readable on any icon.
    /// Edges antialiased over 1 px. Generated once, shared.
    /// </summary>
    internal static class WaitRingSprite
    {
        private const int Size = 64;
        private const float Radius = 25f, Thickness = 6f, BackdropThickness = 10f, BackdropAlpha = 0.6f;
        /// <summary>Part of the turn the arc covers.</summary>
        private const float Arc = 0.8f;
        private static readonly Color Tint = new Color(1f, 0.86f, 0.55f);

        private static Sprite s_sprite;

        public static Sprite Get()
        {
            if (s_sprite != null) return s_sprite;
            Texture2D texture = Build();
            s_sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            s_sprite.name = texture.name;
            return s_sprite;
        }

        public static void Release()
        {
            if (s_sprite == null) return;
            Object.Destroy(s_sprite.texture);
            Object.Destroy(s_sprite);
            s_sprite = null;
        }

        private static Texture2D Build()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "ModomiumStashWaitRing",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = Pixel(x + 0.5f - Size / 2f, y + 0.5f - Size / 2f);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Position from the centre, y upwards. The arc starts at full strength at the top and fades counterclockwise: it turns clockwise.</summary>
        private static Color Pixel(float x, float y)
        {
            float off = Mathf.Abs(Mathf.Sqrt(x * x + y * y) - Radius);
            float turn = Mathf.Repeat(Mathf.Atan2(-x, y) / (2f * Mathf.PI), 1f);
            float light = Mathf.Clamp01(Thickness / 2f + 0.5f - off) * Mathf.Clamp01(1f - turn / Arc);
            float dark = Mathf.Clamp01(BackdropThickness / 2f + 0.5f - off) * BackdropAlpha;
            float alpha = light + dark * (1f - light);
            float share = alpha > 0f ? light / alpha : 0f;
            return new Color(Tint.r * share, Tint.g * share, Tint.b * share, alpha);
        }
    }
}
