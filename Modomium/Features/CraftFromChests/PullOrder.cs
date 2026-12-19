using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Effective chests / inventory order: the one of the <c>ChestsFirst</c> option, reversed for an action started with
    /// Ctrl held. A single flag is enough, the three carriers never overlap: refuelling a fire (raised for the duration
    /// of the withdrawal, <c>FuelFromChests.Refuel</c>), placing a piece (raised for the 0.2 s window of the click,
    /// <c>CtrlPlacePatch</c>) and crafting (raised while the crafting bar runs, <c>CtrlCraftPatch</c>).
    /// </summary>
    internal static class PullOrder
    {
        internal static bool Inverted;

        internal static bool ChestsFirst => CraftFromChestsConfig.ChestsFirst.Value != Inverted;

        /// <summary>Ctrl held, read the way the game does for Ctrl + click on an item (<c>InventoryGrid</c>).</summary>
        internal static bool CtrlHeld => ZInput.GetKey(KeyCode.LeftControl) || ZInput.GetKey(KeyCode.RightControl);

        /// <summary>
        /// Ctrl has been used as a modifier since it was pressed: the vanilla crouch will not happen on its release
        /// (<c>CtrlCrouchPatch</c>). Set by each carrier when it raises <see cref="Inverted"/> because of Ctrl.
        /// </summary>
        internal static bool CtrlUsed;

        /// <summary>Hint line when hovering the Craft button.</summary>
        // i18n: key combination shown in brackets in a hint line, followed by "Inventory first" or "Chests first".
        internal static string CraftHint => Hint(L.T("Ctrl + click"));

        /// <summary>Hint line when hovering a fire, a smelter or a cauldron.</summary>
        internal static string FuelHint => Hint("Ctrl + E");

        private static string Hint(string trigger) =>
            $"[<color=yellow><b>{trigger}</b></color>] " + (CraftFromChestsConfig.ChestsFirst.Value
                // i18n: hint after [Ctrl + click] or [Ctrl + E]: with Ctrl, ingredients or fuel come from the inventory before nearby chests.
                ? L.T("Inventory first")
                // i18n: hint after [Ctrl + click] or [Ctrl + E]: with Ctrl, ingredients or fuel come from nearby chests before the inventory.
                : L.T("Chests first"));
    }
}
