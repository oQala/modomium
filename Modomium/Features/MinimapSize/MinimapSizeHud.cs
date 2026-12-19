using UnityEngine;

namespace Modomium.Features.MinimapSize
{
    /// <summary>
    /// Shifts the HUD status effect list (Rested, Resting, Shelter… on the same row as the minimap, to its left) to the
    /// left by the width gained by the enlarged map, so that the map does not cover it. The icons are placed relative
    /// to m_statusEffectListRoot (Hud.UpdateStatusEffects), moving the root is enough. Hud may appear after Minimap and
    /// be recreated when the world changes: the original position is stored per instance.
    /// </summary>
    internal static class MinimapSizeHud
    {
        private static Hud s_hud;
        private static Vector2 s_origin;

        /// <summary>
        /// To call every frame: applies the shift as soon as Hud exists and the position differs from the expected one.
        /// <paramref name="appliedScale"/> is the scale the map root had at the start of the frame: if it is not 1 when
        /// the Hud is first met (hot reload without cleanup), the list is already shifted by as much and the origin is
        /// deduced from it.
        /// </summary>
        public static void Ensure(float scale, float mapWidth, float appliedScale)
        {
            Hud hud = Hud.instance;
            if (hud == null || hud.m_statusEffectListRoot == null)
                return;
            RectTransform list = hud.m_statusEffectListRoot;
            if (s_hud != hud)
            {
                s_hud = hud;
                s_origin = list.anchoredPosition - Shift(appliedScale, mapWidth);
                Plugin.Log.LogInfo($"Status effect list: original position {s_origin}, anchors {list.anchorMin}, "
                    + $"minimap {mapWidth} px wide at scale 1");
            }
            Vector2 expected = s_origin + Shift(scale, mapWidth);
            if (list.anchoredPosition != expected)
                list.anchoredPosition = expected;
        }

        /// <summary>Puts the list back at its original position and forgets the instance (disabled, unloaded).</summary>
        public static void Restore()
        {
            if (s_hud != null && s_hud.m_statusEffectListRoot != null)
                s_hud.m_statusEffectListRoot.anchoredPosition = s_origin;
            s_hud = null;
        }

        private static Vector2 Shift(float scale, float mapWidth)
        {
            return new Vector2(-(scale - 1f) * mapWidth, 0f);
        }
    }
}
