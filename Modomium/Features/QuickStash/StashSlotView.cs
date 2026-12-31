using System.Collections.Generic;
using HarmonyLib;
using Modomium.I18n;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.QuickStash
{
    /// <summary>
    /// A waiting item in the inventory grid: icon dimmed like the one in hand from the click on, a turning ring after
    /// 0.5 s (none on a normal stash, over sooner), and a line in its tooltip. The game sets every icon's colour again on
    /// each refresh of the grid (<c>InventoryGrid.UpdateGui</c>, every frame while open): the dimming ends by itself. One
    /// ring per wait, child of the slot the item is in, destroyed with the wait.
    /// </summary>
    internal static class StashSlotView
    {
        private const float RingDelay = 0.5f;
        /// <summary>Side of the ring, as a fraction of the slot width.</summary>
        private const float RingScale = 0.5f;
        private const float DegreesPerSecond = 300f;

        private static readonly Dictionary<ItemDrop.ItemData, RectTransform> s_rings = new Dictionary<ItemDrop.ItemData, RectTransform>();

        [HarmonyPatch(typeof(InventoryGrid), "UpdateGui", new[] { typeof(Player), typeof(ItemDrop.ItemData) })]
        private static class GridPatch
        {
            private static void Postfix(InventoryGrid __instance)
            {
                foreach (StashWait wait in QuickStashQueue.Waits)
                    if (wait.Source == __instance.m_inventory && wait.Source.ContainsItem(wait.Item)) Show(__instance, wait);
            }
        }

        /// <summary>
        /// Tooltip of a waiting item: the game's text and ours set together, since each change of the text rebuilds the
        /// tooltip. The game's method is only skipped for these items.
        /// </summary>
        [HarmonyPatch(typeof(InventoryGrid), "CreateItemTooltip", new[] { typeof(ItemDrop.ItemData), typeof(UITooltip) })]
        private static class TooltipPatch
        {
            private static bool Prefix(InventoryGrid __instance, ItemDrop.ItemData item, UITooltip tooltip)
            {
                if (!QuickStashQueue.Contains(item)) return true;
                tooltip.Set(item.m_shared.m_name, item.GetTooltip() + Hint(), __instance.m_tooltipAnchor);
                return false;
            }
        }

        /// <summary>In the colours of the game: state in orange, key in yellow between brackets.</summary>
        private static string Hint()
        {
            // i18n: line in the tooltip of an inventory item that Ctrl + click is sending to a nearby chest, as long as the
            // game has not handed that chest over; the item leaves by itself as soon as it does
            string state = L.T("Waiting for the chest, stored automatically");
            return $"\n\n<color=orange>{state}</color>\n[<color=yellow><b>{L.T("Ctrl + click")}</b></color>] $menu_cancel";
        }

        private static void Show(InventoryGrid grid, StashWait wait)
        {
            InventoryElement element = grid.GetElement(wait.Item.m_gridPos.x, wait.Item.m_gridPos.y, grid.m_width);
            if (element == null) return;
            element.m_icon.color = Color.grey;
            if (wait.Waited < RingDelay) return;
            if (!s_rings.TryGetValue(wait.Item, out RectTransform ring) || ring == null) s_rings[wait.Item] = ring = CreateRing(element);
            else if (ring.parent != element.transform) ring.SetParent(element.transform, false);
            ring.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Repeat(Time.unscaledTime * DegreesPerSecond, 360f));
        }

        private static RectTransform CreateRing(InventoryElement element)
        {
            var go = new GameObject("ModomiumStashWaitRing", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(element.transform, false);
            float side = ((RectTransform)element.transform).rect.width * RingScale;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(side, side);
            var image = go.GetComponent<Image>();
            image.sprite = WaitRingSprite.Get();
            image.raycastTarget = false;
            return rect;
        }

        /// <summary>The wait of this item is over.</summary>
        public static void Forget(ItemDrop.ItemData item)
        {
            if (!s_rings.TryGetValue(item, out RectTransform ring)) return;
            s_rings.Remove(item);
            if (ring != null) Object.Destroy(ring.gameObject);
        }

        /// <summary>Hot reload.</summary>
        public static void Unload()
        {
            foreach (RectTransform ring in s_rings.Values)
                if (ring != null) Object.Destroy(ring.gameObject);
            s_rings.Clear();
            WaitRingSprite.Release();
        }
    }
}
