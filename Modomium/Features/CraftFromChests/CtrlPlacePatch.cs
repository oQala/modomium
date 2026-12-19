using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Ctrl + left click in build mode: vanilla placement of the piece, chests/inventory order reversed. Left click is
    /// already placement (<c>Player.UpdatePlacement</c>: "Attack" → <c>m_placePressedTime</c>, then <c>PlacePiece</c>
    /// within a 0.2 s window as soon as the tool delay allows): we only raise the flag during that window. Ctrl has no
    /// other effect on placement (the game uses it to show the distance ripple of ghosts); vanilla crouch key: see
    /// <see cref="CtrlCrouchPatch"/>. Gamepad: nothing.
    /// </summary>
    [HarmonyPatch(typeof(Player), "UpdatePlacement", new System.Type[] { typeof(bool), typeof(float) })]
    internal static class CtrlPlacePatch
    {
        /// <summary>Vanilla window between the press and the actual placement.</summary>
        private const float PressWindow = 0.2f;

        private static float s_armedTime = -1f;

        private static void Prefix(Player __instance, bool takeInput)
        {
            if (__instance != Player.m_localPlayer || !takeInput) return;
            if (!CraftFromChestsConfig.Enabled.Value || !__instance.InPlaceMode() || __instance.IsDead()) return;
            if (!ZInput.GetButtonDown("Attack") || !PullOrder.CtrlHeld) return;
            if (Hud.IsPieceSelectionVisible() || Hud.InRadial()) return;
            s_armedTime = Time.time;
            PullOrder.Inverted = true;
            PullOrder.CtrlUsed = true;
        }

        /// <summary>Placement done (or refused) by vanilla, or window passed: normal order.</summary>
        private static void Postfix(Player __instance)
        {
            if (s_armedTime < 0f) return;
            if (__instance.m_placePressedTime >= 0f && Time.time - s_armedTime < PressWindow) return;
            s_armedTime = -1f;
            PullOrder.Inverted = false;
        }
    }
}
