// Ported from Landoria.FirstPerson (MIT License, Copyright (c) 2026 End3rbyte): see THIRD-PARTY-NOTICES.md at the
// repository root.
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.FirstPerson
{
    /// <summary>
    /// The game's vegetation shaders fade the foliage near the camera (<c>_CamCull</c> property) so as not to block the
    /// third-person view; in first-person view it would be a bubble of emptiness around the player. Set to 0 on every
    /// material that has it (a single sweep when switching on, then the objects instantiated afterwards through
    /// <c>ZNetView.Awake</c>), original values restored when leaving. Shared materials: the effect is global, which is
    /// intended.
    /// </summary>
    internal static class FirstPersonVegetation
    {
        private const string CamCull = "_CamCull";
        private static readonly Dictionary<Material, float> s_original = new Dictionary<Material, float>();

        internal static void Apply()
        {
            foreach (Material material in Resources.FindObjectsOfTypeAll<Material>())
                Apply(material);
        }

        internal static void Apply(GameObject root)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (Material material in renderer.sharedMaterials)
                    Apply(material);
        }

        internal static void Restore()
        {
            foreach (KeyValuePair<Material, float> entry in s_original)
                if (entry.Key != null)
                    entry.Key.SetFloat(CamCull, entry.Value);
            s_original.Clear();
        }

        private static void Apply(Material material)
        {
            if (material == null || s_original.ContainsKey(material) || !material.HasProperty(CamCull))
                return;
            s_original.Add(material, material.GetFloat(CamCull));
            material.SetFloat(CamCull, 0f);
        }
    }

    /// <summary>Objects loaded during first-person view (zones, instantiations).</summary>
    [HarmonyPatch(typeof(ZNetView), "Awake", new System.Type[0])]
    internal static class FirstPersonNewObjectPatch
    {
        private static void Postfix(ZNetView __instance)
        {
            if (FirstPersonMode.Active)
                FirstPersonVegetation.Apply(__instance.gameObject);
        }
    }
}
