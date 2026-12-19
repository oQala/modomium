using System.Collections.Generic;
using HarmonyLib;

namespace Modomium.Features.UtilitySlots
{
    /// <summary>
    /// Equipping a utility item while the vanilla slot is taken: the occupant moves to the extra items
    /// (<see cref="UtilitySlots"/>) before <c>EquipItem</c> ejects it, the new item takes the vanilla slot, then the
    /// oldest one leaves beyond the cap. All vanilla checks (durability, attacking, swimming, world level…) stay the
    /// game's own.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem), new[] { typeof(ItemDrop.ItemData), typeof(bool) })]
    internal static class UtilitySlotsPatch
    {
        private static void Prefix(Humanoid __instance, ItemDrop.ItemData item, out ItemDrop.ItemData __state)
        {
            UtilitySlots.SuppressPromotion++;
            __state = null;
            if (!UtilitySlots.ShouldKeepOccupant(__instance, item))
                return;
            __state = __instance.m_utilityItem;
            UtilitySlots.MoveOccupantToExtras(__instance);
        }

        private static void Postfix(Humanoid __instance, ItemDrop.ItemData item, bool __result, ItemDrop.ItemData __state)
        {
            if (!__result)
            {
                if (__state != null)
                    UtilitySlots.RestoreOccupant(__instance, __state);
                return;
            }
            if (__instance is Player && UtilitySlots.IsUtility(item))
                UtilitySlots.Trim(__instance, item);
        }

        /// <summary>Safety net: if the vanilla slot stayed empty, the newest extra item moves up into it.</summary>
        private static void Finalizer(Humanoid __instance)
        {
            UtilitySlots.SuppressPromotion--;
            if (__instance is Player)
                UtilitySlots.Promote(__instance);
        }

        /// <summary>Hot reload and settings tracking.</summary>
        internal static void Install()
        {
            UtilitySlotsConfig.Enabled.SettingChanged += (_, __) => UtilitySlots.Reconcile(Player.m_localPlayer);
            UtilitySlotsConfig.MaxItems.SettingChanged += (_, __) => UtilitySlots.Reconcile(Player.m_localPlayer);
            UtilitySlots.Reconcile(Player.m_localPlayer);
        }
    }

    /// <summary>
    /// Unequipping: an extra item leaves the list (the game has already set <c>m_equipped</c> back to false, having
    /// no matching slot); the emptied vanilla slot is refilled with the newest extra item.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipItem), new[] { typeof(ItemDrop.ItemData), typeof(bool) })]
    internal static class UtilitySlotsUnequipPatch
    {
        private static void Prefix(Humanoid __instance, ItemDrop.ItemData item, out bool __state) =>
            __state = item != null && item == __instance.m_utilityItem;

        private static void Postfix(Humanoid __instance, ItemDrop.ItemData item, bool __state)
        {
            if (item == null || !(__instance is Player))
                return;
            if (UtilitySlots.RemoveExtra(__instance, item))
                __instance.SetupEquipment();
            else if (__state)
                UtilitySlots.Promote(__instance);
        }
    }

    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.IsItemEquiped), new[] { typeof(ItemDrop.ItemData) })]
    internal static class UtilitySlotsIsEquipedPatch
    {
        private static void Postfix(Humanoid __instance, ItemDrop.ItemData item, ref bool __result) =>
            __result = __result || UtilitySlots.IsExtra(__instance, item);
    }

    /// <summary>
    /// Full unequip, death included (<c>Player.CreateTombStone</c>, except in a "keep equipment" world): the extra
    /// items follow the item of the vanilla slot. <c>Player.UnequipDeathDropItems</c> has no caller.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipAllItems), new System.Type[0])]
    internal static class UtilitySlotsUnequipAllPatch
    {
        private static void Prefix() => UtilitySlots.SuppressPromotion++;

        private static void Postfix(Humanoid __instance) => UtilitySlots.UnequipAll(__instance);

        private static void Finalizer() => UtilitySlots.SuppressPromotion--;
    }

    /// <summary>Safety net: an extra item that left the inventory by another path than <c>UnequipItem</c>.</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.OnInventoryChanged), new System.Type[0])]
    internal static class UtilitySlotsInventoryPatch
    {
        private static void Postfix(Player __instance)
        {
            if (!__instance.m_isLoading && UtilitySlots.DropMissing(__instance))
                __instance.SetupEquipment();
        }
    }

    /// <summary>
    /// Equipment effects of the extra items (Wisplight light, +150 from the belt…). The game removes every effect of
    /// <c>m_equipmentStatusEffects</c> missing from its recomputed list: they are taken out of that set before and
    /// put back after, never removed from the player (<c>SE_Demister.Stop</c> would destroy the wisp).
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UpdateEquipmentStatusEffects), new System.Type[0])]
    internal static class UtilitySlotsEffectsPatch
    {
        private static void Prefix(Humanoid __instance, out List<StatusEffect> __state)
        {
            __state = null;
            List<ItemDrop.ItemData> extras = UtilitySlots.Extras(__instance);
            if (extras.Count == 0)
                return;
            __state = new List<StatusEffect>(extras.Count);
            foreach (ItemDrop.ItemData item in extras)
            {
                StatusEffect effect = item.m_shared.m_equipStatusEffect;
                if (effect == null)
                    continue;
                __state.Add(effect);
                __instance.m_equipmentStatusEffects.Remove(effect);
            }
        }

        private static void Postfix(Humanoid __instance, List<StatusEffect> __state)
        {
            if (__state == null)
                return;
            foreach (StatusEffect effect in __state)
            {
                __instance.m_equipmentStatusEffects.Add(effect);
                if (!__instance.m_seman.HaveStatusEffect(effect.NameHash()))
                    __instance.m_seman.AddStatusEffect(effect, resetTime: false, 0, 0f, -1);
            }
        }
    }

    /// <summary>Wear of the extra items (no vanilla utility item has any; for consistency with the game).</summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UpdateEquipment), new[] { typeof(float) })]
    internal static class UtilitySlotsDurabilityPatch
    {
        private static void Postfix(Humanoid __instance, float dt)
        {
            List<ItemDrop.ItemData> extras = UtilitySlots.Extras(__instance);
            for (int i = extras.Count - 1; i >= 0; i--)
            {
                if (i < extras.Count && extras[i].m_shared.m_useDurability)
                    __instance.DrainEquipedItemDurability(extras[i], dt);
            }
        }
    }

    /// <summary>Equipment modifiers (speed, stamina, heat resistance…) of the extra items.</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.UpdateModifiers), new System.Type[0])]
    internal static class UtilitySlotsModifiersPatch
    {
        private static void Postfix(Player __instance)
        {
            List<ItemDrop.ItemData> extras = UtilitySlots.Extras(__instance);
            if (extras.Count == 0 || Player.s_equipmentModifierSourceFields == null)
                return;
            for (int i = 0; i < __instance.m_equipmentModifierValues.Length; i++)
            {
                foreach (ItemDrop.ItemData item in extras)
                    __instance.m_equipmentModifierValues[i] += (float)Player.s_equipmentModifierSourceFields[i].GetValue(item.m_shared);
            }
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.GetEquipmentEitrRegenModifier), new System.Type[0])]
    internal static class UtilitySlotsEitrPatch
    {
        private static void Postfix(Player __instance, ref float __result)
        {
            foreach (ItemDrop.ItemData item in UtilitySlots.Extras(__instance))
                __result += item.m_shared.m_eitrRegenModifier;
        }
    }
}
