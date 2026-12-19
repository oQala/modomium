using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Modomium.Features.PerfBench
{
    /// <summary>Census row: category, measure, value.</summary>
    internal readonly struct CensusRow
    {
        public readonly string Category, Measure;
        public readonly double Value;

        public CensusRow(string category, string measure, double value)
        {
            Category = category;
            Measure = measure;
            Value = value;
        }
    }

    /// <summary>
    /// Categories cut in turn (<see cref="BenchCut"/>) from the census, in bench order, and scene counts per category
    /// (active, visible and shadow-casting renderers, distinct materials; active and shadowed lights). An empty category
    /// is not measured.
    /// </summary>
    internal static class BenchCategories
    {
        private static readonly (RendererKind Kind, string Key, string Label)[] s_renderers =
        {
            (RendererKind.Pieces, "pieces", "Building pieces (Piece)"),
            (RendererKind.Trees, "trees", "Trees and logs (TreeBase, TreeLog)"),
            (RendererKind.WorldObjects, "world_objects", "Vegetation, rocks and other network objects (remaining ZNetView)"),
            (RendererKind.Terrain, "terrain", "Terrain (Heightmap)"),
            (RendererKind.Water, "water", "Water (WaterVolume, Water layer)"),
            (RendererKind.Particles, "particles", "Particles and smoke (rendering only, simulation goes on)"),
            (RendererKind.Characters, "characters", "Characters and creatures (Character, rendering only)"),
            (RendererKind.Items, "items", "Items on the ground (ItemDrop)"),
            (RendererKind.Other, "other_renderers", "Other renderers (unclassified)"),
        };

        public static List<BenchCut> Build(SceneCensus census)
        {
            var cuts = new List<BenchCut>();
            foreach (var (kind, key, label) in s_renderers)
                cuts.Add(new RendererCut(key, label, census.Renderers[kind]));
            if (census.GrassLayer >= 0)
                cuts.Add(new LayerCut("grass", "Grass and small clutter (ClutterSystem)", census.GrassCameras, census.GrassLayer, census.GrassRenderers));
            cuts.Add(new LightCut("lights", "Point lights and spotlights", census.PointLights, false));
            cuts.Add(new LightCut("light_shadows", "Point light shadows", census.PointLights, true));
            cuts.Add(new LightCut("sun_shadow", "Sun shadow (directional lights)", census.SunLights, true));
            cuts.Add(new BehaviourCut("hud", "HUD and interfaces (root canvases)", "Canvas.enabled = false", census.Canvases));
            cuts.Add(new BehaviourCut("ao", "Ambient occlusion (Amplify)", "component disabled", census.Ao));
            cuts.Add(new BehaviourCut("ppv1", "PostProcessing v1 stack (TAA, bloom, fog, etc.)", "component disabled", census.PostStack));
            cuts.Add(new BehaviourCut("image_effects", $"Other image effects ({Names(census.ImageEffects)})", "components disabled", census.ImageEffects));
            var world = s_renderers.SelectMany(r => census.Renderers[r.Kind]).ToList();
            cuts.Add(new RendererCut(WorldKey, "All renderers above (rendering floor)", world));
            cuts.RemoveAll(cut => cut.Count == 0);
            return cuts;
        }

        /// <summary>Key of the cut of every renderer at once (left out of the log summary's top gains).</summary>
        public const string WorldKey = "world_3d";

        public static List<CensusRow> Rows(SceneCensus census)
        {
            var rows = new List<CensusRow>();
            foreach (var (kind, key, _) in s_renderers)
                AddRenderers(rows, key, census.Renderers[kind]);
            AddRenderers(rows, "total", s_renderers.SelectMany(r => census.Renderers[r.Kind]).ToList());
            AddLights(rows, "lights", census.PointLights);
            AddLights(rows, "sun", census.SunLights);
            rows.Add(new CensusRow("lights", "active_LightLod", census.LightLods));
            rows.Add(new CensusRow("grass", "active_InstanceRenderer", census.GrassRenderers));
            rows.Add(new CensusRow("grass", "instances", census.GrassInstances));
            rows.Add(new CensusRow("hud", "active_root_canvases", census.Canvases.Count));
            rows.Add(new CensusRow("effects", "ambient_occlusion", census.Ao.Count));
            rows.Add(new CensusRow("effects", "ppv1", census.PostStack.Count));
            rows.Add(new CensusRow("effects", "other_image_effects", census.ImageEffects.Count));
            rows.Add(new CensusRow("excluded", "UI_or_EnvZone_renderers", census.Excluded));
            rows.Add(new CensusRow("excluded", "renderers_already_off", census.AlreadyOff));
            return rows;
        }

        public static string Names(List<Behaviour> behaviours)
            => behaviours.Count == 0 ? "none" : string.Join(", ", behaviours.Select(b => b.GetType().Name).Distinct());

        private static void AddRenderers(List<CensusRow> rows, string key, List<Renderer> renderers)
        {
            int active = 0, visible = 0, casters = 0;
            var materials = new HashSet<Material>();
            var buffer = new List<Material>();
            foreach (var renderer in renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                active++;
                if (renderer.isVisible) visible++;
                if (renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) casters++;
                renderer.GetSharedMaterials(buffer);
                foreach (var material in buffer)
                    if (material != null) materials.Add(material);
            }
            rows.Add(new CensusRow(key, "renderers", renderers.Count));
            rows.Add(new CensusRow(key, "active", active));
            rows.Add(new CensusRow(key, "visible", visible));
            rows.Add(new CensusRow(key, "cast_shadows", casters));
            rows.Add(new CensusRow(key, "distinct_materials", materials.Count));
        }

        private static void AddLights(List<CensusRow> rows, string key, List<Light> lights)
        {
            int active = 0, shadowed = 0;
            foreach (var light in lights)
            {
                if (light == null || !light.enabled || !light.gameObject.activeInHierarchy) continue;
                active++;
                if (light.shadows != LightShadows.None) shadowed++;
            }
            rows.Add(new CensusRow(key, "lights", lights.Count));
            rows.Add(new CensusRow(key, "active", active));
            rows.Add(new CensusRow(key, "with_shadows", shadowed));
        }
    }
}
