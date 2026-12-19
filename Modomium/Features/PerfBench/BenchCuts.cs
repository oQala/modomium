using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Display cut of a category, always restored. <see cref="Apply"/> and <see cref="Restore"/> at the start and end
    /// of a block; <see cref="BeforeRender"/> and <see cref="AfterRender"/> every frame around end-of-frame rendering
    /// (PlayerLoop probes, after every script). <see cref="Restore"/> must give everything back even when called alone.
    /// </summary>
    internal abstract class BenchCut
    {
        protected BenchCut(string key, string label, string means, int count)
        {
            Key = key;
            Label = label;
            Means = means;
            Count = count;
        }

        public string Key { get; }
        public string Label { get; }
        /// <summary>How the cut is made (report).</summary>
        public string Means { get; }
        /// <summary>Objects affected at the census.</summary>
        public int Count { get; }

        public virtual void Apply() { }
        public virtual void BeforeRender() { }
        public virtual void AfterRender() { }
        public abstract void Restore();
    }

    /// <summary>
    /// <c>Renderer.forceRenderingOff</c> set once: a display-only property (neither script culling nor physics), which
    /// the game only writes on the exterior meshes of <c>EnvZone</c>, excluded at the census. A renderer already off is
    /// not touched; on restore, only those we turned off and still off are turned back on.
    /// </summary>
    internal sealed class RendererCut : BenchCut
    {
        private readonly List<Renderer> m_renderers;
        private readonly List<Renderer> m_applied = new List<Renderer>();

        public RendererCut(string key, string label, List<Renderer> renderers)
            : base(key, label, "Renderer.forceRenderingOff", renderers.Count) => m_renderers = renderers;

        public override void Apply()
        {
            m_applied.Clear();
            foreach (var renderer in m_renderers)
            {
                if (renderer == null || renderer.forceRenderingOff) continue;
                renderer.forceRenderingOff = true;
                m_applied.Add(renderer);
            }
        }

        public override void Restore()
        {
            foreach (var renderer in m_applied)
                if (renderer != null && renderer.forceRenderingOff) renderer.forceRenderingOff = false;
            m_applied.Clear();
        }
    }

    /// <summary>
    /// Lights turned off (<c>enabled</c>) or stripped of shadows (<c>shadows</c>) only during end-of-frame rendering,
    /// values read just before and given back just after: <c>LightLod</c> (a coroutine that toggles these two
    /// properties) and <c>LightFlicker</c> never see the cut.
    /// </summary>
    internal sealed class LightCut : BenchCut
    {
        private readonly List<Light> m_lights;
        private readonly bool m_shadowsOnly;
        private readonly List<Light> m_touched = new List<Light>();
        private readonly List<LightShadows> m_shadows = new List<LightShadows>();

        public LightCut(string key, string label, List<Light> lights, bool shadowsOnly)
            : base(key, label, shadowsOnly ? "Light.shadows = None during rendering" : "Light.enabled = false during rendering", lights.Count)
        {
            m_lights = lights;
            m_shadowsOnly = shadowsOnly;
        }

        public override void BeforeRender()
        {
            AfterRender();
            foreach (var light in m_lights)
            {
                if (light == null) continue;
                if (m_shadowsOnly)
                {
                    if (light.shadows == LightShadows.None) continue;
                    m_shadows.Add(light.shadows);
                    light.shadows = LightShadows.None;
                }
                else
                {
                    if (!light.enabled) continue;
                    light.enabled = false;
                }
                m_touched.Add(light);
            }
        }

        public override void AfterRender()
        {
            for (int i = 0; i < m_touched.Count; i++)
            {
                var light = m_touched[i];
                if (light == null) continue;
                if (m_shadowsOnly) { if (light.shadows == LightShadows.None) light.shadows = m_shadows[i]; }
                else if (!light.enabled) light.enabled = true;
            }
            m_touched.Clear();
            m_shadows.Clear();
        }

        public override void Restore() => AfterRender();
    }

    /// <summary>Layer removed from the cameras' culling mask during end-of-frame rendering (grass: drawn by
    /// <c>Graphics.DrawMeshInstanced</c> on the <c>InstanceRenderer</c> layer, with no renderer to cut).</summary>
    internal sealed class LayerCut : BenchCut
    {
        private readonly List<Camera> m_cameras;
        private readonly int m_bit;
        private readonly List<Camera> m_touched = new List<Camera>();

        public LayerCut(string key, string label, List<Camera> cameras, int layer, int count)
            : base(key, label, $"layer {LayerMask.LayerToName(layer)} removed from Camera.cullingMask during rendering", count)
        {
            m_cameras = cameras;
            m_bit = 1 << layer;
        }

        public override void BeforeRender()
        {
            AfterRender();
            foreach (var camera in m_cameras)
            {
                if (camera == null || (camera.cullingMask & m_bit) == 0) continue;
                camera.cullingMask &= ~m_bit;
                m_touched.Add(camera);
            }
        }

        public override void AfterRender()
        {
            foreach (var camera in m_touched)
                if (camera != null && (camera.cullingMask & m_bit) == 0) camera.cullingMask |= m_bit;
            m_touched.Clear();
        }

        public override void Restore() => AfterRender();
    }

    /// <summary>
    /// Display components (camera image effects, canvases) disabled for the whole block: toggling them every frame
    /// would rerun their <c>OnEnable</c> (resources, history, canvas rebuild). Set back to false before each render if
    /// the game turned them on in the meantime (e.g. <c>CameraEffects.ApplySettings</c> on a settings change); on
    /// restore, turned back on only if still off.
    /// </summary>
    internal sealed class BehaviourCut : BenchCut
    {
        private readonly List<Behaviour> m_behaviours;
        private readonly List<Behaviour> m_applied = new List<Behaviour>();

        public BehaviourCut(string key, string label, string means, List<Behaviour> behaviours)
            : base(key, label, means, behaviours.Count) => m_behaviours = behaviours;

        public override void Apply()
        {
            m_applied.Clear();
            foreach (var behaviour in m_behaviours)
            {
                if (behaviour == null || !behaviour.enabled) continue;
                behaviour.enabled = false;
                m_applied.Add(behaviour);
            }
        }

        public override void BeforeRender()
        {
            foreach (var behaviour in m_applied)
                if (behaviour != null && behaviour.enabled) behaviour.enabled = false;
        }

        public override void Restore()
        {
            foreach (var behaviour in m_applied)
                if (behaviour != null && !behaviour.enabled) behaviour.enabled = true;
            m_applied.Clear();
        }
    }
}
