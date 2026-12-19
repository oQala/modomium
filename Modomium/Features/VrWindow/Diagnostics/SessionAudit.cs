using System;
using System.Text;
using Modomium.Features.VrWindow.OpenXr;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using static System.FormattableString;
using Object = UnityEngine.Object;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// State of what a session leaves behind, logged before each start and two frames after each stop (deferred
    /// destructions done): mod objects and subscriptions still alive, global settings, game camera, render textures of
    /// the whole game, video memory. N on/off cycles must give back the state from before the first start; a
    /// difference points at the leak.
    /// </summary>
    internal static class SessionAudit
    {
        private const string Prefix = "Modomium VrWindow", StagingPrefix = "OpenXR";
        private const double Mega = 1024.0 * 1024.0;
        private static IntPtr s_device;

        /// <param name="when">"before session N" or "after stop N" (log markers).</param>
        public static void Log(string when) => Plugin.Log.LogInfo($"VrWindow: state {when}: {Describe()}");

        private static string Describe()
        {
            var text = new StringBuilder();
            text.Append($"mod cameras {OurCameras()}, ");
            AppendTextures(text);
            text.Append($"Camera.onPreCull subscribers {Count(Camera.onPreCull)} / onPostRender {Count(Camera.onPostRender)}, ");
            text.Append($"Amplify eyes {EyeAmplify.Eyes.Count}, canvases left in Screen Space - Camera without a camera "
                + $"or on ours {StrandedCanvases()}, registered OpenXR sessions {OpenXrRenderThread.LoopCount} "
                + $"(instance {(OpenXrSession.InstanceAlive ? "alive" : "none")}), desktop cut "
                + $"{(DesktopCut.Active ? "active" : "none")}, imposed pacing {(FramePacing.Active ? "yes" : "no")}; ");
            text.Append($"vSyncCount {QualitySettings.vSyncCount}, targetFrameRate {Application.targetFrameRate}, "
                + $"runInBackground {Application.runInBackground}; ");
            AppendGameCamera(text);
            return text.Append("; ").Append(VideoMemoryText()).ToString();
        }

        private static int Count(Delegate callback) => callback == null ? 0 : callback.GetInvocationList().Length;

        private static int OurCameras()
        {
            int count = 0;
            foreach (var camera in Resources.FindObjectsOfTypeAll<Camera>())
                if (camera.name.StartsWith(Prefix, StringComparison.Ordinal))
                    count++;
            return count;
        }

        /// <summary>Created render textures (approximate size: format, depth, MSAA, mipmaps), of the mod and of the whole game.</summary>
        private static void AppendTextures(StringBuilder text)
        {
            int all = 0, ours = 0;
            double allMb = 0, oursMb = 0;
            foreach (var texture in Resources.FindObjectsOfTypeAll<RenderTexture>())
            {
                if (!texture.IsCreated())
                    continue;
                double mb = Megabytes(texture);
                all++;
                allMb += mb;
                if (texture.name.StartsWith(Prefix, StringComparison.Ordinal) || texture.name.StartsWith(StagingPrefix, StringComparison.Ordinal))
                {
                    ours++;
                    oursMb += mb;
                }
            }
            text.Append(Invariant($"render textures of the mod {ours} ({oursMb:0} MB), of the whole game {all} (~{allMb:0} MB), "));
        }

        private static double Megabytes(RenderTexture texture)
        {
            double layers = texture.dimension == TextureDimension.Cube ? 6 : Math.Max(1, texture.volumeDepth);
            double pixels = (double)texture.width * texture.height * layers * Math.Max(1, texture.antiAliasing);
            double bytes = pixels * (GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat) + (texture.depth > 0 ? 4 : 0));
            return (texture.useMipMap ? bytes * 4 / 3 : bytes) / Mega;
        }

        private static int StrandedCanvases()
        {
            int count = 0;
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceCamera
                    && (canvas.worldCamera == null || canvas.worldCamera.name.StartsWith(Prefix, StringComparison.Ordinal)))
                    count++;
            return count;
        }

        private static void AppendGameCamera(StringBuilder text)
        {
            var camera = GameCamera.instance != null ? GameCamera.instance.GetComponent<Camera>() : Camera.main;
            if (camera == null)
            {
                text.Append("game camera: none");
                return;
            }
            int on = 0, all = 0;
            foreach (var script in camera.GetComponents<MonoBehaviour>())
                if (script != null)
                {
                    all++;
                    if (script.enabled) on++;
                }
            text.Append($"game camera \"{camera.name}\" {camera.renderingPath}, HDR {camera.allowHDR}, mask 0x{camera.cullingMask:X}, "
                + $"clear {camera.clearFlags}, depth textures {camera.depthTextureMode}, active scripts {on}/{all}, "
                + $"target {(camera.targetTexture == null ? "screen" : camera.targetTexture.name)}");
        }

        /// <summary>Video memory of the game and budget granted by the system (<see cref="D3D11Interop.VideoMemory"/>);
        /// Windows game on Direct3D 11 only.</summary>
        public static string VideoMemoryText()
        {
            var memory = VideoMemory();
            return memory == null ? "VRAM unreadable"
                : Invariant($"game VRAM {memory.Value.Usage / Mega:0} MB, budget {memory.Value.Budget / Mega:0} MB");
        }

        private static (ulong Usage, ulong Budget)? VideoMemory()
        {
            if (!OpenXrBackend.PlatformSupported)
                return null;
            try
            {
                // A reference to the game's device kept until Unload: GetNativeTexturePtr waits for the render thread.
                if (s_device == IntPtr.Zero)
                    s_device = D3D11Interop.GetDevice(Texture2D.whiteTexture.GetNativeTexturePtr());
                return D3D11Interop.VideoMemory(s_device);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void Unload()
        {
            D3D11Interop.Release(s_device);
            s_device = IntPtr.Zero;
        }
    }
}
