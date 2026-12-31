using System.Collections.Generic;
using Modomium.Features.CraftFromChests;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.QuickStash
{
    /// <summary>
    /// Stashing an item of the open inventory into the nearby chests that already hold some: split from nearest to
    /// farthest among <see cref="NearbyChests"/> (each gets what fits, the rest stays in the inventory), transfer through
    /// <c>Inventory.AddItem(ItemData)</c> (the slot is then chosen by ChestFill), a reverse flight from the inventory slot
    /// to each chest (ItemFlight). We only write to a chest we own: otherwise its ownership is requested and its share
    /// waits (<see cref="QuickStashQueue"/>). Clicking again on a waiting item cancels it.
    /// </summary>
    internal static class QuickStash
    {
        public const string FullMessage = "$msg_itsfull";

        public static bool Active() =>
            QuickStashConfig.Enabled.Value && Player.m_localPlayer != null && !Player.m_localPlayer.IsTeleporting();

        /// <summary>
        /// Stores <paramref name="amount"/> of <paramref name="item"/> (taken from <paramref name="source"/>) in the chosen
        /// chests, each share at once if the chest is ours, otherwise once its ownership is received; true if the click is
        /// handled, false if no chest fits or every transfer fails (nothing moved).
        /// </summary>
        public static bool TryStash(InventoryGui gui, Inventory source, ItemDrop.ItemData item, int amount)
        {
            Player player = Player.m_localPlayer;
            if (source == null || item == null || amount <= 0 || !source.ContainsItem(item)) return false;
            if (QuickStashQueue.CancelByClick(item)) return true;
            int handled = 0;
            var toRequest = new List<KeyValuePair<Container, int>>();
            foreach (KeyValuePair<Container, int> part in Plan(source, item, amount, null))
            {
                if (part.Key.m_nview.IsOwner()) handled += Stash(gui, source, item, part.Value, part.Key);
                else
                {
                    toRequest.Add(part);
                    handled += part.Value;
                }
            }
            if (toRequest.Count > 0) Enqueue(new StashWait(player, source, item), toRequest);
            if (handled == 0) return false;
            if (handled < amount)
            {
                Plugin.Log.LogInfo($"QuickStash: chests full, {amount - handled} × {Name(item)} left in the inventory");
                player.Message(MessageHud.MessageType.Center, FullMessage);
            }
            return true;
        }

        private static void Enqueue(StashWait wait, List<KeyValuePair<Container, int>> parts)
        {
            foreach (KeyValuePair<Container, int> part in parts) wait.Add(part.Key, part.Value);
            QuickStashQueue.Enqueue(wait);
        }

        /// <summary>
        /// Transfer to a chest we own of what it can hold now, its content being refreshed just before (ownership may have
        /// arrived with the other player's changes); vanilla effect and flight. Nothing is written to a chest that is no
        /// longer usable, even ours: outside our active area someone else may believe it hers. Returns the amount stored.
        /// </summary>
        internal static int Stash(InventoryGui gui, Inventory source, ItemDrop.ItemData item, int amount, Container chest)
        {
            Player player = Player.m_localPlayer;
            if (!ChestContent.Refresh(chest, ChestAudit.StashReason) || !chest.m_nview.IsOwner()) return 0;
            if (NearbyChests.Check(chest, player.transform.position) != ChestUse.Usable) return 0;
            amount = Mathf.Min(Mathf.Min(amount, item.m_stack), Room(chest.GetInventory(), item));
            if (amount <= 0) return 0;
            Vector3 from = player.GetCenterPoint();
            SafeEffect.Run("stash flight origin", () => { if (InventoryGui.IsVisible()) from = CellWorldPoint(gui, source, item, player); });
            if (source == player.GetInventory() && amount >= item.m_stack)
            {
                player.RemoveEquipAction(item);
                player.UnequipItem(item);
            }
            var write = new ChestWrite(ChestAction.Stash, chest, source);
            bool moved = Transfer(chest.GetInventory(), source, item, amount);
            write.End(item.m_shared.m_name, moved ? amount : 0, moved ? -amount : 0);
            if (!moved) return 0;
            SafeEffect.Run("stash effect", () => ShowStashed(gui, player, item, amount, from, chest));
            return amount;
        }

        /// <summary>Log, vanilla sound, flight here and at the other players'.</summary>
        private static void ShowStashed(InventoryGui gui, Player player, ItemDrop.ItemData item, int amount, Vector3 from, Container chest)
        {
            float distance = Vector3.Distance(player.transform.position, chest.transform.position);
            Plugin.Log.LogInfo($"QuickStash: {amount} × {Name(item)} → {chest.m_name} at {distance:0.0} m");
            gui.m_moveItemEffects.Create(gui.transform.position, Quaternion.identity);
            ItemDrop prefab = item.m_dropPrefab != null ? item.m_dropPrefab.GetComponent<ItemDrop>() : null;
            if (prefab == null) return;
            ItemFlight.ItemFlight.LaunchToChest(prefab, amount, from, chest);
            ItemFlight.FlightBroadcast.SendToChest(player, prefab, amount, chest);
        }

        /// <summary>
        /// Shares of the stack per chest: chests already holding the item (source inventory excluded), nearest first, each
        /// with what fits; the sum may be less than <paramref name="amount"/>. <paramref name="wait"/>: the wait these shares
        /// are for, null on a click; chests it ruled out are skipped, and what it already plans to store counts as stored.
        /// </summary>
        internal static List<KeyValuePair<Container, int>> Plan(Inventory source, ItemDrop.ItemData item, int amount, StashWait wait)
        {
            var plan = new List<KeyValuePair<Container, int>>();
            foreach (Container chest in NearbyChests.FindToStash(Player.m_localPlayer.transform.position))
            {
                if (amount <= 0) break;
                if (wait != null && wait.RuledOut.Contains(chest)) continue;
                Inventory inventory = chest.GetInventory();
                if (inventory == source || !inventory.ContainsItemByName(item.m_shared.m_name)) continue;
                int part = Mathf.Min(amount, Room(inventory, item) - (wait != null ? wait.Planned(chest) : 0));
                if (part <= 0) continue;
                plan.Add(new KeyValuePair<Container, int>(chest, part));
                amount -= part;
            }
            return plan;
        }

        /// <summary>
        /// How many <paramref name="item"/> the inventory can still receive through <c>AddItem</c>: empty slots plus free
        /// room in stacks of the same name, quality and world level (<c>CanAddItem</c> ignores quality and may
        /// overestimate: an add interrupted halfway would duplicate the part already stacked).
        /// </summary>
        internal static int Room(Inventory inventory, ItemDrop.ItemData item)
        {
            int max = item.m_shared.m_maxStackSize;
            int room = inventory.GetEmptySlots() * max;
            foreach (ItemDrop.ItemData other in inventory.GetAllItems())
            {
                if (other.m_shared.m_name == item.m_shared.m_name && other.m_quality == item.m_quality
                    && other.m_worldLevel == item.m_worldLevel)
                    room += Mathf.Max(0, max - other.m_stack);
            }
            return room;
        }

        internal static string Name(ItemDrop.ItemData item) => Localization.instance.Localize(item.m_shared.m_name);

        /// <summary>
        /// Whole stack: vanilla <c>MoveItemToThis</c> (the item changes inventory); part of a stack: clone added to the
        /// chest, and only then removed from the source. No loss: a refused add leaves the source intact.
        /// </summary>
        private static bool Transfer(Inventory chest, Inventory source, ItemDrop.ItemData item, int amount)
        {
            if (amount >= item.m_stack)
            {
                chest.MoveItemToThis(source, item);
                return !source.ContainsItem(item);
            }
            ItemDrop.ItemData part = item.Clone();
            part.m_stack = amount;
            if (!chest.AddItem(part)) return false;
            return source.RemoveItem(item, amount);
        }

        /// <summary>World point 1 m in front of the camera, under the item's inventory slot; otherwise the player's center.</summary>
        private static Vector3 CellWorldPoint(InventoryGui gui, Inventory source, ItemDrop.ItemData item, Player player)
        {
            InventoryGrid grid = source == player.GetInventory() ? gui.m_playerGrid : gui.m_containerGrid;
            Camera camera = GameCamera.instance != null ? GameCamera.instance.m_camera : null;
            if (grid == null || camera == null) return player.GetCenterPoint();
            InventoryElement element = grid.GetElement(item.m_gridPos.x, item.m_gridPos.y, grid.m_width);
            var rect = element != null ? element.transform as RectTransform : null;
            if (rect == null) return player.GetCenterPoint();
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, rect.TransformPoint(rect.rect.center));
            return camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 1f));
        }
    }
}
