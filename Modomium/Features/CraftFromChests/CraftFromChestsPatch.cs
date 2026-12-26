using System.Collections.Generic;
using HarmonyLib;
using Modomium.Features.CraftFromChests.Audit;
using TMPro;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Counting ingredients: <c>Player.HaveRequirementItems</c> (recipes) and <c>HaveRequirements(Piece, mode)</c>
    /// (hammer) read the <c>m_inventory</c> field directly; when vanilla says no, its computation is redone with
    /// inventory + chests. Consumption: <c>Player.ConsumeResources</c>, the single point for crafting, upgrading and
    /// placing a piece, replaced (chests then inventory, or the reverse depending on <c>ChestsFirst</c> and Ctrl, see
    /// <c>PullOrder</c>). Display: <c>InventoryGui.SetupRequirement</c> (static, shared by the crafting panel and the
    /// hammer HUD). No scene effect here; the reservation state is in <c>ChestReservation.Unload()</c>.
    /// Refuelling fires: <c>FuelFromChestsPatch</c>.
    /// Not covered: "any one ingredient" recipes, left to the inventory alone. <c>Recipe.GetAmount</c> looks for the
    /// ingredient there and throws when it finds none, so Craft must not light up for one that is only in chests.
    /// </summary>
    internal static class CraftFromChestsPatch
    {
        internal static bool Active(Player player) =>
            CraftFromChestsConfig.Enabled.Value && player != null && player == Player.m_localPlayer;

        /// <summary>Same entry filter as vanilla (upgrader resources depending on the current station).</summary>
        internal static bool Applies(Piece.Requirement req, CraftingStation station)
        {
            if (!req.m_resItem) return false;
            if (station != null) return station.m_upgrader == req.m_upgraderResource;
            return !req.m_upgraderResource;
        }

        internal static int Total(Player player, string name, int quality) =>
            player.m_inventory.CountItems(name, quality) + NearbyChests.Count(player.transform.position, name, quality);

        /// <summary>
        /// Withdrawals made from chests (crafting, upgrading, placing a piece, refuelling a fire); known destination
        /// (the fire) or null (the subscriber works it out: build ghost, player).
        /// </summary>
        public static event System.Action<Player, List<Pull>, Vector3?> Consumed;

        internal static void RaiseConsumed(Player player, List<Pull> taken, Vector3? destination)
        {
            if (Consumed == null) return;
            foreach (System.Delegate subscriber in Consumed.GetInvocationList())
                SafeEffect.Run("withdrawal effect", () => ((System.Action<Player, List<Pull>, Vector3?>)subscriber)(player, taken, destination));
        }
    }

    [HarmonyPatch(typeof(Player), "HaveRequirementItems",
        new System.Type[] { typeof(Recipe), typeof(bool), typeof(int), typeof(int) })]
    internal static class CraftFromChestsRecipePatch
    {
        private static void Postfix(Player __instance, Recipe piece, bool discover, int qualityLevel, int amount, ref bool __result)
        {
            if (__result || discover || piece.m_requireOnlyOneIngredient || !CraftFromChestsPatch.Active(__instance)) return;
            __result = HaveItems(__instance, piece, qualityLevel, amount);
        }

        /// <summary>Vanilla loop, with chests: per quality level, the best level must be enough.</summary>
        private static bool HaveItems(Player player, Recipe recipe, int qualityLevel, int amount)
        {
            CraftingStation station = player.GetCurrentCraftingStation();
            foreach (Piece.Requirement req in recipe.m_resources)
            {
                if (!CraftFromChestsPatch.Applies(req, station)) continue;
                int need = req.GetAmount(qualityLevel) * amount;
                int best = 0;
                string name = req.m_resItem.m_itemData.m_shared.m_name;
                for (int q = 1; q < req.m_resItem.m_itemData.m_shared.m_maxQuality + 1; q++)
                    best = Mathf.Max(best, CraftFromChestsPatch.Total(player, name, q));
                if (best < need) return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Player), "HaveRequirements", new System.Type[] { typeof(Piece), typeof(Player.RequirementMode) })]
    internal static class CraftFromChestsPiecePatch
    {
        private static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
        {
            if (__result || mode == Player.RequirementMode.IsKnown || !CraftFromChestsPatch.Active(__instance)) return;
            __result = Preamble(__instance, piece, mode) && HaveResources(__instance, piece, mode);
        }

        /// <summary>Vanilla preamble: station, DLC, free build key.</summary>
        private static bool Preamble(Player player, Piece piece, Player.RequirementMode mode)
        {
            if ((bool)piece.m_craftingStation)
            {
                if (mode == Player.RequirementMode.CanAlmostBuild)
                {
                    if (!player.m_knownStations.ContainsKey(piece.m_craftingStation.m_name)) return false;
                }
                else if (!CraftingStation.HaveBuildStationInRange(piece.m_craftingStation.m_name, player.transform.position)
                         && !ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoWorkbench))
                    return false;
            }
            if (piece.m_dlc.Length > 0 && !DLCMan.instance.IsDLCInstalled(piece.m_dlc)) return false;
            return true;
        }

        private static bool HaveResources(Player player, Piece piece, Player.RequirementMode mode)
        {
            if (ZoneSystem.instance.GetGlobalKey(piece.FreeBuildKey())) return true;
            foreach (Piece.Requirement req in piece.m_resources)
            {
                if (!req.m_resItem || req.m_amount <= 0) continue;
                int total = CraftFromChestsPatch.Total(player, req.m_resItem.m_itemData.m_shared.m_name, -1);
                int need = mode == Player.RequirementMode.CanAlmostBuild ? 1 : req.m_amount;
                if (total < need) return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Player), "ConsumeResources",
        new System.Type[] { typeof(Piece.Requirement[]), typeof(int), typeof(int), typeof(int) })]
    internal static class CraftFromChestsConsumePatch
    {
        private static bool Prefix(Player __instance, Piece.Requirement[] requirements, int qualityLevel, int itemQuality, int multiplier)
        {
            if (!CraftFromChestsPatch.Active(__instance)) return true;
            // The game's own values: 0 for a piece (UpdatePlacement), otherwise the level crafted (DoCrafting)
            string action = qualityLevel == 0 ? ChestAction.Placement : qualityLevel == 1 ? ChestAction.Craft : ChestAction.Upgrade;
            CraftingStation station = __instance.GetCurrentCraftingStation();
            var taken = new List<Pull>();
            var missing = new List<ItemNeed>();
            int needed = 0;
            foreach (Piece.Requirement req in requirements)
            {
                if (!CraftFromChestsPatch.Applies(req, station)) continue;
                int need = req.GetAmount(qualityLevel) * multiplier;
                if (need <= 0) continue;
                needed += need;
                ItemDrop item = req.m_resItem;
                string name = item.m_itemData.m_shared.m_name;
                int left = PullOrder.ChestsFirst
                    ? TakeFromInventory(__instance, name, NearbyChests.Remove(__instance, item, need, itemQuality, action, taken), itemQuality)
                    : NearbyChests.Remove(__instance, item, TakeFromInventory(__instance, name, need, itemQuality), itemQuality, action, taken);
                if (left > 0) missing.Add(new ItemNeed(name, left));
            }
            Report(__instance, action, needed, taken, missing);
            CraftFromChestsPatch.RaiseConsumed(__instance, taken, null);
            return false;
        }

        /// <summary>
        /// Nothing should be missing here (checked before producing, <c>ChestOwnershipPatch</c>), except with the free
        /// building cheat: the game then takes whatever it finds.
        /// </summary>
        private static void Report(Player player, string action, int needed, List<Pull> taken, List<ItemNeed> missing)
        {
            bool free = player.NoCostCheat();
            string text = string.Join(",", missing);
            if (missing.Count > 0 && !free)
                Plugin.Log.LogError($"CraftFromChests: {action} done, but not found at consumption: {text}");
            int fromChests = 0, notFound = 0;
            foreach (Pull pull in taken) fromChests += pull.Amount;
            foreach (ItemNeed need in missing) notFound += need.Amount;
            ChestAudit.Consumed(action, fromChests, needed - fromChests - notFound, text, free);
        }

        /// <summary>Removes from the inventory what it holds, up to <paramref name="amount"/>; returns the remainder.</summary>
        private static int TakeFromInventory(Player player, string name, int amount, int itemQuality)
        {
            int taken = Mathf.Min(player.m_inventory.CountItems(name, itemQuality), amount);
            if (taken > 0) player.m_inventory.RemoveItem(name, taken, itemQuality);
            return amount - taken;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "SetupRequirement", new System.Type[]
        { typeof(Transform), typeof(Piece.Requirement), typeof(Player), typeof(bool), typeof(int), typeof(int) })]
    internal static class CraftFromChestsDisplayPatch
    {
        private static void Postfix(Transform elementRoot, Piece.Requirement req, Player player, int quality, int craftMultiplier, bool __result)
        {
            if (!__result || req.m_resItem == null || !CraftFromChestsPatch.Active(player) || InventoryOnly()) return;
            int need = req.GetAmount(quality) * craftMultiplier;
            int total = CraftFromChestsPatch.Total(player, req.m_resItem.m_itemData.m_shared.m_name, -1);
            TMP_Text amount = elementRoot.Find("res_amount").GetComponent<TMP_Text>();
            amount.richText = true;
            amount.textWrappingMode = TextWrappingModes.NoWrap;
            amount.overflowMode = TextOverflowModes.Overflow;
            amount.text = $"{need} <size=70%><color=#80E080>({total})</color></size>";
            if (total >= need) amount.color = Color.white;
            RequirementBackdrop.Fit(amount);
        }

        /// <summary>"Any one ingredient" recipe selected: chests do not count, no total that would suggest otherwise.</summary>
        private static bool InventoryOnly()
        {
            Recipe recipe = InventoryGui.IsVisible() ? InventoryGui.instance.m_selectedRecipe.Recipe : null;
            return recipe != null && recipe.m_requireOnlyOneIngredient;
        }
    }
}
