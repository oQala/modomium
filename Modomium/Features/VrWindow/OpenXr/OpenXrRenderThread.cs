// Render-thread design ported from LMD-VR (https://github.com/visual-gh/LMD-VR), MIT licence,
// Copyright (c) 2026 LMD VR contributors. See THIRD-PARTY-NOTICES.md at the repository root.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Work on Unity's render thread, through <see cref="GL.IssuePluginEvent(IntPtr, int)"/>: <c>xrBeginFrame</c>,
    /// copies into the swapchains (<c>CopyResource</c>, on the immediate context, which only this thread may touch), layers (<see cref="OpenXrLayers"/>),
    /// <c>xrEndFrame</c>, <c>xrEndSession</c> and the final destruction. These events go through the same queue as
    /// the render commands: the copy follows the blits of the images, the destruction follows the last frame.
    /// Managed callback: a static delegate (never collected, even after a hot reload: the assembly stays loaded)
    /// turned into a native pointer; Mono attaches the render thread by itself on its first call.
    /// Not checked in game (inferred): a Unity forum thread (2019) reports a freeze when the game closes after such a
    /// callback under Mono (render thread left attached, <c>mono_thread_suspend_all_other_threads</c> waits for it);
    /// to be measured on the first exit with VR started. Fallback: <c>-force-gfx-direct</c> (rendering on the main
    /// thread, callback called synchronously, no foreign thread any more).
    /// </summary>
    internal static class OpenXrRenderThread
    {
        public const int EvBegin = 1, EvSubmit = 2, EvEndSession = 3, EvShutdown = 4, EvResize = 5;
        private const int MaxLoggedFailures = 20;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void RenderEventFn(int eventId);

        private static readonly RenderEventFn s_callback = OnRenderEvent;
        private static readonly IntPtr s_callbackPtr = Marshal.GetFunctionPointerForDelegate(s_callback);
        private static readonly Dictionary<int, OpenXrFrameLoop> s_loops = new Dictionary<int, OpenXrFrameLoop>();
        private static int s_nextId;
        private static int s_failures;

        /// <summary>Log of the render and worker threads, emptied on the main thread by the backend.</summary>
        public static readonly ConcurrentQueue<string> Log = new ConcurrentQueue<string>();

        /// <summary>Frame loops still registered (one per session not destroyed yet; stop state).</summary>
        public static int LoopCount
        {
            get { lock (s_loops) return s_loops.Count; }
        }

        public static int Register(OpenXrFrameLoop loop)
        {
            lock (s_loops)
            {
                int id = s_nextId = (s_nextId + 1) & 0xFFFF;
                s_loops[id] = loop;
                return id;
            }
        }

        /// <summary>Main thread: puts an event in the render thread's queue.</summary>
        public static void Issue(int kind, OpenXrFrameLoop loop, int slot = 0) =>
            GL.IssuePluginEvent(s_callbackPtr, (kind << 28) | (loop.Id << 8) | (slot & 0xFF));

        public static void Warn(string message)
        {
            if (Interlocked.Increment(ref s_failures) <= MaxLoggedFailures) Log.Enqueue(message);
        }

        private static void OnRenderEvent(int eventId)
        {
            try
            {
                OpenXrFrameLoop loop;
                lock (s_loops)
                    if (!s_loops.TryGetValue((eventId >> 8) & 0xFFFF, out loop)) return;
                int slot = eventId & 0xFF;
                switch (eventId >> 28)
                {
                    case EvBegin: Begin(loop, slot); break;
                    case EvSubmit: Submit(loop, slot); break;
                    case EvEndSession: EndSession(loop); break;
                    case EvShutdown: Shutdown(loop); break;
                    case EvResize: OpenXrEyeResize.Apply(loop); break;
                }
            }
            catch (Exception e)
            {
                Warn("render thread: " + e);
            }
        }

        private static void Begin(OpenXrFrameLoop loop, int slot)
        {
            var info = new XrHeader(XrType.FrameBeginInfo);
            int result = loop.Session.Api.BeginFrame(loop.Session.Session, ref info);
            loop.Slots[slot].Began = result >= 0;
            if (result < 0) Warn($"xrBeginFrame: {result}");
        }

        private static void Submit(OpenXrFrameLoop loop, int slotIndex)
        {
            Thread.MemoryBarrier();
            var slot = loop.Slots[slotIndex];
            if (!slot.Began) return;
            slot.Began = false;
            var session = loop.Session;
            var request = slot.Layers;
            var layers = loop.Layers;
            layers.Clear();
            int copied = 0;
            bool indexMismatch = false;
            if (slot.ShouldRender && request.Eyes)
                copied = CopyEyes(loop, out indexMismatch);
            if (copied == 2) AddEyes(layers, session, request);
            if (slot.ShouldRender && request.Hud && Copy(loop, session.Hud, loop.HudTexture, out _))
                layers.AddQuad(OpenXrLayers.Quad(request.Space, OpenXrLayers.Image(session.Hud), XrConst.EyeVisibilityBoth,
                                                 request.HudPose, request.HudSize, request.HudFlags));
            EndFrame(loop, slot, copied, indexMismatch);
        }

        /// <summary>One swapchain per eye: two copies (image indices compared for the measurements).</summary>
        private static int CopyEyes(OpenXrFrameLoop loop, out bool indexMismatch)
        {
            indexMismatch = false;
            var session = loop.Session;
            if (!Copy(loop, session.LeftEye, loop.LeftEyeTexture, out uint left)) return 0;
            if (!Copy(loop, session.RightEye, loop.RightEyeTexture, out uint right)) return 1;
            indexMismatch = left != right;
            return 2;
        }

        /// <summary>Eye layers: one projection with two views (pose and angles of each eye at render time) or two
        /// quads at the frame pose. Projection first: a single quad (HUD) may follow (<see cref="OpenXrLayers"/>).</summary>
        private static void AddEyes(OpenXrLayers layers, OpenXrSession session, XrLayerRequest request)
        {
            var left = OpenXrLayers.Image(session.LeftEye);
            var right = OpenXrLayers.Image(session.RightEye);
            if (request.Projection)
            {
                layers.AddProjection(request.Space, OpenXrLayers.View(left, request.LeftPose, request.LeftFov),
                                     OpenXrLayers.View(right, request.RightPose, request.RightFov));
                return;
            }
            layers.AddQuad(OpenXrLayers.Quad(request.Space, left, XrConst.EyeVisibilityLeft, request.FramePose, request.FrameSize, 0));
            layers.AddQuad(OpenXrLayers.Quad(request.Space, right, XrConst.EyeVisibilityRight, request.FramePose, request.FrameSize, 0));
        }

        private static void EndFrame(OpenXrFrameLoop loop, FrameSlot slot, int eyesCopied, bool indexMismatch)
        {
            var session = loop.Session;
            int count = loop.Layers.Count;
            long now = 0;
            bool clock = session.Clock != null && session.Clock.TryNow(out now);
            long start = Stopwatch.GetTimestamp();
            var end = new XrFrameEndInfo
            {
                Type = XrType.FrameEndInfo,
                DisplayTime = slot.DisplayTime,
                EnvironmentBlendMode = XrConst.EnvironmentBlendModeOpaque,
                LayerCount = (uint)count,
                Layers = loop.Layers.Pointers,
            };
            int result = session.Api.EndFrame(session.Session, ref end);
            if (result < 0)
            {
                Warn($"xrEndFrame: {result}");
                return;
            }
            loop.Stats.Ended(slot.UnityFrame, eyesCopied, indexMismatch, loop.Layers.HasProjection, Stopwatch.GetTimestamp() - start);
            if (clock && count > 0) loop.Stats.Margin(slot.DisplayTime - now);
            if (count > 0 && loop.SubmittedFrames++ == 0) Log.Enqueue("first image sent to the headset");
            loop.EndedFrames++;
            OpenXrEyeResize.CollectRetired(loop);
        }

        /// <summary>Copies <paramref name="source"/> into the next image of the swapchain; <paramref name="index"/>:
        /// image used (measurements).</summary>
        private static bool Copy(OpenXrFrameLoop loop, XrSwapchain swapchain, IntPtr source, out uint index)
        {
            index = 0;
            if (swapchain == null || source == IntPtr.Zero || !Acquire(loop, swapchain, out index)) return false;
            var session = loop.Session;
            session.CopyResource(session.Context, swapchain.Images[index], source);
            Release(loop, swapchain);
            return true;
        }

        /// <summary><c>xrAcquireSwapchainImage</c> then <c>xrWaitSwapchainImage</c> (1 s at most); false on failure.</summary>
        private static bool Acquire(OpenXrFrameLoop loop, XrSwapchain swapchain, out uint index)
        {
            var api = loop.Session.Api;
            long start = Stopwatch.GetTimestamp();
            var acquire = new XrHeader(XrType.SwapchainImageAcquireInfo);
            int result = api.AcquireSwapchainImage(swapchain.Handle, ref acquire, out index);
            if (result < 0)
            {
                Warn($"xrAcquireSwapchainImage: {result}");
                return false;
            }
            var wait = new XrSwapchainImageWaitInfo { Type = XrType.SwapchainImageWaitInfo, Timeout = 1000000000L };
            result = api.WaitSwapchainImage(swapchain.Handle, ref wait);
            if (result != XrResult.Success)
            {
                Warn($"xrWaitSwapchainImage: {result}");
                return false;
            }
            loop.Stats.ImageWait(Stopwatch.GetTimestamp() - start);
            return true;
        }

        private static void Release(OpenXrFrameLoop loop, XrSwapchain swapchain)
        {
            var release = new XrHeader(XrType.SwapchainImageReleaseInfo);
            int result = loop.Session.Api.ReleaseSwapchainImage(swapchain.Handle, ref release);
            if (result < 0) Warn($"xrReleaseSwapchainImage: {result}");
        }

        private static void EndSession(OpenXrFrameLoop loop)
        {
            int result = loop.Session.Api.EndSession(loop.Session.Session);
            if (result < 0) Warn($"xrEndSession: {result}");
            loop.EndSessionDone = true;
        }

        private static void Shutdown(OpenXrFrameLoop loop)
        {
            lock (s_loops) s_loops.Remove(loop.Id);
            foreach (var error in loop.Session.Destroy()) Log.Enqueue("destruction: " + error);
            loop.FreeNative();
            Log.Enqueue("OpenXR session destroyed");
        }
    }
}
