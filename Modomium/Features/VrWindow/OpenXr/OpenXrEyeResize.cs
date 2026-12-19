using System;
using System.Collections.Generic;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Eye size change during the session (resolution followed live). Main thread: new staging copies
    /// (<see cref="OpenXrStaging.ResizeEyes"/>) then <see cref="Queue"/>, before the frame's blits. Render thread
    /// (<see cref="Apply"/>, at its place in the queue: after the previous frame's copy, before this one's): new eye
    /// swapchains; the old ones are retired and destroyed a few <c>xrEndFrame</c> later
    /// (<see cref="OpenXrSession.DestroyRetired"/>), or with the session.
    /// No swapchain at the maximum size with a sub-rectangle: wineopenxr handles layer sizes badly
    /// (Proton#10275, #10418).
    /// </summary>
    internal static class OpenXrEyeResize
    {
        /// <summary>A request: size and D3D11 textures of the new staging copies.</summary>
        internal sealed class Request
        {
            public int Width, Height;
            public IntPtr Left, Right;
        }

        /// <summary>Brings the size within the runtime's limits, keeping the proportions; true if reduced.</summary>
        public static bool Fit(OpenXrSession session, ref int width, ref int height)
        {
            double scale = 1.0;
            if (session.MaxSwapchainWidth > 0) scale = Math.Min(scale, session.MaxSwapchainWidth / (double)width);
            if (session.MaxSwapchainHeight > 0) scale = Math.Min(scale, session.MaxSwapchainHeight / (double)height);
            if (scale >= 1.0) return false;
            width = Math.Max(1, (int)(width * scale));
            height = Math.Max(1, (int)(height * scale));
            return true;
        }

        /// <summary>Main thread: queues the request for the render thread (one per event, in order).</summary>
        public static void Queue(OpenXrFrameLoop loop, Request request)
        {
            loop.Resizes.Enqueue(request);
            OpenXrRenderThread.Issue(OpenXrRenderThread.EvResize, loop);
        }

        /// <summary>
        /// Render thread: new eye swapchains, old ones retired, new staging copies adopted.
        /// Failure: eyes no longer copied (the copies no longer have the swapchains' size), error passed up to the
        /// main thread (<see cref="OpenXrFrameLoop.ResizeError"/>), which stops the session.
        /// </summary>
        public static void Apply(OpenXrFrameLoop loop)
        {
            if (!loop.Resizes.TryDequeue(out var request)) return;
            var session = loop.Session;
            XrSwapchain left = null, right = null;
            try
            {
                left = session.CreateSwapchain(request.Width, request.Height);
                right = session.CreateSwapchain(request.Width, request.Height);
                OpenXrStaging.CheckCopy(request.Left, left);
            }
            catch (Exception e)
            {
                session.Retire(left, loop.EndedFrames);  // never referred to: destroyed with the session at the latest
                session.Retire(right, loop.EndedFrames);
                loop.LeftEyeTexture = loop.RightEyeTexture = IntPtr.Zero;
                loop.ResizeError = $"eye swapchains at {request.Width}×{request.Height}: {e.Message}";
                return;
            }
            session.Retire(session.LeftEye, loop.EndedFrames);
            session.Retire(session.RightEye, loop.EndedFrames);
            session.LeftEye = left;
            session.RightEye = right;
            loop.LeftEyeTexture = request.Left;
            loop.RightEyeTexture = request.Right;
            OpenXrRenderThread.Log.Enqueue($"eye swapchains recreated at {request.Width}×{request.Height} "
                + $"({left.Images.Length} images), old ones destroyed in a few frames");
        }

        /// <summary>Render thread, after each successful <c>xrEndFrame</c>: destroys the swapchains retired long enough ago.</summary>
        public static void CollectRetired(OpenXrFrameLoop loop)
        {
            if (loop.Session.RetiredSwapchainCount == 0) return;
            var errors = new List<string>();
            loop.Session.DestroyRetired(loop.EndedFrames, false, errors);
            foreach (var error in errors) OpenXrRenderThread.Warn(error);
        }
    }
}
