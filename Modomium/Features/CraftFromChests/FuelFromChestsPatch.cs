using System.Collections.Generic;
using HarmonyLib;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Refuelling from chests: fires (torches, lamps, braziers, campfires, hearths: every <c>Fireplace</c>, through
    /// <c>Interact</c>), smelters, charcoal kiln and smoker (<c>Smelter.OnAddFuel</c>) and cauldron
    /// (<c>CookingStation.OnAddFuelSwitch</c>), the last two wired to a <c>Switch</c>. Everywhere the game adds one unit
    /// of <c>m_fuelItem</c> per press, identified by name without quality, taken from the inventory; the refuel branch is
    /// redone with inventory + chests, in the <c>ChestsFirst</c> order, reversed if Ctrl is held at the time of the press
    /// (<see cref="PullOrder.Inverted"/> flag for the duration of the withdrawal). Hovering shows "Resin 3 (12)" like the
    /// crafting panel. Same path for the item processed by single-input stations (<see cref="StationInput"/>,
    /// <c>OreFromChestsPatch</c>).
    /// </summary>
    internal static class FuelFromChests
    {
        internal static bool Active(Player player, ItemDrop fuel, ZNetView nview) =>
            CraftFromChestsPatch.Active(player) && fuel != null && nview != null && nview.IsValid();

        /// <summary>Removes one unit, chests or inventory first depending on the current order; false if nothing could be taken.</summary>
        internal static bool TakeOne(Player player, ItemDrop item, string action, List<Pull> taken)
        {
            string name = item.m_itemData.m_shared.m_name;
            bool chestsFirst = PullOrder.ChestsFirst;
            if (chestsFirst && NearbyChests.Remove(player, item, 1, -1, action, taken) == 0) return true;
            if (player.m_inventory.CountItems(name) > 0)
            {
                player.m_inventory.RemoveItem(name, 1);
                return true;
            }
            return !chestsFirst && NearbyChests.Remove(player, item, 1, -1, action, taken) == 0;
        }

        /// <summary>Forecast of <see cref="TakeOne"/> without removing anything: planned chest in <paramref name="pulls"/> (empty if inventory); false if nothing to take.</summary>
        internal static bool PlanOne(Player player, ItemDrop item, List<Pull> pulls)
        {
            Vector3 center = player.transform.position;
            bool chestsFirst = PullOrder.ChestsFirst;
            if (chestsFirst && NearbyChests.Plan(center, item, 1, -1, pulls) == 0) return true;
            pulls.Clear();
            if (player.m_inventory.CountItems(item.m_itemData.m_shared.m_name) > 0) return true;
            return !chestsFirst && NearbyChests.Plan(center, item, 1, -1, pulls) == 0;
        }

        /// <summary>
        /// Aimed object the next press would refuel: refillable fire, fuel switch of a smelter or cauldron, or input
        /// switch of a station covered by <see cref="StationInput"/> (the game interacts with the nearest
        /// <c>Interactable</c> among the parents: the <c>Switch</c>); null otherwise. <paramref name="fuel"/>: the item
        /// added (null for a smelter without fuel or a station without an available input).
        /// </summary>
        internal static MonoBehaviour Hovered(Player player, out ItemDrop fuel)
        {
            fuel = null;
            GameObject hovering = player.GetHoverObject();
            if (hovering == null) return null;
            Switch button = hovering.GetComponentInParent<Switch>();
            if (button != null)
            {
                Smelter smelter = button.GetComponentInParent<Smelter>();
                if (smelter != null && smelter.m_addWoodSwitch == button) { fuel = smelter.m_fuelItem; return smelter; }
                if (smelter != null && smelter.m_addOreSwitch == button) { fuel = StationInput.Choose(player, smelter); return smelter; }
                CookingStation station = button.GetComponentInParent<CookingStation>();
                if (station != null && station.m_addFuelSwitch == button) { fuel = station.m_fuelItem; return station; }
                return null;
            }
            Fireplace fireplace = hovering.GetComponentInParent<Fireplace>();
            if (fireplace == null || !fireplace.m_canRefill || fireplace.m_infiniteFuel) return null;
            fuel = fireplace.m_fuelItem;
            return fireplace;
        }

        /// <summary>
        /// Full (same thresholds as the refuel patches) or not networked yet: the press would draw nothing.
        /// <paramref name="item"/>: item added, tells the fuel of a smelter from its input.
        /// </summary>
        internal static bool IsFull(MonoBehaviour consumer, ItemDrop item)
        {
            switch (consumer)
            {
                case Fireplace f:
                    return !f.m_nview.IsValid() || Mathf.CeilToInt(f.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel)) >= f.m_maxFuel;
                case Smelter s when item != s.m_fuelItem:
                    return !s.m_nview.IsValid() || s.GetQueueSize() >= s.m_maxOre;
                case Smelter s:
                    return !s.m_nview.IsValid() || s.GetFuel() > s.m_maxFuel - 1;
                case CookingStation c:
                    return !c.m_nview.IsValid() || c.GetFuel() > c.m_maxFuel - 1;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Takes one unit (reversed order if Ctrl is held) then adds it to the fire (message, <paramref name="add"/>:
        /// vanilla RPC, flight to <paramref name="target"/>); false if nothing to take. Planned chest not ours yet:
        /// nothing is taken, "Someone else is using it" message, true (the press is consumed).
        /// <paramref name="action"/>: <see cref="ChestAction"/>.
        /// </summary>
        internal static bool Refuel(Player player, ItemDrop fuel, System.Action add, Transform target, string message,
            string action = ChestAction.Refuel)
        {
            var taken = new List<Pull>();
            PullOrder.Inverted = PullOrder.CtrlHeld;
            if (PullOrder.Inverted) PullOrder.CtrlUsed = true;
            try
            {
                var plan = new List<Pull>();
                if (!PlanOne(player, fuel, plan)) return false;
                if (!ChestReservation.EnsureOwned(player, plan, action)) return true;
                if (!TakeOne(player, fuel, action, taken)) return false;
                add();  // first: once taken, nothing may keep the unit from reaching the fire
                SafeEffect.Run("refuel effect", () =>
                {
                    player.Message(MessageHud.MessageType.Center, message);
                    CraftFromChestsPatch.RaiseConsumed(player, taken, HoverPoint(player, target));
                });
                return true;
            }
            finally { PullOrder.Inverted = false; }
        }

        private static readonly RaycastHit[] s_hits = new RaycastHit[32];

        /// <summary>
        /// Point of <paramref name="target"/> aimed at by the camera (same raycast as <c>Player.FindHoverObject</c>): the
        /// coal mouth of a smelter, the flame of a torch… Otherwise the position of the object.
        /// </summary>
        private static Vector3 HoverPoint(Player player, Transform target)
        {
            Transform camera = GameCamera.instance.transform;
            int count = Physics.RaycastNonAlloc(camera.position, camera.forward, s_hits, 50f, player.m_interactMask);
            RaycastHit best = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = s_hits[i];
                if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.gameObject == player.gameObject) continue;
                if (!hit.collider.transform.IsChildOf(target)) continue;
                if (found && hit.distance >= best.distance) continue;
                best = hit;
                found = true;
            }
            return found ? best.point : target.position;
        }

        /// <summary>
        /// Completes the localized fuel name in a hover text: "Resin 3 (12)", then the Ctrl + E line.
        /// <paramref name="last"/>: last occurrence of the name (smelters: the name also appears in the gauge).
        /// </summary>
        internal static string Annotate(string text, Player player, ItemDrop fuel, bool last)
        {
            string name = fuel.m_itemData.m_shared.m_name;
            string localized = Localization.instance.Localize(name);
            int at = last ? text.LastIndexOf(localized) : text.IndexOf(localized);
            if (at < 0) return text;
            int inInventory = player.m_inventory.CountItems(name);
            int total = CraftFromChestsPatch.Total(player, name, -1);
            string label = $"{localized} {inInventory} <size=70%><color=#80E080>({total})</color></size>";
            return text.Substring(0, at) + label + text.Substring(at + localized.Length) + "\n" + PullOrder.FuelHint;
        }
    }

    [HarmonyPatch(typeof(Fireplace), "Interact", new System.Type[] { typeof(Humanoid), typeof(bool), typeof(bool) })]
    internal static class FuelFromChestsFireplacePatch
    {
        /// <summary>Same guards as vanilla, then refuel; vanilla keeps control if there is nothing to take ("out of …" message).</summary>
        private static bool Prefix(Fireplace __instance, Humanoid user, bool hold, bool alt, ref bool __result)
        {
            Player player = user as Player;
            if (!__instance.m_canRefill || __instance.m_infiniteFuel
                || !FuelFromChests.Active(player, __instance.m_fuelItem, __instance.m_nview)) return true;
            if (hold && (__instance.m_holdRepeatInterval <= 0f
                         || Time.time - __instance.m_lastUseTime < __instance.m_holdRepeatInterval)) return true;
            if (!__instance.m_nview.HasOwner()) __instance.m_nview.ClaimOwnership();
            float fuel = __instance.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel);
            if (__instance.m_canTurnOff && !hold && !alt && fuel > 0f) return true;
            string name = __instance.m_fuelItem.m_itemData.m_shared.m_name;
            if (Mathf.CeilToInt(fuel) >= __instance.m_maxFuel)
            {
                if (CraftFromChestsPatch.Total(player, name, -1) == 0) return true;
                player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$msg_cantaddmore", name));
                __result = false;
                return false;
            }
            if (!FuelFromChests.Refuel(player, __instance.m_fuelItem, () => __instance.m_nview.InvokeRPC("RPC_AddFuel"), __instance.transform,
                    Localization.instance.Localize("$msg_fireadding", name))) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Fireplace), "GetHoverText", new System.Type[0])]
    internal static class FuelFromChestsFireplaceHoverPatch
    {
        private static void Postfix(Fireplace __instance, ref string __result)
        {
            Player player = Player.m_localPlayer;
            if (__result.Length == 0 || !__instance.m_canRefill || __instance.m_infiniteFuel
                || !FuelFromChests.Active(player, __instance.m_fuelItem, __instance.m_nview)) return;
            __result = FuelFromChests.Annotate(__result, player, __instance.m_fuelItem, false);
        }
    }

    /// <summary>Smelters, charcoal kiln, smoker: same vanilla guards (wrong item, full), then refuel; vanilla "you don't have any" if nothing to take.</summary>
    [HarmonyPatch(typeof(Smelter), "OnAddFuel", new System.Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    internal static class FuelFromChestsSmelterPatch
    {
        private static bool Prefix(Smelter __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            Player player = user as Player;
            if (!FuelFromChests.Active(player, __instance.m_fuelItem, __instance.m_nview)) return true;
            string name = __instance.m_fuelItem.m_itemData.m_shared.m_name;
            if (item != null && item.m_shared.m_name != name) return true;
            if (__instance.GetFuel() > __instance.m_maxFuel - 1) return true;
            if (!FuelFromChests.Refuel(player, __instance.m_fuelItem, () => __instance.m_nview.InvokeRPC("RPC_AddFuel"), __instance.transform,
                    "$msg_added " + name)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Smelter), "OnHoverAddFuel", new System.Type[0])]
    internal static class FuelFromChestsSmelterHoverPatch
    {
        private static void Postfix(Smelter __instance, ref string __result)
        {
            Player player = Player.m_localPlayer;
            if (!FuelFromChests.Active(player, __instance.m_fuelItem, __instance.m_nview)) return;
            __result = FuelFromChests.Annotate(__result, player, __instance.m_fuelItem, true);
        }
    }

    /// <summary>Cauldron: body identical to <c>Smelter.OnAddFuel</c>.</summary>
    [HarmonyPatch(typeof(CookingStation), "OnAddFuelSwitch", new System.Type[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) })]
    internal static class FuelFromChestsCookingPatch
    {
        private static bool Prefix(CookingStation __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
        {
            Player player = user as Player;
            if (!FuelFromChests.Active(player, __instance.m_fuelItem, __instance.m_nview)) return true;
            string name = __instance.m_fuelItem.m_itemData.m_shared.m_name;
            if (item != null && item.m_shared.m_name != name) return true;
            if (__instance.GetFuel() > __instance.m_maxFuel - 1) return true;
            if (!FuelFromChests.Refuel(player, __instance.m_fuelItem, () => __instance.m_nview.InvokeRPC("RPC_AddFuel"), __instance.transform,
                    "$msg_added " + name)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(CookingStation), "OnHoverFuelSwitch", new System.Type[0])]
    internal static class FuelFromChestsCookingHoverPatch
    {
        private static void Postfix(CookingStation __instance, ref string __result)
        {
            Player player = Player.m_localPlayer;
            if (!FuelFromChests.Active(player, __instance.m_fuelItem, __instance.m_nview)) return;
            __result = FuelFromChests.Annotate(__result, player, __instance.m_fuelItem, true);
        }
    }
}
