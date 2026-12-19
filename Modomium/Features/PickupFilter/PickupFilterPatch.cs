using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Modomium.I18n;

namespace Modomium.Features.PickupFilter
{
    /// <summary>
    /// Auto-pickup: the only read of <c>ItemDrop.m_autoPickup</c> (exclusion condition of a nearby item) becomes
    /// <see cref="PickupFilter.AllowsAutoPickup"/>, same stack effect (ItemDrop → bool). Read not found or found several
    /// times (game update): the patch fails and the self-check reports it.
    /// </summary>
    [HarmonyPatch(typeof(Player), "AutoPickup", new[] { typeof(float) })]
    internal static class PickupFilterAutoPickupPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo flag = AccessTools.Field(typeof(ItemDrop), nameof(ItemDrop.m_autoPickup));
            MethodInfo filter = AccessTools.Method(typeof(PickupFilter), nameof(PickupFilter.AllowsAutoPickup),
                new[] { typeof(ItemDrop) });
            var code = new List<CodeInstruction>(instructions);
            int replaced = 0;
            foreach (CodeInstruction instruction in code)
            {
                if (!instruction.LoadsField(flag))
                    continue;
                instruction.opcode = OpCodes.Call;
                instruction.operand = filter;
                replaced++;
            }
            if (replaced != 1)
                throw new System.InvalidOperationException($"ItemDrop.m_autoPickup read {replaced} times instead of once");
            return code;
        }
    }

    /// <summary>
    /// Inventory open, the auto-pickup key (V) on a hovered item (inventory or chest) excludes its type or allows it
    /// again. No double effect: the vanilla toggle (<c>Player.Update</c>) requires <c>TakeInput()</c>, false while
    /// <c>InventoryGui.IsVisible()</c>. Keyboard only (the gamepad goes through "JoyAutoPickup").
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui), "Update", new System.Type[0])]
    internal static class PickupFilterTogglePatch
    {
        private const string Button = "AutoPickup";

        private static void Postfix(InventoryGui __instance)
        {
            Player player = Player.m_localPlayer;
            if (!PickupFilter.Active || player == null || !ZInput.GetButtonDown(Button) || !InventoryGui.IsVisible()
                || Typing())
                return;
            ItemDrop.ItemData item = HoveredItem(__instance);
            if (item != null)
                ToggleAndTell(player, item.m_shared.m_name);
        }

        /// <summary>Toggles the item type and announces it at the top left (inventory as ground).</summary>
        internal static void ToggleAndTell(Player player, string name)
        {
            bool ignored = PickupFilter.Toggle(player, name);
            string item = Localization.instance.Localize(name);
            // i18n: message at the top left of the screen; {0} is an item name, auto-pickup now applies or no longer
            // applies to this type of item (this one and the next)
            string message = ignored ? L.T("{0}: auto-pickup disabled", item) : L.T("{0}: auto-pickup re-enabled", item);
            MessageHud.instance.ShowMessage(MessageHud.MessageType.TopLeft, message);
        }

        private static bool Typing() =>
            (Chat.instance != null && Chat.instance.HasFocus()) || Console.IsVisible() || TextInput.IsVisible();

        /// <summary>Item under the mouse in the player grid, otherwise in the chest grid if it is open.</summary>
        private static ItemDrop.ItemData HoveredItem(InventoryGui gui)
        {
            InventoryGrid grid = gui.m_playerGrid;
            InventoryElement element = grid.GetHoveredElement();
            if (element == null && gui.m_containerGrid.gameObject.activeInHierarchy)
            {
                grid = gui.m_containerGrid;
                element = grid.GetHoveredElement();
            }
            return element == null ? null : grid.GetInventory().GetItemAt(element.Position.x, element.Position.y);
        }
    }

    /// <summary>
    /// On the ground, V while aiming at an item toggles its type instead of the global auto-pickup. Prefix:
    /// <c>Player.Update</c> reads the vanilla toggle later in the same frame; with the press consumed
    /// (<c>ResetButtonStatus</c>), it sees nothing. <c>m_hovering</c> is the previous frame's (<c>UpdateHover</c> runs
    /// after this Prefix).
    /// </summary>
    [HarmonyPatch(typeof(Player), "Update", new System.Type[0])]
    internal static class PickupFilterGroundTogglePatch
    {
        private const string Button = "AutoPickup";

        private static void Prefix(Player __instance)
        {
            if (!PickupFilter.Active || __instance != Player.m_localPlayer || __instance.m_hovering == null
                || !ZInput.GetButtonDown(Button) || !__instance.TakeInput())
                return;
            ItemDrop drop = __instance.m_hovering.GetComponentInParent<ItemDrop>();
            if (drop == null || drop.IsPiece())
                return;
            ZInput.ResetButtonStatus(Button);
            PickupFilterTogglePatch.ToggleAndTell(__instance, drop.m_itemData.m_shared.m_name);
        }
    }

    /// <summary>Badge on each slot (inventory and chest) whose item is excluded, recomputed at each refresh.</summary>
    [HarmonyPatch(typeof(InventoryGrid), "UpdateGui", new[] { typeof(Player), typeof(ItemDrop.ItemData) })]
    internal static class PickupFilterGridPatch
    {
        private static void Postfix(InventoryGrid __instance)
        {
            Inventory inventory = __instance.m_inventory;
            foreach (InventoryElement element in __instance.m_elements)
            {
                ItemDrop.ItemData item = element.m_used ? inventory.GetItemAt(element.Position.x, element.Position.y) : null;
                PickupFilterBadge.Show(element, item != null && PickupFilter.Ignores(item.m_shared.m_name));
            }
        }
    }

    /// <summary>
    /// On the ground, the hover text offers to toggle the filter for this item type, in the format of the vanilla keys
    /// (<c>$KEY_&lt;button&gt;</c> replaced with the bound key).
    /// </summary>
    [HarmonyPatch(typeof(ItemDrop), nameof(ItemDrop.GetHoverText), new System.Type[0])]
    internal static class PickupFilterHoverPatch
    {
        private static void Postfix(ItemDrop __instance, ref string __result)
        {
            if (!PickupFilter.Active || __instance.IsPiece())
                return;
            bool ignored = PickupFilter.Ignores(__instance.m_itemData.m_shared.m_name);
            // i18n: hover text of an item on the ground, after the key, like the game's "[E] Pick up"; acts on this type
            // of item only (this one and the next)
            string action = ignored ? L.T("Re-enable auto-pickup") : L.T("Disable auto-pickup");
            __result += Localization.instance.Localize("\n[<color=yellow><b>$KEY_AutoPickup</b></color>] ") + action;
        }
    }
}
