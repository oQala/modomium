using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Cuts the rendering of the world on the desktop screen during the mode (option <c>CutDesktop</c>): the game
    /// camera stays active (<c>Camera.main</c>, read everywhere by the game; sound and HUD positions depend on it) but
    /// draws nothing any more (mask 0, black background, Forward rendering without HDR, image effects off); nor does
    /// the sky camera. The eyes read the original settings here (<see cref="CullingMask"/>, <see cref="WantsEnabled"/>).
    /// The game's graphics options (<c>CameraEffects.ApplySettings</c>) turn effects back on: read again and turned off again.
    /// </summary>
    internal sealed class DesktopCut
    {
        private sealed class Saved
        {
            public int Mask;
            public CameraClearFlags Clear;
            public Color Background;
            public RenderingPath Path;
            public bool Hdr;
        }

        private static DesktopCut s_active;
        private readonly Dictionary<Camera, Saved> m_cameras = new Dictionary<Camera, Saved>();
        private readonly Dictionary<Behaviour, bool> m_effects = new Dictionary<Behaviour, bool>();

        public DesktopCut() => s_active = this;

        /// <summary>A cut still exists (state after stop).</summary>
        public static bool Active => s_active != null;

        public bool IsCut(Camera camera) => camera != null && m_cameras.ContainsKey(camera);

        /// <summary>Cuts <paramref name="source"/> (and its sky); first gives back any other cut camera.</summary>
        public void Apply(Camera source, Camera sky)
        {
            if (IsCut(source))
                return;
            Restore();
            Cut(source);
            if (sky != null)
                Cut(sky);
            foreach (var effect in source.GetComponents<Behaviour>())
                if (effect is MonoBehaviour && !(effect is GameCamera) && !(effect is CameraEffects))
                    m_effects[effect] = effect.enabled;
            SwitchOffEffects();
            Plugin.Log.LogInfo($"VrWindow: desktop screen cut (camera \"{source.name}\", {m_effects.Count} scripts turned off)");
        }

        private void Cut(Camera camera)
        {
            m_cameras[camera] = new Saved
            {
                Mask = camera.cullingMask, Clear = camera.clearFlags, Background = camera.backgroundColor,
                Path = camera.renderingPath, Hdr = camera.allowHDR,
            };
            CutSettings(camera);
        }

        /// <summary><c>depthTextureMode</c> kept: set to None, the menu turned dark in the eyes
        /// (assumed: an effect of the eyes in the menu reads the global depth textures left by this camera; in game the
        /// eyes produce their own). Cost: depth passes of an empty camera, small.</summary>
        private static void CutSettings(Camera camera)
        {
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.renderingPath = RenderingPath.Forward;
            camera.allowHDR = false;
        }

        private void SwitchOffEffects()
        {
            foreach (var effect in m_effects.Keys)
                if (effect != null)
                    effect.enabled = false;
        }

        public int CullingMask(Camera camera) => m_cameras.TryGetValue(camera, out var saved) ? saved.Mask : camera.cullingMask;

        public bool WantsEnabled(Behaviour effect) => m_effects.TryGetValue(effect, out bool on) ? on : effect.enabled;

        /// <summary>Diagnostic dump: game camera rendered as it is for the duration of <paramref name="render"/>, then
        /// cut again (without changing anything that is stored).</summary>
        public void WithOriginal(Action render)
        {
            PutBack();
            try { render(); }
            finally
            {
                foreach (var camera in m_cameras.Keys)
                    if (camera != null)
                        CutSettings(camera);
                SwitchOffEffects();
            }
        }

        private void PutBack()
        {
            foreach (var pair in m_cameras)
            {
                var camera = pair.Key;
                if (camera == null)
                    continue;
                camera.cullingMask = pair.Value.Mask;
                camera.clearFlags = pair.Value.Clear;
                camera.backgroundColor = pair.Value.Background;
                camera.renderingPath = pair.Value.Path;
                camera.allowHDR = pair.Value.Hdr;
            }
            foreach (var pair in m_effects)
                if (pair.Key != null)
                    pair.Key.enabled = pair.Value;
        }

        /// <summary>Puts cameras and effects back as before the cut.</summary>
        public void Restore()
        {
            PutBack();
            if (m_cameras.Count > 0)
                Plugin.Log.LogInfo("VrWindow: desktop screen restored");
            m_cameras.Clear();
            m_effects.Clear();
        }

        public void Dispose()
        {
            Restore();
            if (s_active == this)
                s_active = null;
        }

        /// <summary>Game graphics options applied: effects first put back in their wanted state, then the game's choice
        /// becomes the wanted state for the eyes (effects it does not touch keep theirs).</summary>
        [HarmonyPatch(typeof(CameraEffects), "ApplySettings", new Type[0])]
        private static class ApplySettingsPatch
        {
            private static void Prefix()
            {
                var cut = s_active;
                if (cut == null)
                    return;
                foreach (var pair in cut.m_effects)
                    if (pair.Key != null)
                        pair.Key.enabled = pair.Value;
            }

            private static void Postfix()
            {
                var cut = s_active;
                if (cut == null || cut.m_effects.Count == 0)
                    return;
                foreach (var effect in new List<Behaviour>(cut.m_effects.Keys))
                    if (effect != null)
                        cut.m_effects[effect] = effect.enabled;
                cut.SwitchOffEffects();
            }
        }
    }
}
