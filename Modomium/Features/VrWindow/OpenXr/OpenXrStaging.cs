using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Staging copies, at the size and format of the swapchains (RGBA8 sRGB, no MSAA nor mipmap): the feature's
    /// images (any size, HDR included) are blitted into them on the main thread, flipped if needed, then copied as
    /// they are by <c>CopyResource</c> on the render thread. Native pointers read only once
    /// (<c>GetNativeTexturePtr</c> syncs with the render thread).
    /// </summary>
    internal sealed class OpenXrStaging
    {
        /// <summary>DXGI formats of the RGBA8 family (TYPELESS, UNORM, UNORM_SRGB): the only ones compatible with each other.</summary>
        private const uint Rgba8Typeless = 27, Rgba8Srgb = 29;

        public RenderTexture Left, Right, Hud;
        public IntPtr LeftPtr, RightPtr, HudPtr;

        /// <summary>Creates the three copies and checks they are compatible with the swapchain images.</summary>
        public static OpenXrStaging Create(OpenXrSession session)
        {
            var staging = new OpenXrStaging();
            try
            {
                staging.Left = Make(session.LeftEye, "OpenXR left eye", out staging.LeftPtr);
                staging.Right = Make(session.RightEye, "OpenXR right eye", out staging.RightPtr);
                staging.Hud = Make(session.Hud, "OpenXR HUD", out staging.HudPtr);
                CheckCopy(staging.LeftPtr, session.LeftEye);
                CheckCopy(staging.HudPtr, session.Hud);
                return staging;
            }
            catch (Exception)
            {
                staging.Destroy();
                throw;
            }
        }

        private static RenderTexture Make(XrSwapchain swapchain, string name, out IntPtr native)
            => Make(swapchain.Width, swapchain.Height, name, out native);

        /// <summary>
        /// Eye size changed during the session: new copies of both eyes, old ones freed (their GPU release goes
        /// through the render thread's queue, behind the already queued copies that refer to them).
        /// The swapchains follow on the render thread (<see cref="OpenXrEyeResize"/>).
        /// </summary>
        public OpenXrEyeResize.Request ResizeEyes(int width, int height)
        {
            var left = Make(width, height, "OpenXR left eye", out var leftPtr);
            var right = Make(width, height, "OpenXR right eye", out var rightPtr);
            VrTextures.Free(Left);
            VrTextures.Free(Right);
            Left = left;
            Right = right;
            LeftPtr = leftPtr;
            RightPtr = rightPtr;
            return new OpenXrEyeResize.Request { Width = width, Height = height, Left = leftPtr, Right = rightPtr };
        }

        private static RenderTexture Make(int width, int height, string name, out IntPtr native)
        {
            var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32,
                                            RenderTextureReadWrite.sRGB)
            {
                name = name,
                antiAliasing = 1,
                useMipMap = false,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.Create();
            native = texture.GetNativeTexturePtr();
            return texture;
        }

        /// <summary>
        /// <c>CopyResource</c> requires the same size, the same sampling and the same format family, otherwise the
        /// driver's behaviour is undefined: explicit refusal rather than a crash.
        /// </summary>
        public static void CheckCopy(IntPtr source, XrSwapchain swapchain)
        {
            var from = D3D11Interop.GetDesc(source);
            var to = D3D11Interop.GetDesc(swapchain.Images[0]);
            bool family = from.Format >= Rgba8Typeless && from.Format <= Rgba8Srgb &&
                          to.Format >= Rgba8Typeless && to.Format <= Rgba8Srgb;
            if (!family || from.Width != to.Width || from.Height != to.Height || from.SampleCount != to.SampleCount)
                throw new InvalidOperationException(
                    $"cannot copy into the swapchain: source {from.Width}×{from.Height} format {from.Format} " +
                    $"×{from.SampleCount}, image {to.Width}×{to.Height} format {to.Format} ×{to.SampleCount}");
        }

        /// <summary>Blit of <paramref name="source"/> into <paramref name="target"/>, flipped vertically if requested.</summary>
        public static void Blit(Texture source, RenderTexture target, bool flipY)
        {
            if (flipY) Graphics.Blit(source, target, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(source, target);
        }

        private static Material s_black;

        /// <summary>
        /// One-pixel black border around <paramref name="target"/> (projection layer): what the compositor shows
        /// outside the declared field of view is not documented for SteamVR; if it stretches the image's edge (clamped
        /// sampling), black shows instead of streaks.
        /// </summary>
        public static void BlackBorder(RenderTexture target)
        {
            if (s_black == null)
            {
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null) return;
                s_black = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, target.width, 0, target.height);
            s_black.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(Color.black);
            float w = target.width, h = target.height;
            Rect(0, 0, w, 1);
            Rect(0, h - 1, w, h);
            Rect(0, 0, 1, h);
            Rect(w - 1, 0, w, h);
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = previous;
        }

        private static void Rect(float x0, float y0, float x1, float y1)
        {
            GL.Vertex3(x0, y0, 0);
            GL.Vertex3(x0, y1, 0);
            GL.Vertex3(x1, y1, 0);
            GL.Vertex3(x1, y0, 0);
        }

        /// <summary>
        /// Main thread, after the session's destruction is queued: the GPU release goes through the same queue, behind
        /// the last copies.
        /// </summary>
        public void Destroy()
        {
            foreach (var texture in new[] { Left, Right, Hud })
                VrTextures.Free(texture);
            Left = Right = Hud = null;
            LeftPtr = RightPtr = HudPtr = IntPtr.Zero;
            if (s_black != null) Object.Destroy(s_black);
            s_black = null;
        }
    }
}
