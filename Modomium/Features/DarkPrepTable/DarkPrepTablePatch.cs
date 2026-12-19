using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.DarkPrepTable
{
    /// <summary>
    /// Darkens the Food Preparation Table (prefab <c>piece_preptable</c>, station <c>$piece_preptable</c>): each
    /// material of its renderers (inactive children included: worn / broken states, LODs) is replaced by a clone whose
    /// texture is a copy of the atlas with darkened wood (<see cref="WoodTexture"/>: table and props share mesh,
    /// material and atlas, a <c>_Color</c> tint would darken the props too). The original materials and textures,
    /// which other objects may use (decorative table of the Deep North halls), are never modified. Applied to the prefab
    /// as soon as <c>ZNetScene</c> exists (tables placed afterwards inherit it, the placement ghost copies the clones)
    /// and to the tables already in the scene. The hammer highlight (<c>MaterialMan</c>, property block set then
    /// cleared) goes on top without touching the materials.
    /// </summary>
    [HarmonyPatch(typeof(ZNetScene), "Awake", new System.Type[0])]
    internal static class DarkPrepTablePatch
    {
        private const string PrefabName = "piece_preptable";

        /// <summary>Original material → darkened clone, and the reverse for restoring.</summary>
        private static readonly Dictionary<Material, Material> s_clones = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> s_originals = new Dictionary<Material, Material>();
        /// <summary>Original atlas → copy with darkened wood (shared by the materials that use it).</summary>
        private static readonly Dictionary<Texture2D, WoodTexture> s_woods = new Dictionary<Texture2D, WoodTexture>();
        /// <summary>Kept outside ZNetScene: in the menu (game scene unloaded), Unload must still restore it.</summary>
        private static GameObject s_prefab;

        private static void Postfix(ZNetScene __instance)
        {
            s_prefab = __instance.GetPrefab(PrefabName);
            Refresh();
        }

        /// <summary>Hot reload in game: prefab and tables already in the scene, and settings tracking.</summary>
        internal static void Install()
        {
            DarkPrepTableConfig.Enabled.SettingChanged += (_, __) => Refresh();
            DarkPrepTableConfig.Brightness.SettingChanged += (_, __) => UpdateTextures();
            DarkPrepTableConfig.Saturation.SettingChanged += (_, __) => UpdateTextures();
            if (ZNetScene.instance != null)
                s_prefab = ZNetScene.instance.GetPrefab(PrefabName);
            Refresh();
        }

        internal static void Unload() => Restore();

        private static void Refresh()
        {
            if (DarkPrepTableConfig.Enabled.Value)
                Apply();
            else
                Restore();
        }

        private static void Apply()
        {
            if (s_prefab == null)
                return;
            int known = s_clones.Count;
            SwapMaterials(s_prefab, ToClone);
            IEnumerable<GameObject> tables = LiveTables();
            foreach (GameObject table in tables)
                SwapMaterials(table, ToClone);
            UpdateTextures();
            if (s_clones.Count > known)
                Plugin.Log.LogInfo("DarkPrepTable: darkened materials: " + string.Join(", ",
                    s_clones.Keys.Skip(known).Select(m => $"{m.name} ({m.shader.name})")) +
                    $"; tables already in the scene: {tables.Count()}");
        }

        private static void Restore()
        {
            if (s_clones.Count > 0)
            {
                if (s_prefab != null)
                    SwapMaterials(s_prefab, ToOriginal);
                foreach (GameObject table in LiveTables())
                    SwapMaterials(table, ToOriginal);
            }
            foreach (Material clone in s_originals.Keys)
                Object.Destroy(clone);
            foreach (WoodTexture wood in s_woods.Values)
                wood?.Destroy();
            s_clones.Clear();
            s_originals.Clear();
            s_woods.Clear();
        }

        private static void UpdateTextures()
        {
            foreach (WoodTexture wood in s_woods.Values)
                wood?.Apply(DarkPrepTableConfig.Brightness.Value, DarkPrepTableConfig.Saturation.Value);
        }

        /// <summary>Tables in the scene (the placement ghost is one, but its materials are its own copies).</summary>
        private static IEnumerable<GameObject> LiveTables()
            => Piece.s_allPieces.Where(p => p != null && Utils.GetPrefabName(p.gameObject) == PrefabName)
                .Select(p => p.gameObject).ToList();

        /// <summary>Replaces the materials of the MeshRenderers / SkinnedMeshRenderers (those MaterialMan handles).</summary>
        private static void SwapMaterials(GameObject root, System.Func<Material, Material> map)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
                    continue;
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material swapped = map(materials[i]);
                    changed |= swapped != materials[i];
                    materials[i] = swapped;
                }
                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        /// <summary>Without a recognised atlas (snow layer <c>Valheim/Snow Mesh</c>, changed atlas), the material stays
        /// shared.</summary>
        private static Material ToClone(Material material)
        {
            if (material == null || s_originals.ContainsKey(material))
                return material;
            if (s_clones.TryGetValue(material, out Material clone))
                return clone;
            WoodTexture wood = WoodFor(material);
            if (wood == null)
                return material;
            clone = new Material(material) { name = material.name + " (Modomium dark)", mainTexture = wood.Copy };
            s_clones[material] = clone;
            s_originals[clone] = material;
            return clone;
        }

        /// <summary>Copy of the material's atlas with darkened wood, created once (null remembered if not recognised).</summary>
        private static WoodTexture WoodFor(Material material)
        {
            if (!material.HasProperty("_MainTex") || !(material.mainTexture is Texture2D atlas))
                return null;
            if (!s_woods.TryGetValue(atlas, out WoodTexture wood))
                s_woods[atlas] = wood = WoodTexture.Create(atlas);
            return wood;
        }

        private static Material ToOriginal(Material material)
            => material != null && s_originals.TryGetValue(material, out Material original) ? original : material;
    }
}
