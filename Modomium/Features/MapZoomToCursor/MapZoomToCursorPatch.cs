using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.MapZoomToCursor
{
    /// <summary>
    /// Large map zoom around the world point under the cursor (mouse wheel and MapZoomIn / MapZoomOut actions).
    /// Minimap.UpdateMap applies the zoom (LargeZoom) then calls CenterMap(player + m_mapOffset), which sets the
    /// uvRect; ScreenToWorldPoint reads that uvRect, so in the Prefix it still describes the view before the zoom. The
    /// Prefix stores the zoom and the cursor → view centre offset (d); the Postfix, if the zoom changed by a factor f,
    /// moves m_mapOffset by d · (1 − f) (the point under the cursor stays at the same place on screen) then calls
    /// CenterMap again so that this frame already shows right. The game holds the same computation under
    /// <c>if (false &amp;&amp; …)</c>: the feature exists, disabled. Gamepad and touch are left vanilla (no cursor;
    /// touch has its own zoom towards the pinch).
    /// </summary>
    [HarmonyPatch(typeof(Minimap), "UpdateMap", typeof(Player), typeof(float), typeof(bool))]
    internal static class MapZoomToCursorPatch
    {
        private static float s_zoomBefore;
        private static Vector3 s_cursorFromCenter;
        private static bool s_cursorOnMap;

        private static void Prefix(Minimap __instance)
        {
            s_cursorOnMap = false;
            if (!MapZoomToCursorConfig.Enabled.Value || !IsMouseOnLargeMap(__instance))
                return;
            s_zoomBefore = __instance.LargeZoom;
            Vector2 pointer = ZInput.pointerPosition;
            s_cursorFromCenter = __instance.ScreenToWorldPoint(pointer) - __instance.GetViewCenterWorldPoint();
            s_cursorOnMap = true;
        }

        private static void Postfix(Minimap __instance, Player player)
        {
            if (!s_cursorOnMap || __instance.m_mode != Minimap.MapMode.Large)
                return;
            float zoom = __instance.LargeZoom;
            if (Mathf.Approximately(zoom, s_zoomBefore) || s_zoomBefore <= 0f)
                return;
            float factor = zoom / s_zoomBefore;
            __instance.m_mapOffset += s_cursorFromCenter * (1f - factor);
            __instance.CenterMap(player.transform.position + __instance.m_mapOffset);
            if (__instance.m_dragView)
                __instance.m_dragWorldPos = __instance.ScreenToWorldPoint(ZInput.pointerPosition);
        }

        /// <summary>Large map open, mouse (neither gamepad nor touch) and cursor inside the map image.</summary>
        private static bool IsMouseOnLargeMap(Minimap map)
        {
            if (map.m_mode != Minimap.MapMode.Large || map.m_mapImageLarge == null
                || ZInput.IsGamepadActive() || ZInput.IsTouchActive())
                return false;
            RectTransform rect = map.m_mapImageLarge.transform as RectTransform;
            return rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, ZInput.pointerPosition, null);
        }
    }
}
