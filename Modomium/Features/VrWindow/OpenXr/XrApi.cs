// Ported from LMD-VR (https://github.com/visual-gh/LMD-VR), MIT licence, Copyright (c) 2026 LMD VR contributors.
// See THIRD-PARTY-NOTICES.md at the repository root.

using System;
using System.Runtime.InteropServices;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Table of the OpenXR functions used, resolved by <c>xrGetInstanceProcAddr</c> of the Khronos loader (or of a
    /// test runtime, without loader). <see cref="Marshal.GetDelegateForFunctionPointer"/> delegates rather than C#
    /// function pointers: no unsafe code, and nothing is resolved until the mode is started (native Linux and PCs
    /// without VR: <c>kernel32</c> is never called). Structures passed by <c>ref</c>: pinned without a copy when they
    /// are blittable (all those of the per-frame calls).
    /// </summary>
    internal sealed class XrApi
    {
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int GetInstanceProcAddrFn(ulong instance, [MarshalAs(UnmanagedType.LPStr)] string name, out IntPtr function);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int EnumerateInstanceExtensionPropertiesFn(IntPtr layerName, uint capacity, out uint count, IntPtr properties);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int CreateInstanceFn(ref XrInstanceCreateInfo info, out ulong instance);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int HandleFn(ulong handle);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int GetInstancePropertiesFn(ulong instance, ref XrInstanceProperties properties);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int ResultToStringFn(ulong instance, int result, IntPtr buffer);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int PollEventFn(ulong instance, IntPtr eventBuffer);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int GetSystemFn(ulong instance, ref XrSystemGetInfo info, out ulong systemId);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int GetSystemPropertiesFn(ulong instance, ulong systemId, ref XrSystemProperties properties);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int EnumerateViewConfigurationViewsFn(ulong instance, ulong systemId, int type, uint capacity, out uint count, [In, Out] XrViewConfigurationView[] views);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int GetD3D11GraphicsRequirementsFn(ulong instance, ulong systemId, ref XrGraphicsRequirementsD3D11KHR requirements);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int CreateSessionFn(ulong instance, ref XrSessionCreateInfo info, out ulong session);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int BeginSessionFn(ulong session, ref XrSessionBeginInfo info);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int CreateReferenceSpaceFn(ulong session, ref XrReferenceSpaceCreateInfo info, out ulong space);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int LocateSpaceFn(ulong space, ulong baseSpace, long time, ref XrSpaceLocation location);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int EnumerateSwapchainFormatsFn(ulong session, uint capacity, out uint count, [In, Out] long[] formats);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int CreateSwapchainFn(ulong session, ref XrSwapchainCreateInfo info, out ulong swapchain);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int EnumerateSwapchainImagesFn(ulong swapchain, uint capacity, out uint count, [In, Out] XrSwapchainImageD3D11KHR[] images);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int AcquireSwapchainImageFn(ulong swapchain, ref XrHeader info, out uint index);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int WaitSwapchainImageFn(ulong swapchain, ref XrSwapchainImageWaitInfo info);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int ReleaseSwapchainImageFn(ulong swapchain, ref XrHeader info);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int WaitFrameFn(ulong session, ref XrHeader info, ref XrFrameState state);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int BeginFrameFn(ulong session, ref XrHeader info);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int EndFrameFn(ulong session, ref XrFrameEndInfo info);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate int LocateViewsFn(ulong session, ref XrViewLocateInfo info, ref XrViewState state, uint capacity, out uint count, [In, Out] XrView[] views);

        private readonly GetInstanceProcAddrFn m_getProc;

        public EnumerateInstanceExtensionPropertiesFn EnumerateInstanceExtensionProperties;
        public CreateInstanceFn CreateInstance;
        public HandleFn DestroyInstance;
        public GetInstancePropertiesFn GetInstanceProperties;
        public ResultToStringFn ResultToString;
        public PollEventFn PollEvent;
        public GetSystemFn GetSystem;
        public GetSystemPropertiesFn GetSystemProperties;
        public EnumerateViewConfigurationViewsFn EnumerateViewConfigurationViews;
        public GetD3D11GraphicsRequirementsFn GetD3D11GraphicsRequirements;
        public CreateSessionFn CreateSession;
        public HandleFn DestroySession;
        public BeginSessionFn BeginSession;
        public HandleFn EndSession;
        public CreateReferenceSpaceFn CreateReferenceSpace;
        public HandleFn DestroySpace;
        public LocateSpaceFn LocateSpace;
        public EnumerateSwapchainFormatsFn EnumerateSwapchainFormats;
        public CreateSwapchainFn CreateSwapchain;
        public HandleFn DestroySwapchain;
        public EnumerateSwapchainImagesFn EnumerateSwapchainImages;
        public AcquireSwapchainImageFn AcquireSwapchainImage;
        public WaitSwapchainImageFn WaitSwapchainImage;
        public ReleaseSwapchainImageFn ReleaseSwapchainImage;
        public WaitFrameFn WaitFrame;
        public BeginFrameFn BeginFrame;
        public EndFrameFn EndFrame;
        public LocateViewsFn LocateViews;

        /// <summary>Global functions (no instance): extension enumeration and instance creation.</summary>
        public XrApi(IntPtr getInstanceProcAddr)
        {
            m_getProc = Marshal.GetDelegateForFunctionPointer<GetInstanceProcAddrFn>(getInstanceProcAddr);
            EnumerateInstanceExtensionProperties = Get<EnumerateInstanceExtensionPropertiesFn>(0, "xrEnumerateInstanceExtensionProperties");
            CreateInstance = Get<CreateInstanceFn>(0, "xrCreateInstance");
        }

        /// <summary>All the instance functions used; throws <see cref="XrException"/> on a missing one.</summary>
        public void LoadInstanceFunctions(ulong instance)
        {
            DestroyInstance = Get<HandleFn>(instance, "xrDestroyInstance");
            GetInstanceProperties = Get<GetInstancePropertiesFn>(instance, "xrGetInstanceProperties");
            ResultToString = Get<ResultToStringFn>(instance, "xrResultToString");
            PollEvent = Get<PollEventFn>(instance, "xrPollEvent");
            GetSystem = Get<GetSystemFn>(instance, "xrGetSystem");
            GetSystemProperties = Get<GetSystemPropertiesFn>(instance, "xrGetSystemProperties");
            EnumerateViewConfigurationViews = Get<EnumerateViewConfigurationViewsFn>(instance, "xrEnumerateViewConfigurationViews");
            GetD3D11GraphicsRequirements = Get<GetD3D11GraphicsRequirementsFn>(instance, "xrGetD3D11GraphicsRequirementsKHR");
            LoadSessionFunctions(instance);
        }

        /// <summary>Functions of an instance without a session (headset probe, <see cref="HeadsetProbe"/>).</summary>
        public void LoadProbeFunctions(ulong instance)
        {
            DestroyInstance = Get<HandleFn>(instance, "xrDestroyInstance");
            ResultToString = Get<ResultToStringFn>(instance, "xrResultToString");
            PollEvent = Get<PollEventFn>(instance, "xrPollEvent");
            GetSystem = Get<GetSystemFn>(instance, "xrGetSystem");
        }

        private void LoadSessionFunctions(ulong instance)
        {
            CreateSession = Get<CreateSessionFn>(instance, "xrCreateSession");
            DestroySession = Get<HandleFn>(instance, "xrDestroySession");
            BeginSession = Get<BeginSessionFn>(instance, "xrBeginSession");
            EndSession = Get<HandleFn>(instance, "xrEndSession");
            CreateReferenceSpace = Get<CreateReferenceSpaceFn>(instance, "xrCreateReferenceSpace");
            DestroySpace = Get<HandleFn>(instance, "xrDestroySpace");
            LocateSpace = Get<LocateSpaceFn>(instance, "xrLocateSpace");
            EnumerateSwapchainFormats = Get<EnumerateSwapchainFormatsFn>(instance, "xrEnumerateSwapchainFormats");
            CreateSwapchain = Get<CreateSwapchainFn>(instance, "xrCreateSwapchain");
            DestroySwapchain = Get<HandleFn>(instance, "xrDestroySwapchain");
            EnumerateSwapchainImages = Get<EnumerateSwapchainImagesFn>(instance, "xrEnumerateSwapchainImages");
            AcquireSwapchainImage = Get<AcquireSwapchainImageFn>(instance, "xrAcquireSwapchainImage");
            WaitSwapchainImage = Get<WaitSwapchainImageFn>(instance, "xrWaitSwapchainImage");
            ReleaseSwapchainImage = Get<ReleaseSwapchainImageFn>(instance, "xrReleaseSwapchainImage");
            WaitFrame = Get<WaitFrameFn>(instance, "xrWaitFrame");
            BeginFrame = Get<BeginFrameFn>(instance, "xrBeginFrame");
            EndFrame = Get<EndFrameFn>(instance, "xrEndFrame");
            LocateViews = Get<LocateViewsFn>(instance, "xrLocateViews");
        }

        /// <summary>Optional (extension) function: null if the runtime does not provide it.</summary>
        public T TryGet<T>(ulong instance, string name) where T : Delegate
        {
            int result = m_getProc(instance, name, out var function);
            return result < 0 || function == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(function);
        }

        private T Get<T>(ulong instance, string name) where T : Delegate
        {
            int result = m_getProc(instance, name, out var function);
            if (result < 0 || function == IntPtr.Zero)
                throw new XrException($"xrGetInstanceProcAddr({name})", result);
            return Marshal.GetDelegateForFunctionPointer<T>(function);
        }

        /// <summary>Readable name of an XrResult ("XR_ERROR_… (-51)"); the number alone without an instance.</summary>
        public string Describe(ulong instance, int result)
        {
            if (instance == 0 || ResultToString == null) return result.ToString();
            var buffer = Marshal.AllocHGlobal(64);
            try
            {
                return ResultToString(instance, result, buffer) >= 0
                    ? $"{Marshal.PtrToStringAnsi(buffer)} ({result})"
                    : result.ToString();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    internal sealed class XrException : Exception
    {
        public int Result { get; }

        public XrException(string call, int result) : base($"{call}: {result}")
        {
            Result = result;
        }

        public XrException(string call, int result, string described) : base($"{call}: {described}")
        {
            Result = result;
        }
    }
}
