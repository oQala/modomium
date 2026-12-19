using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Modomium.Features.PerfBench
{
    /// <summary>Renderer families, in classification priority order (a renderer goes to the first one that claims it).</summary>
    internal enum RendererKind { Particles, Characters, Items, Pieces, Terrain, Water, Trees, WorldObjects, Other }

    /// <summary>
    /// Scene census at the start of the bench (one hitch, outside measurement): renderers sorted by family from the
    /// nearest game component among their parents, lights, root canvases, image effects of the game camera, grass.
    /// Read only. Objects that appear later are not covered by the cuts.
    /// </summary>
    internal sealed class SceneCensus
    {
        public readonly Dictionary<RendererKind, List<Renderer>> Renderers = new Dictionary<RendererKind, List<Renderer>>();
        public readonly List<Light> PointLights = new List<Light>(), SunLights = new List<Light>();
        public readonly List<Behaviour> Canvases = new List<Behaviour>();
        public readonly List<Behaviour> Ao = new List<Behaviour>(), PostStack = new List<Behaviour>(), ImageEffects = new List<Behaviour>();
        public readonly List<Camera> GrassCameras = new List<Camera>();
        public int GrassLayer = -1, GrassRenderers, GrassInstances, Excluded, AlreadyOff, LightLods;
        public Camera MainCamera;

        public static SceneCensus Take()
        {
            var census = new SceneCensus();
            census.ClassifyRenderers();
            census.FindLights();
            census.FindCanvases();
            census.FindCameraEffects();
            census.FindGrass();
            return census;
        }

        private void ClassifyRenderers()
        {
            foreach (RendererKind kind in Enum.GetValues(typeof(RendererKind)))
                Renderers[kind] = new List<Renderer>();
            var excluded = new HashSet<Renderer>();
            foreach (var zone in Object.FindObjectsByType<EnvZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (zone.m_exteriorMesh != null) excluded.Add(zone.m_exteriorMesh);
            var kinds = new Dictionary<Renderer, RendererKind>();
            var all = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var renderer in all)
                if (renderer is ParticleSystemRenderer) kinds[renderer] = RendererKind.Particles;
            Claim<Smoke>(kinds, RendererKind.Particles);
            Claim<Character>(kinds, RendererKind.Characters);
            Claim<ItemDrop>(kinds, RendererKind.Items);
            Claim<Piece>(kinds, RendererKind.Pieces);
            Claim<Heightmap>(kinds, RendererKind.Terrain);
            Claim<WaterVolume>(kinds, RendererKind.Water);
            Claim<TreeBase>(kinds, RendererKind.Trees);
            Claim<TreeLog>(kinds, RendererKind.Trees);
            Claim<ZNetView>(kinds, RendererKind.WorldObjects);
            int water = LayerMask.NameToLayer("Water"), ui = LayerMask.NameToLayer("UI");
            foreach (var renderer in all)
            {
                if (excluded.Contains(renderer) || renderer.gameObject.layer == ui) { Excluded++; continue; }
                if (renderer.forceRenderingOff) { AlreadyOff++; continue; }
                if (!kinds.TryGetValue(renderer, out var kind))
                    kind = renderer.gameObject.layer == water ? RendererKind.Water : RendererKind.Other;
                Renderers[kind].Add(renderer);
            }
        }

        private static void Claim<T>(Dictionary<Renderer, RendererKind> kinds, RendererKind kind) where T : Component
        {
            var buffer = new List<Renderer>();
            foreach (var owner in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                owner.GetComponentsInChildren(true, buffer);
                foreach (var renderer in buffer)
                    if (!kinds.ContainsKey(renderer)) kinds[renderer] = kind;
            }
        }

        private void FindLights()
        {
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional) SunLights.Add(light);
                else if (light.type == LightType.Point || light.type == LightType.Spot) PointLights.Add(light);
            }
            LightLods = Object.FindObjectsByType<LightLod>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
        }

        private void FindCanvases()
        {
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.enabled) Canvases.Add(canvas);
        }

        /// <summary>Effects of the game camera: ambient occlusion, PPv1 stack, and any other component with
        /// <c>OnRenderImage</c> or known as an image effect (except <c>UpscaledFrameBuffer</c>, which carries the image itself).</summary>
        private void FindCameraEffects()
        {
            MainCamera = GameCamera.instance != null ? GameCamera.instance.m_camera : Camera.main;
            if (MainCamera == null) return;
            foreach (var behaviour in MainCamera.GetComponents<Behaviour>())
            {
                if (behaviour == null || !behaviour.enabled) continue;
                string name = behaviour.GetType().Name;
                if (name == "AmplifyOcclusionEffect") Ao.Add(behaviour);
                else if (name == "PostProcessingBehaviour") PostStack.Add(behaviour);
                else if (name != "UpscaledFrameBuffer" && IsImageEffect(behaviour.GetType())) ImageEffects.Add(behaviour);
            }
        }

        private static readonly HashSet<string> s_knownEffects = new HashSet<string>
            { "DepthOfField", "SunShafts", "HeatDistortImageEffect", "ShieldDomeImageEffect" };

        private static bool IsImageEffect(Type type)
        {
            if (s_knownEffects.Contains(type.Name)) return true;
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                if (t.GetMethod("OnRenderImage", any | System.Reflection.BindingFlags.DeclaredOnly) != null) return true;
            return false;
        }

        private void FindGrass()
        {
            GrassLayer = LayerMask.NameToLayer("InstanceRenderer");
            foreach (var instances in Object.FindObjectsByType<InstanceRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!instances.enabled) continue;
                GrassRenderers++;
                GrassInstances += instances.m_instanceCount;
            }
            if (GrassLayer < 0) return;
            foreach (var camera in Camera.allCameras)
                if ((camera.cullingMask & (1 << GrassLayer)) != 0) GrassCameras.Add(camera);
        }
    }
}
