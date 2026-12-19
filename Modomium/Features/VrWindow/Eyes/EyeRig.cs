using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// The two eye cameras of a game camera, recreated when the game camera (scene change) or the requested image size
    /// changes.
    /// </summary>
    internal sealed class EyeRig
    {
        private readonly EyeCamera[] m_eyes = new EyeCamera[2];
        private readonly int m_width, m_height;
        private readonly Camera m_gameSky, m_sky;  // the game's sky; the one reproduced in the eyes (null if not rendered)
        private readonly CameraClearFlags m_mainClear;
        private readonly Stopwatch m_watch = new Stopwatch();
        private readonly PullBackLimit m_limit = new PullBackLimit();

        public Camera Source { get; }
        /// <summary>Duration (ms, CPU) of the last rendering of both eyes.</summary>
        public double LastRenderMs { get; private set; }
        /// <summary>Share (ms) of the eyes' sky cameras in <see cref="LastRenderMs"/>.</summary>
        public double LastSkyMs { get; private set; }

        /// <param name="sky">The game's sky camera (<c>GameCamera.m_skyCamera</c>), or null (menus).
        /// <paramref name="source"/> must be intact (not cut by <see cref="DesktopCut"/>).</param>
        public EyeRig(Camera source, Camera sky, int width, int height, DesktopCut cut)
        {
            Source = source;
            m_width = width;
            m_height = height;
            m_gameSky = sky;
            m_mainClear = source.clearFlags;  // game camera intact here (WorldEyes.EnsureRig)
            m_sky = RenderedSky(sky, m_mainClear);
            m_eyes[0] = new EyeCamera(Source, m_sky, "Modomium VrWindow left eye", width, height, cut);
            m_eyes[1] = new EyeCamera(Source, m_sky, "Modomium VrWindow right eye", width, height, cut);
            Plugin.Log.LogInfo($"VrWindow: eyes of \"{source.name}\" {width}×{height} px each, "
                + $"{Source.actualRenderingPath}, HDR {Source.allowHDR}, clear {Source.clearFlags}, depth "
                + $"{Source.depth}; sky: {Sky(sky)}{(sky != null && m_sky == null ? ", not rendered in the eyes" : "")}; color space {QualitySettings.activeColorSpace}");
        }

        /// <summary>Sky camera to reproduce in the eyes: only if the game renders it itself and the game camera (clear
        /// <paramref name="mainClear"/>, taken before any cut) keeps its image instead of clearing it.
        /// Valheim's ("SkyboxCamera" of <c>_GameMain</c>, layer 19, Deferred HDR) is inactive in the prefab, no game code
        /// activates it (1.0.31), and the game camera clears with Skybox then draws that layer itself.
        /// Its clone, rendered before each eye then cleared by the eye, cost 3 to 11 ms per frame for nothing.</summary>
        public static Camera RenderedSky(Camera sky, CameraClearFlags mainClear)
            => sky != null && sky.isActiveAndEnabled && sky.targetTexture == null
               && (mainClear == CameraClearFlags.Depth || mainClear == CameraClearFlags.Nothing) ? sky : null;

        private static string Sky(Camera sky) => sky == null ? "no camera"
            : $"{(sky.isActiveAndEnabled ? "active" : "inactive in the game")}, clear {sky.clearFlags}, "
              + $"depth {sky.depth}, target {(sky.targetTexture == null ? "screen" : sky.targetTexture.name)}";

        public bool Matches(Camera source, Camera sky, int width, int height)
            => Source == source && m_sky == RenderedSky(sky, m_mainClear) && m_width == width && m_height == height;

        /// <summary>Image of eye <paramref name="i"/> (0 left, 1 right), rendered by <see cref="Render"/>.</summary>
        public RenderTexture Eye(int i) => m_eyes[i].Target;

        public EyeCamera Camera(int i) => m_eyes[i];

        /// <summary>Renders both eyes. <paramref name="deltas"/>: eyes in the window frame (real metres);
        /// <paramref name="effectsOff"/>: effects turned off in the eyes (<see cref="EyeEffects"/>).</summary>
        public void Render(Vec3[] deltas, WindowShot shot, ICollection<string> effectsOff)
        {
            m_watch.Restart();
            var transform = Source.transform;
            double pullBack = m_limit.Apply(transform, shot.PullBack);
            EyeShadows.Apply(transform.position);  // lighter shadows for the eyes only
            try { RenderEyes(deltas, shot, effectsOff, pullBack); }
            finally { EyeShadows.Restore(); }
            LastRenderMs = m_watch.Elapsed.TotalMilliseconds;
            LastSkyMs = (m_eyes[0].LastSkyTicks + m_eyes[1].LastSkyTicks) * 1000.0 / Stopwatch.Frequency;
        }

        private void RenderEyes(Vec3[] deltas, WindowShot shot, ICollection<string> effectsOff, double pullBack)
        {
            var transform = Source.transform;
            var sky = m_sky;
            var frame = shot.View;
            double sigma = shot.Sigma;
            for (int i = 0; i < 2; i++)
            {
                Vec3 d = deltas[i];
                double forward = sigma * d.Z - pullBack;  // the eye's advance over the game camera, along the axis
                Vector3 local = new Vector3((float)(sigma * d.X), (float)(sigma * d.Y), (float)forward);
                Vector3 position = transform.position + transform.rotation * local;
                var planes = WindowShot.Planes(Source.nearClipPlane, Source.farClipPlane, forward);
                var frustum = WindowMath.OffAxis(d, frame.Width, frame.Height, frame.Distance, frame.CenterY, planes.Near, planes.Far);
                var skyFrustum = sky == null ? frustum
                    : WindowMath.OffAxis(d, frame.Width, frame.Height, frame.Distance, frame.CenterY, sky.nearClipPlane, sky.farClipPlane);
                m_eyes[i].SyncEffects(effectsOff, -forward);
                m_eyes[i].Render(position, transform.rotation, frustum, skyFrustum);
            }
        }

        public void Describe(StringBuilder text)
        {
            text.AppendLine("Game sky camera: " + Sky(m_gameSky));
            EyeShadows.Describe(text);
            text.AppendLine($"Eye pull-back: wanted {m_limit.Wanted:0.00} m, applied {m_limit.Applied:0.00} m "
                + "(limited by scenery, ground and water behind the game camera)");
            for (int i = 0; i < 2; i++)
            {
                text.AppendLine(i == 0 ? "Left eye:" : "Right eye:");
                m_eyes[i].Describe(text);
            }
        }

        public void Destroy()
        {
            foreach (var eye in m_eyes)
                eye?.Destroy();
        }
    }
}
