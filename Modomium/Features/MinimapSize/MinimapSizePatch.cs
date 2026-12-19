using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.MinimapSize
{
    /// <summary>
    /// Shift + map zoom keys (MapZoomIn / MapZoomOut actions, numpad + / - by default) changes the scale (localScale)
    /// of the small map root, repeating while the key is held (KeyRepeat). The saved value is applied again as soon as
    /// the root exists (loading, world change). Terrain per pixel is kept: the small map shows uvRect = SmallZoom
    /// (Minimap.CenterMap), so SmallZoom follows the scale, and m_minZoom is lowered / raised as much in Small mode to
    /// stay reachable. These actions also trigger the vanilla zoom (UpdateMap) on the frame of the press: the Prefix
    /// stores SmallZoom, the Postfix restores it on that frame only (not on repeats).
    /// The map icons keep their vanilla size (MinimapSizeIcons) and the HUD status effect list is pushed to the left
    /// of the enlarged map (MinimapSizeHud).
    /// Everything is restored by <see cref="Restore"/> (setting disabled in game, hot unload).
    /// </summary>
    [HarmonyPatch(typeof(Minimap), nameof(Minimap.Update), new System.Type[0])]
    internal static class MinimapSizePatch
    {
        /// <summary>Game values before modification, stored per Minimap instance (recreated when the world changes).</summary>
        private struct Vanilla
        {
            public float MinZoom;
            public float PinSize;
            /// <summary>False if the root was already modified when first met: original pivot unknown.</summary>
            public bool PivotKnown;
            public Vector2 Pivot;
            public Vector2 AnchoredPosition;
        }

        /// <summary>Prefab value (field initialiser), only source if the root was already modified when met.</summary>
        private const float PrefabMinZoom = 0.01f;

        private static readonly KeyRepeat s_zoomIn = new KeyRepeat("MapZoomIn");
        private static readonly KeyRepeat s_zoomOut = new KeyRepeat("MapZoomOut");
        private static float s_zoomBeforeUpdate;
        private static Minimap s_vanillaInstance;
        private static Vanilla s_vanilla;

        private static void Prefix(Minimap __instance)
        {
            s_zoomBeforeUpdate = __instance.SmallZoom;
        }

        private static void Postfix(Minimap __instance)
        {
            if (!MinimapSizeConfig.Enabled.Value)
            {
                if (s_vanillaInstance == __instance)
                    Restore();
                return;
            }
            RectTransform root = SmallRoot(__instance);
            if (root == null)
                return;
            Vanilla vanilla = RememberVanilla(__instance, root);
            float appliedScale = root.localScale.x;

            bool resizing = __instance.m_mode == Minimap.MapMode.Small && ShiftHeld() && CanResize();
            int direction = (s_zoomIn.Step(resizing) ? 1 : 0) - (s_zoomOut.Step(resizing) ? 1 : 0);
            if (resizing && (s_zoomIn.PressedThisFrame || s_zoomOut.PressedThisFrame))
                __instance.SmallZoom = s_zoomBeforeUpdate;
            if (direction != 0)
                StepScale(direction);

            float scale = MinimapSizeConfig.Scale.Value;
            if (!Mathf.Approximately(appliedScale, scale))
                Apply(__instance, root, scale, vanilla.PinSize);
            UpdateMinZoom(__instance, scale, vanilla.MinZoom);
            MinimapSizeHud.Ensure(scale, root.rect.width, appliedScale);
        }

        /// <summary>
        /// Puts the minimap and the HUD back in the stored vanilla state (scale, zoom, pivot, icons, status effect list)
        /// and forgets the instance. No effect if nothing was touched or if Minimap no longer exists.
        /// Called when the setting is disabled in game and by <see cref="Unload"/>.
        /// </summary>
        public static void Restore()
        {
            Minimap map = Minimap.instance;
            if (map != null && s_vanillaInstance == map)
                RestoreMap(map, SmallRoot(map));
            s_vanillaInstance = null;
            MinimapSizeHud.Restore();
        }

        /// <summary>Plugin unloaded (hot reload): gives the scene back vanilla.</summary>
        internal static void Unload() => Restore();

        private static void RestoreMap(Minimap map, RectTransform root)
        {
            map.m_minZoom = s_vanilla.MinZoom;
            MinimapSizeIcons.Apply(map, 1f, s_vanilla.PinSize);
            if (root == null)
                return;
            float scale = root.localScale.x;
            root.localScale = Vector3.one;
            if (scale > 0f)
                map.SmallZoom /= scale;
            if (s_vanilla.PivotKnown)
            {
                root.pivot = s_vanilla.Pivot;
                root.anchoredPosition = s_vanilla.AnchoredPosition;
            }
        }

        private static RectTransform SmallRoot(Minimap map)
        {
            return map.m_smallRoot == null ? null : map.m_smallRoot.GetComponent<RectTransform>();
        }

        private static void StepScale(int direction)
        {
            float scale = MinimapSizeConfig.Scale.Value + direction * MinimapSizeConfig.Step.Value;
            scale = Mathf.Clamp(scale, MinimapSizeConfig.MinScale, MinimapSizeConfig.MaxScale);
            MinimapSizeConfig.Scale.Value = Mathf.Round(scale * 100f) / 100f;
        }

        private static bool ShiftHeld()
        {
            return ZInput.GetKey(KeyCode.LeftShift) || ZInput.GetKey(KeyCode.RightShift);
        }

        /// <summary>Same guards as Minimap.Update for its own shortcuts (chat, console, menu, inventory…).</summary>
        private static bool CanResize()
        {
            return (Chat.instance == null || !Chat.instance.HasFocus())
                && !Console.IsVisible()
                && !TextInput.IsVisible()
                && !Menu.IsActive()
                && !InventoryGui.IsVisible()
                && !Minimap.InTextInput();
        }

        /// <summary>
        /// Changes the frame's scale, adjusts SmallZoom by the same ratio (same terrain per pixel) and compensates the
        /// icons. Also called when the root is created (loading, world change) if the saved scale is not 1.
        /// </summary>
        private static void Apply(Minimap map, RectTransform root, float scale, float vanillaPinSize)
        {
            AnchorPivotToCorner(root);
            float ratio = scale / root.localScale.x;
            root.localScale = new Vector3(scale, scale, 1f);
            map.m_minZoom = MinimapSizeConfig.MinZoom.Value * scale;
            map.SmallZoom *= ratio;
            MinimapSizeIcons.Apply(map, scale, vanillaPinSize);
        }

        /// <summary>
        /// m_minZoom also bounds LargeZoom: the configured bound (MinZoom, scaled) only applies in Small mode, to leave
        /// the large map vanilla.
        /// </summary>
        private static void UpdateMinZoom(Minimap map, float scale, float vanillaMinZoom)
        {
            map.m_minZoom = map.m_mode == Minimap.MapMode.Small ? MinimapSizeConfig.MinZoom.Value * scale : vanillaMinZoom;
        }

        /// <summary>
        /// Stores the vanilla values when the instance is first met. If the root is already scaled (hot reload without
        /// cleanup by the old version), the values read are already modified: pin size found by the inverse
        /// computation, m_minZoom taken from the prefab, pivot unknown.
        /// </summary>
        private static Vanilla RememberVanilla(Minimap map, RectTransform root)
        {
            if (s_vanillaInstance == map)
                return s_vanilla;
            s_vanillaInstance = map;
            float applied = root.localScale.x;
            bool untouched = Mathf.Approximately(applied, 1f);
            s_vanilla = new Vanilla
            {
                MinZoom = untouched ? map.m_minZoom : PrefabMinZoom,
                PinSize = untouched ? map.m_pinSizeSmall : map.m_pinSizeSmall * applied,
                PivotKnown = untouched,
                Pivot = root.pivot,
                AnchoredPosition = root.anchoredPosition,
            };
            if (!untouched)
                Plugin.Log.LogWarning($"Minimap: root already at scale {applied} when met, vanilla values rebuilt");
            return s_vanilla;
        }

        /// <summary>
        /// Puts the pivot on the anchor corner (point anchor only) so that the map grows towards the inside of the
        /// screen, without moving its visual position. No effect if the pivot is already there.
        /// </summary>
        private static void AnchorPivotToCorner(RectTransform root)
        {
            if (root.anchorMin != root.anchorMax)
                return;
            Vector2 pivot = new Vector2(Mathf.Round(root.anchorMin.x), Mathf.Round(root.anchorMin.y));
            if (root.pivot == pivot)
                return;
            Plugin.Log.LogInfo($"Minimap: anchors {root.anchorMin}, pivot {root.pivot} → {pivot}, "
                + $"size {root.rect.size}, position {root.anchoredPosition}");
            Vector2 shift = (pivot - root.pivot) * root.rect.size * root.localScale.x;
            root.pivot = pivot;
            root.anchoredPosition += shift;
        }
    }
}
