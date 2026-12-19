using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Ctrl is the vanilla crouch key (<c>PlayerController.FixedUpdate</c>: rising edge of "Crouch" →
    /// <c>Player.SetControls(crouch: true)</c> → <c>SetCrouch</c> toggle). For it to work as a modifier
    /// (<see cref="CtrlPlacePatch"/>, <c>FuelFromChests.Refuel</c>) without crouching, the toggle is deferred to the
    /// release of Ctrl and dropped if Ctrl was used in between (<see cref="PullOrder.CtrlUsed"/>). <c>SetControls</c>
    /// is called on every FixedUpdate of the local player, input or not: the release is always seen there. Gamepad
    /// ("JoyCrouch" without Ctrl) and feature disabled: vanilla untouched.
    /// </summary>
    [HarmonyPatch(typeof(Player), "SetControls", new System.Type[] { typeof(Vector3), typeof(bool), typeof(bool),
        typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool) })]
    internal static class CtrlCrouchPatch
    {
        /// <summary>Toggle withheld while Ctrl is held.</summary>
        private static bool s_pending;

        private static void Prefix(Player __instance, ref bool crouch)
        {
            if (__instance != Player.m_localPlayer || !CraftFromChestsConfig.Enabled.Value) return;
            bool ctrl = PullOrder.CtrlHeld;
            if (crouch && ctrl)
            {
                crouch = false;
                s_pending = true;
                return;
            }
            if (!s_pending || ctrl) return;
            // Reset here and not on the press: a Ctrl + E action started by Player.Update in the frame of the press
            // sometimes comes before this FixedUpdate and would be lost.
            s_pending = false;
            bool used = PullOrder.CtrlUsed;
            PullOrder.CtrlUsed = false;
            if (used || !__instance.TakeInput() || InventoryGui.IsVisible() || Hud.InRadial()) return;
            crouch = true;
        }
    }
}
