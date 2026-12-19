using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.DarkPrepTable
{
    /// <summary>
    /// Copy of a Food Preparation Table atlas where only the wood area is darkened: the props on the table (utensils,
    /// food, jars) share the wood's mesh, material and atlas.
    /// </summary>
    internal sealed class WoodTexture
    {
        // 128 × 128 atlas of preptable_d and preptable_broken_d (same layout), in fractions of the size, origin at the
        // bottom left (like UVs). The wood is the large area on the left, in two rectangles (wider at the bottom); the
        // props take rectangles on the right and at the top left. A dark semi-transparent border separates wood and props
        // above and to the right of the upper rectangle, not to the right of the lower one (the jars touch the wood at
        // x = 73 px). No extension into the border: its tint (~0.33) is already close to the darkened wood, filtering
        // makes no light line; the left and bottom edges are those of the atlas.
        private static readonly Rect UpperWood = new Rect(0f, 51f / 128f, 63f / 128f, 68f / 128f); // x 0-62, y 51-118 px
        private static readonly Rect LowerWood = new Rect(0f, 0f, 73f / 128f, 51f / 128f);         // x 0-72, y 0-50 px

        /// <summary>Mean colour (sRGB) of the wood area per atlas: safeguard against an atlas changed by a game update
        /// (measured on version 1.0.15).</summary>
        private static readonly Dictionary<string, Color> ExpectedWood = new Dictionary<string, Color>
        {
            { "preptable_d", new Color(0.650f, 0.515f, 0.401f) },
            { "preptable_broken_d", new Color(0.382f, 0.350f, 0.250f) },
        };
        private const float Tolerance = 0.08f;
        private static readonly HashSet<string> s_warned = new HashSet<string>();

        public Texture2D Copy { get; }
        private readonly Color32[] m_base;
        private readonly Color32[] m_pixels;
        private readonly RectInt[] m_zone;

        private WoodTexture(Texture2D source, Color32[] pixels, RectInt[] zone)
        {
            m_base = pixels;
            m_pixels = (Color32[])pixels.Clone();
            m_zone = zone;
            Copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, source.mipmapCount > 1, false)
            {
                name = source.name + " (Modomium dark)",
                filterMode = source.filterMode,
                wrapModeU = source.wrapModeU,
                wrapModeV = source.wrapModeV,
                anisoLevel = source.anisoLevel,
                mipMapBias = source.mipMapBias,
            };
        }

        /// <summary>Null (with a warning, once per atlas) if the atlas does not have the expected layout.</summary>
        public static WoodTexture Create(Texture2D source)
        {
            Color32[] pixels = ReadPixels(source);
            RectInt[] zone = { ToPixels(UpperWood, source), ToPixels(LowerWood, source) };
            string problem = Check(source, pixels, zone);
            if (problem == null)
                return new WoodTexture(source, pixels, zone);
            if (s_warned.Add(source.name))
                Plugin.Log.LogWarning($"DarkPrepTable: atlas {source.name} not recognised ({problem}), table left light " +
                                      "(game update?)");
            return null;
        }

        /// <summary>Recomputes the copy: wood area resaturated then darkened, the rest unchanged.</summary>
        public void Apply(float brightness, float saturation)
        {
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            int width = Copy.width;
            foreach (RectInt r in m_zone)
                for (int y = r.yMin; y < r.yMax; y++)
                    for (int x = r.xMin; x < r.xMax; x++)
                        m_pixels[y * width + x] = Darken(m_base[y * width + x], brightness, saturation, linear);
            Copy.SetPixels32(m_pixels);
            Copy.Apply(true);
        }

        public void Destroy() => Object.Destroy(Copy);

        /// <summary>Saturation around the luminance (Rec. 709) then multiplication by <paramref name="k"/>, in linear
        /// space if rendering is linear (like a <c>_Color</c> tint), clamped to 0-1.</summary>
        private static Color32 Darken(Color32 pixel, float k, float saturation, bool linear)
        {
            Color c = pixel;
            Color work = linear ? c.linear : c;
            float luminance = 0.2126f * work.r + 0.7152f * work.g + 0.0722f * work.b;
            Color dark = new Color(
                Mathf.Clamp01((luminance + (work.r - luminance) * saturation) * k),
                Mathf.Clamp01((luminance + (work.g - luminance) * saturation) * k),
                Mathf.Clamp01((luminance + (work.b - luminance) * saturation) * k));
            dark = linear ? dark.gamma : dark;
            dark.a = c.a;
            return dark;
        }

        private static string Check(Texture2D source, Color32[] pixels, RectInt[] zone)
        {
            if (!ExpectedWood.TryGetValue(source.name, out Color expected))
                return "unexpected name";
            if (source.width != source.height)
                return $"size {source.width} × {source.height} instead of a square";
            Color mean = MeanColor(pixels, source.width, zone);
            if (Mathf.Abs(mean.r - expected.r) > Tolerance || Mathf.Abs(mean.g - expected.g) > Tolerance ||
                Mathf.Abs(mean.b - expected.b) > Tolerance)
                return $"mean wood colour {mean.r:F2} {mean.g:F2} {mean.b:F2} instead of " +
                       $"{expected.r:F2} {expected.g:F2} {expected.b:F2}";
            return null;
        }

        private static Color MeanColor(Color32[] pixels, int width, RectInt[] zone)
        {
            Color sum = Color.clear;
            int count = 0;
            foreach (RectInt r in zone)
                for (int y = r.yMin; y < r.yMax; y++)
                    for (int x = r.xMin; x < r.xMax; x++, count++)
                        sum += pixels[y * width + x];
            return sum / Mathf.Max(count, 1);
        }

        private static RectInt ToPixels(Rect fraction, Texture2D texture)
            => new RectInt(Mathf.RoundToInt(fraction.x * texture.width), Mathf.RoundToInt(fraction.y * texture.height),
                Mathf.RoundToInt(fraction.width * texture.width), Mathf.RoundToInt(fraction.height * texture.height));

        /// <summary>Atlas not readable by the CPU: copy through the GPU (original sRGB bytes), real size of the texture.</summary>
        private static Color32[] ReadPixels(Texture2D source)
        {
            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] pixels = readable.GetPixels32();
            Object.Destroy(readable);
            return pixels;
        }
    }
}
