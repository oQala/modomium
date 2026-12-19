using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.PostProcessing;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Camera of one eye: clone of the game camera with its image effects (PostProcessing v1, ambient occlusion, depth
    /// of field, etc., kept up to date by <see cref="EyeEffects"/>), without its control scripts (GameCamera,
    /// CameraEffects, audio listener, render scaling) or its children; plus a clone of the sky camera if it counts in
    /// the game's image (<see cref="EyeRig.RenderedSky"/>: never in 1.0.31).
    /// Disabled, rendered by hand (<see cref="Render"/>) into the eye's texture, with an off-axis projection (TAA
    /// included).
    /// </summary>
    internal sealed class EyeCamera
    {
        private static readonly string[] s_renderMessages = { "OnRenderImage", "OnPreRender", "OnPostRender", "OnPreCull" };

        private readonly Camera m_source;
        private readonly Camera m_sky;
        private readonly Camera m_skySource;
        private readonly DesktopCut m_cut;
        private readonly EyeEffects m_effects = new EyeEffects();
        private Frustum m_frustum;

        public RenderTexture Target { get; }
        public Camera Camera { get; }
        public EyeEffects Effects => m_effects;

        /// <param name="cut">Desktop screen cut (original settings of the game camera), or null. The game camera must
        /// be intact when cloned.</param>
        public EyeCamera(Camera source, Camera skySource, string name, int width, int height, DesktopCut cut)
        {
            m_source = source;
            m_cut = cut;
            Target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
            { name = name };
            Target.Create();
            Camera = Clone(source, name);
            Camera.targetTexture = Target;
            EyeAmplify.Eyes.Add(Camera);
            var post = Camera.GetComponent<PostProcessingBehaviour>();
            if (post != null)  // TAA: it replaces the projection with its own, jittered; give it ours to jitter
                post.jitteredMatrixFunc = jitter => ToMatrix(m_frustum.Jittered(jitter.x, jitter.y, width, height));
            if (skySource != null && skySource.targetTexture == null)
            {
                m_skySource = skySource;
                m_sky = new GameObject(name + " (sky)").AddComponent<Camera>();
                m_sky.CopyFrom(skySource);
                m_sky.enabled = false;
                m_sky.targetTexture = Target;
                Object.DontDestroyOnLoad(m_sky.gameObject);
            }
        }

        private Camera Clone(Camera source, string name)
        {
            // Instantiated under an inactive parent: no Awake or OnEnable before the components are sorted.
            var holder = new GameObject("Modomium VrWindow (assembly)");
            holder.SetActive(false);
            var go = Object.Instantiate(source.gameObject, holder.transform);
            go.name = name;
            go.tag = "Untagged";  // Camera.main must stay the game camera
            for (int i = go.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
            var sources = source.GetComponents<Behaviour>();
            var clones = go.GetComponents<Behaviour>();
            var kept = new List<string>();
            for (int i = clones.Length - 1; i >= 0; i--)
            {
                if (clones[i] is Camera)
                    continue;
                if (KeepEffect(clones[i]) && i < sources.Length)
                {
                    m_effects.Add(sources[i], clones[i]);
                    kept.Add(clones[i].GetType().Name);
                }
                else
                    Object.DestroyImmediate(clones[i]);
            }
            var cameras = go.GetComponents<Camera>();
            for (int i = cameras.Length - 1; i > 0; i--)  // clear camera of UpscaledFrameBuffer
                Object.DestroyImmediate(cameras[i]);
            var camera = cameras[0];
            camera.enabled = false;
            camera.depthTextureMode = source.depthTextureMode;
            go.transform.SetParent(null, false);
            Object.DontDestroyOnLoad(go);
            Object.Destroy(holder);
            var off = WorldEyes.EffectsOff();
            kept = kept.ConvertAll(key => off.Contains(key) ? key + " (off, EyeEffectsOff)" : key);
            Plugin.Log.LogInfo($"VrWindow: {name}: effects carried over: {(kept.Count == 0 ? "none" : string.Join(", ", kept))}");
            return camera;
        }

        /// <summary>Keeps the image effects (scripts acting when the camera renders), not the control scripts.</summary>
        private static bool KeepEffect(Behaviour behaviour)
        {
            if (!(behaviour is MonoBehaviour) || behaviour is GameCamera || behaviour is CameraEffects)
                return false;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (var type = behaviour.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                foreach (var message in s_renderMessages)
                    if (type.GetMethod(message, flags | BindingFlags.DeclaredOnly) != null)
                        return true;
            return false;
        }

        /// <param name="behind">Pull-back of the eye behind the game camera (game metres): added to the focus distance.</param>
        public void SyncEffects(ICollection<string> off, double behind) => m_effects.Sync(m_cut, off, (float)behind);

        /// <summary>Renders the eye placed at <paramref name="position"/> with the game camera's rotation.</summary>
        public void Render(Vector3 position, Quaternion rotation, Frustum frustum, Frustum skyFrustum)
        {
            m_frustum = frustum;
            Prepare(Camera, m_source, position, rotation, frustum);
            bool sky = m_sky != null && m_skySource != null;
            if (sky)
                Prepare(m_sky, m_skySource, position, rotation, skyFrustum);
            LastSkyTicks = 0;
            if (sky && m_sky.depth <= Camera.depth)
                RenderSky();
            Camera.Render();
            if (sky && m_sky.depth > Camera.depth)
                RenderSky();
            RenderedFrame = Time.frameCount;
        }

        /// <summary>Duration (<see cref="System.Diagnostics.Stopwatch"/> ticks) of the sky rendering at the last <see cref="Render"/>.</summary>
        public long LastSkyTicks { get; private set; }

        private void RenderSky()
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            m_sky.Render();
            LastSkyTicks = System.Diagnostics.Stopwatch.GetTimestamp() - start;
        }

        /// <summary>Unity frame (<c>Time.frameCount</c>) of this eye's last render, for the periodic summary (eyes sent
        /// from another frame than the submission).</summary>
        public int RenderedFrame { get; private set; } = -1;

        private void Prepare(Camera camera, Camera source, Vector3 position, Quaternion rotation, Frustum frustum)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            // Without the UI layer: the HUD canvases, switched to "Screen Space - Camera" on that layer (UiCapture), are
            // world objects placed in pixels near the origin, which the game camera (full mask) would see.
            camera.cullingMask = (m_cut != null ? m_cut.CullingMask(source) : source.cullingMask) & ~UiCapture.HudLayerMask;
            camera.nearClipPlane = (float)frustum.Near;
            camera.farClipPlane = (float)frustum.Far;
            camera.fieldOfView = source.fieldOfView;
            camera.projectionMatrix = ToMatrix(frustum);
        }

        public static Matrix4x4 ToMatrix(Frustum f)
            => Matrix4x4.Frustum((float)f.Left, (float)f.Right, (float)f.Bottom, (float)f.Top, (float)f.Near, (float)f.Far);

        public void Describe(StringBuilder text)
        {
            VrDump.DescribeCamera(text, Camera);  // projection read after rendering: reset by TAA if active
            text.AppendLine($"  frustum (near plane): left {m_frustum.Left:0.0000} right {m_frustum.Right:0.0000} "
                + $"bottom {m_frustum.Bottom:0.0000} top {m_frustum.Top:0.0000} near {m_frustum.Near:0.###} far {m_frustum.Far:0.#}");
            m_effects.Describe(text);
        }

        public void Destroy()
        {
            EyeAmplify.Eyes.Remove(Camera);
            if (Camera != null)
                Object.Destroy(Camera.gameObject);
            if (m_sky != null)
                Object.Destroy(m_sky.gameObject);
            m_effects.Destroy();
            VrTextures.Free(Target);
        }
    }
}
