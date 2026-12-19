using System;
using System.Collections.Generic;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>An OpenXR swapchain and its D3D11 images (pointers read once).</summary>
    internal sealed class XrSwapchain
    {
        public ulong Handle;
        public IntPtr[] Images;
        public int Width, Height;
    }

    /// <summary>
    /// Handles of a live OpenXR session (instance, session, spaces, swapchains) and D3D11 borrowings (device,
    /// immediate context). Created by <see cref="OpenXrStartup"/> on a worker thread; destroyed by
    /// <see cref="Destroy"/> on the render thread (behind the queued frames) or on the worker thread if it was never
    /// used.
    /// </summary>
    internal sealed class OpenXrSession
    {
        /// <summary>
        /// AppDomain flag: an OpenXR instance exists (the runtime often accepts only one per process). Shared between
        /// hot-reloaded versions: the next one waits for the previous one's instance to be destroyed.
        /// </summary>
        public const string AliveKey = "Modomium.OpenXr.InstanceAlive";

        public XrApi Api;
        public ulong Instance, SystemId, Session;
        public ulong LocalSpace, ViewSpace;
        /// <summary>Recentring space (LOCAL offset by the recentring pose): poses are read and submitted in it.</summary>
        public ulong AnchorSpace;
        /// <summary>Former recentring spaces: queued frames may still refer to them, destroyed at the end.</summary>
        public readonly List<ulong> RetiredSpaces = new List<ulong>();
        public long Format;
        /// <summary>Live swapchains; the eye ones are replaced on the render thread when the eye size changes
        /// (<see cref="OpenXrEyeResize"/>).</summary>
        public XrSwapchain LeftEye, RightEye, Hud;
        /// <summary>Maximum size of a swapchain image announced by the system (0: unknown).</summary>
        public int MaxSwapchainWidth, MaxSwapchainHeight;
        /// <summary>Former eye swapchains and the <c>xrEndFrame</c> count when they were retired (render thread).</summary>
        private readonly List<KeyValuePair<XrSwapchain, int>> m_retiredSwapchains = new List<KeyValuePair<XrSwapchain, int>>();
        /// <summary><c>xrEndFrame</c> calls to wait for before destroying a retired swapchain: the GPU copy of its last
        /// image is done and the compositor shows newer images (OpenXR rule: every graphics command referring to it
        /// must be complete before <c>xrDestroySwapchain</c>).</summary>
        private const int RetiredFrames = 4;

        /// <summary>Render thread: retires <paramref name="swapchain"/> (destroyed later, or with the session).</summary>
        public void Retire(XrSwapchain swapchain, int endedFrames)
        {
            if (swapchain != null) m_retiredSwapchains.Add(new KeyValuePair<XrSwapchain, int>(swapchain, endedFrames));
        }

        /// <summary>Render thread: destroys the swapchains retired long enough ago (all of them if
        /// <paramref name="all"/>); failures added to <paramref name="errors"/>.</summary>
        public void DestroyRetired(int endedFrames, bool all, List<string> errors)
        {
            for (int i = m_retiredSwapchains.Count - 1; i >= 0; i--)
            {
                var retired = m_retiredSwapchains[i];
                if (!all && endedFrames - retired.Value < RetiredFrames) continue;
                Try(errors, "xrDestroySwapchain (former size)", () => Api.DestroySwapchain(retired.Key.Handle));
                m_retiredSwapchains.RemoveAt(i);
            }
        }

        public int RetiredSwapchainCount => m_retiredSwapchains.Count;
        public IntPtr Device, Context;
        public D3D11Interop.CopyResourceFn CopyResource;
        /// <summary>OpenXR clock for the measurements, null if the runtime lacks the extension (<see cref="XrClock"/>).</summary>
        public XrClock Clock;
        public string RuntimeName = "", SystemName = "";

        public static bool InstanceAlive
        {
            get => AppDomain.CurrentDomain.GetData(AliveKey) is bool alive && alive;
            set => AppDomain.CurrentDomain.SetData(AliveKey, value);
        }

        public void Check(int result, string call)
        {
            if (result < 0) throw new XrException(call, result, Api.Describe(Instance, result));
        }

        public ulong CreateSpace(int type, XrPosef pose)
        {
            var info = new XrReferenceSpaceCreateInfo
            {
                Type = XrType.ReferenceSpaceCreateInfo,
                ReferenceSpaceType = type,
                PoseInReferenceSpace = pose,
            };
            Check(Api.CreateReferenceSpace(Session, ref info, out var space), "xrCreateReferenceSpace");
            return space;
        }

        public XrSwapchain CreateSwapchain(int width, int height)
        {
            var info = new XrSwapchainCreateInfo
            {
                Type = XrType.SwapchainCreateInfo,
                UsageFlags = XrConst.SwapchainUsageColorAttachment | XrConst.SwapchainUsageTransferDst |
                             XrConst.SwapchainUsageSampled,
                Format = Format,
                SampleCount = 1,
                Width = (uint)width,
                Height = (uint)height,
                FaceCount = 1,
                ArraySize = 1,
                MipCount = 1,
            };
            Check(Api.CreateSwapchain(Session, ref info, out var handle), "xrCreateSwapchain");
            var swapchain = new XrSwapchain { Handle = handle, Width = width, Height = height };
            Check(Api.EnumerateSwapchainImages(handle, 0, out var count, null), "xrEnumerateSwapchainImages");
            var images = new XrSwapchainImageD3D11KHR[count];
            for (int i = 0; i < count; i++) images[i].Type = XrType.SwapchainImageD3D11KHR;
            Check(Api.EnumerateSwapchainImages(handle, count, out count, images), "xrEnumerateSwapchainImages");
            swapchain.Images = new IntPtr[count];
            for (int i = 0; i < count; i++) swapchain.Images[i] = images[i].Texture;
            return swapchain;
        }

        /// <summary>
        /// Destroys everything that exists, in reverse creation order, without throwing: returns the list of failures
        /// (logged by the caller). No frame may still be queued behind it.
        /// </summary>
        public List<string> Destroy()
        {
            var errors = new List<string>();
            DestroyRetired(0, true, errors);
            foreach (var swapchain in new[] { Hud, RightEye, LeftEye })
                if (swapchain != null) Try(errors, "xrDestroySwapchain", () => Api.DestroySwapchain(swapchain.Handle));
            Hud = RightEye = LeftEye = null;
            RetiredSpaces.Add(AnchorSpace);
            RetiredSpaces.Add(ViewSpace);
            RetiredSpaces.Add(LocalSpace);
            foreach (var space in RetiredSpaces)
                if (space != 0) Try(errors, "xrDestroySpace", () => Api.DestroySpace(space));
            RetiredSpaces.Clear();
            AnchorSpace = ViewSpace = LocalSpace = 0;
            if (Session != 0) Try(errors, "xrDestroySession", () => Api.DestroySession(Session));
            Session = 0;
            if (Instance != 0)
            {
                Try(errors, "xrDestroyInstance", () => Api.DestroyInstance(Instance));
                InstanceAlive = false;
            }
            Instance = 0;
            D3D11Interop.Release(Context);
            D3D11Interop.Release(Device);
            Context = Device = IntPtr.Zero;
            CopyResource = null;
            Clock = null;
            return errors;
        }

        private static void Try(List<string> errors, string call, Func<int> action)
        {
            try
            {
                int result = action();
                if (result < 0) errors.Add($"{call}: {result}");
            }
            catch (Exception e)
            {
                errors.Add($"{call}: {e.Message}");
            }
        }
    }
}
