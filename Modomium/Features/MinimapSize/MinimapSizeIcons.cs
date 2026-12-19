using UnityEngine;

namespace Modomium.Features.MinimapSize
{
    /// <summary>
    /// Keeps the small map icons at their vanilla size despite the localScale of m_smallRoot, which enlarges everything:
    /// pins (m_pinSizeSmall, read by UpdatePins when the marker is created; existing markers are resized in place, as
    /// UpdatePins does), player and ship markers (inverse localScale; the game only touches their rotation). The biome
    /// name (m_biomeNameSmall) stays scaled.
    /// </summary>
    internal static class MinimapSizeIcons
    {
        public static void Apply(Minimap map, float scale, float vanillaPinSize)
        {
            map.m_pinSizeSmall = vanillaPinSize / scale;
            foreach (Minimap.PinData pin in map.m_pins)
            {
                if (pin.m_uiElement == null || pin.m_uiElement.parent != map.m_pinRootSmall || pin.m_worldSize > 0f)
                    continue;
                float size = pin.m_doubleSize ? map.m_pinSizeSmall * 2f : map.m_pinSizeSmall;
                pin.m_uiElement.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size);
                pin.m_uiElement.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size);
            }
            Vector3 inverse = new Vector3(1f / scale, 1f / scale, 1f);
            if (map.m_smallMarker != null)
                map.m_smallMarker.localScale = inverse;
            if (map.m_smallShipMarker != null)
                map.m_smallShipMarker.localScale = inverse;
        }
    }
}
