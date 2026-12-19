using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.ManualChest
{
    /// <summary>
    /// With a chest open, a new press of E (vanilla: closes at once in <c>InventoryGui.Update</c>) is consumed and
    /// followed: held 0.5 s (<c>m_containerHoldPlaceStackDelay</c>), stacks are placed in the chest without closing it
    /// (same <c>Inventory.StackAll</c> as the vanilla button, chest already owned); released earlier, the vanilla close
    /// happens, just moved to the release. Holding since the chest was opened is still handled by
    /// <c>UpdateContainer</c>. Gamepad: unchanged ("JoyUse" does not close the chest in vanilla).
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui), "Update", new System.Type[0])]
    internal static class ManualChestHoldPatch
    {
        private const string Use = "Use";

        private static bool s_tracking;
        private static bool s_stacked;
        private static float s_held;

        internal static void Reset()
        {
            s_tracking = false;
            s_stacked = false;
            s_held = 0f;
        }

        private static void Prefix(InventoryGui __instance)
        {
            if (!ManualChestConfig.Enabled.Value || Player.m_localPlayer == null) { Reset(); return; }
            if (__instance.m_currentContainer == null || !__instance.m_animator.GetBool("visible")) { Reset(); return; }
            if (s_tracking) { Track(__instance); return; }
            // m_shownFrames is incremented by Update after this Prefix: vanilla "> 1" is ">= 1" here.
            if (__instance.m_shownFrames < 1 || !VanillaWouldClose(__instance) || !ZInput.GetButtonDown(Use)) return;
            ZInput.ResetButtonStatus(Use);
            s_tracking = true;
            s_stacked = false;
            s_held = 0f;
        }

        private static void Track(InventoryGui gui)
        {
            if (ZInput.GetButton(Use))
            {
                s_held += Time.deltaTime;
                if (!s_stacked && s_held >= gui.m_containerHoldPlaceStackDelay)
                {
                    s_stacked = true;
                    StackAll(gui);
                }
                return;
            }
            bool close = !s_stacked;
            Reset();
            if (close) gui.Hide();
        }

        /// <summary>Same as the vanilla "Place stacks" button: the stack in hand is put back, then stacks are placed.</summary>
        private static void StackAll(InventoryGui gui)
        {
            Player player = Player.m_localPlayer;
            if (player.IsTeleporting()) return;
            gui.SetupDragItem(null, null, 1);
            int moved = gui.m_currentContainer.GetInventory().StackAll(player.GetInventory(), message: true);
            if (moved > 0) gui.m_moveItemEffects.Create(gui.transform.position, Quaternion.identity);
        }

        /// <summary>Guards of the keyboard block of <c>InventoryGui.Update</c> (game 1.0.21).</summary>
        private static bool VanillaWouldClose(InventoryGui gui)
        {
            Player player = Player.m_localPlayer;
            return gui.m_craftTimer < 0f && (Chat.instance == null || !Chat.instance.HasFocus()) && !Console.IsVisible()
                && !Menu.IsVisible() && TextViewer.instance != null && !TextViewer.instance.IsVisible()
                && !player.InCutscene() && !GameCamera.InFreeFly() && !Minimap.IsOpen();
        }
    }
}
