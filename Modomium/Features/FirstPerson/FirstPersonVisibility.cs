// Ported from Landoria.FirstPerson (MIT License, Copyright (c) 2026 End3rbyte): see THIRD-PARTY-NOTICES.md at the
// repository root.
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.FirstPerson
{
    /// <summary>
    /// Hides the local player's body in first-person view: <c>forceRenderingOff</c> on all its renderers except the
    /// items held in hand, animators set to <c>AlwaysAnimate</c> (with no visible renderer Unity would freeze the
    /// animation, hence the eye that carries the camera). Done again at each equipment change (the game recreates the
    /// objects). The vanilla hiding under 2 m (<c>Character.SetVisible</c>, which moves the LODGroup reference point
    /// away) is neutralised: it would also hide the items in hand.
    /// </summary>
    internal static class FirstPersonVisibility
    {
        private static readonly HashSet<Renderer> s_hidden = new HashSet<Renderer>();
        private static readonly Dictionary<Animator, AnimatorCullingMode> s_culling = new Dictionary<Animator, AnimatorCullingMode>();
        private static Player s_player;

        internal static void Hide(Player player)
        {
            Restore();
            s_player = player;
            HideAll();
        }

        /// <summary>After an equipment change of the hidden player.</summary>
        internal static void Refresh(Player player)
        {
            if (player != null && player == s_player)
                HideAll();
        }

        internal static void Restore()
        {
            foreach (Renderer renderer in s_hidden)
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            foreach (KeyValuePair<Animator, AnimatorCullingMode> entry in s_culling)
                if (entry.Key != null)
                    entry.Key.cullingMode = entry.Value;
            s_hidden.Clear();
            s_culling.Clear();
            s_player = null;
        }

        private static void HideAll()
        {
            foreach (Renderer renderer in s_player.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.forceRenderingOff)
                    continue; // hidden by someone else: do not wrongly turn it back on when restoring
                renderer.forceRenderingOff = true;
                s_hidden.Add(renderer);
            }
            foreach (Animator animator in s_player.GetComponentsInChildren<Animator>(true))
            {
                if (s_culling.ContainsKey(animator))
                    continue;
                s_culling.Add(animator, animator.cullingMode);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            VisEquipment equipment = s_player.m_visEquipment;
            if (equipment == null)
                return;
            ShowItem(equipment.m_leftItemInstance);
            ShowItem(equipment.m_rightItemInstance);
        }

        private static void ShowItem(GameObject item)
        {
            if (item == null)
                return;
            foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
                if (s_hidden.Remove(renderer))
                    renderer.forceRenderingOff = false;
        }
    }

    /// <summary>The game hides the local player under 2 m from the camera: keep it visible, we hide it ourselves.</summary>
    [HarmonyPatch(typeof(Character), "SetVisible", typeof(bool))]
    internal static class FirstPersonSetVisiblePatch
    {
        private static void Prefix(Character __instance, ref bool visible)
        {
            if (FirstPersonMode.Active && __instance == Player.m_localPlayer)
                visible = true;
        }
    }

    /// <summary>UpdateLodgroup is only called when an equipment changed: hide the new objects again.</summary>
    [HarmonyPatch(typeof(VisEquipment), "UpdateLodgroup", new System.Type[0])]
    internal static class FirstPersonEquipmentChangedPatch
    {
        private static void Postfix(VisEquipment __instance)
        {
            Player player = Player.m_localPlayer;
            if (FirstPersonMode.Active && player != null && __instance.gameObject == player.gameObject)
                FirstPersonVisibility.Refresh(player);
        }
    }
}
