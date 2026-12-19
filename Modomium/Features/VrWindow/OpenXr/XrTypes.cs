// Ported from LMD-VR (https://github.com/visual-gh/LMD-VR), MIT licence, Copyright (c) 2026 LMD VR contributors.
// See THIRD-PARTY-NOTICES.md at the repository root.

using System;
using System.Runtime.InteropServices;

namespace Modomium.Features.VrWindow.OpenXr
{
    // Hand-written subset of the OpenXR 1.0 C API (layouts checked against openxr.h 1.1.63). x64: 64-bit handles
    // (ulong), XrFlags64 = ulong, XrTime/XrDuration = long, XrBool32 = uint.
    // No reference to Unity: this file is also compiled by Modomium.Tests.

    internal static class XrType
    {
        public const int ExtensionProperties = 2;
        public const int InstanceCreateInfo = 3;
        public const int SystemGetInfo = 4;
        public const int SystemProperties = 5;
        public const int ViewLocateInfo = 6;
        public const int View = 7;
        public const int SessionCreateInfo = 8;
        public const int SwapchainCreateInfo = 9;
        public const int SessionBeginInfo = 10;
        public const int ViewState = 11;
        public const int FrameEndInfo = 12;
        public const int EventDataBuffer = 16;
        public const int EventDataInstanceLossPending = 17;
        public const int EventDataSessionStateChanged = 18;
        public const int InstanceProperties = 32;
        public const int FrameWaitInfo = 33;
        public const int CompositionLayerProjection = 35;
        public const int CompositionLayerQuad = 36;
        public const int ReferenceSpaceCreateInfo = 37;
        public const int EventDataReferenceSpaceChangePending = 40;
        public const int ViewConfigurationView = 41;
        public const int SpaceLocation = 42;
        public const int FrameState = 44;
        public const int FrameBeginInfo = 46;
        public const int CompositionLayerProjectionView = 48;
        public const int SwapchainImageAcquireInfo = 55;
        public const int SwapchainImageWaitInfo = 56;
        public const int SwapchainImageReleaseInfo = 57;
        public const int GraphicsBindingD3D11KHR = 1000027000;
        public const int SwapchainImageD3D11KHR = 1000027001;
        public const int GraphicsRequirementsD3D11KHR = 1000027002;
    }

    internal static class XrConst
    {
        public const string D3D11Extension = "XR_KHR_D3D11_enable";
        public const int FormFactorHeadMountedDisplay = 1;
        public const int ViewConfigurationPrimaryStereo = 2;
        public const int EnvironmentBlendModeOpaque = 1;
        public const int ReferenceSpaceView = 1;
        public const int ReferenceSpaceLocal = 2;
        public const int EyeVisibilityBoth = 0;
        public const int EyeVisibilityLeft = 1;
        public const int EyeVisibilityRight = 2;

        public const ulong SwapchainUsageColorAttachment = 0x01;
        public const ulong SwapchainUsageTransferDst = 0x10;
        public const ulong SwapchainUsageSampled = 0x20;

        public const ulong LayerBlendTextureSourceAlpha = 0x02;
        public const ulong LayerUnpremultipliedAlpha = 0x04;

        public const ulong LocationOrientationValid = 0x01;
        public const ulong LocationPositionValid = 0x02;

        /// <summary>DXGI formats of the swapchains.</summary>
        public const long FormatR8G8B8A8Unorm = 28;
        public const long FormatR8G8B8A8UnormSrgb = 29;

        public static ulong MakeVersion(ulong major, ulong minor, ulong patch) =>
            ((major & 0xffff) << 48) | ((minor & 0xffff) << 32) | (patch & 0xffffffff);

        /// <summary>API 1.0 requested: also accepted by runtimes not yet on 1.1.</summary>
        public static readonly ulong ApiVersion10 = MakeVersion(1, 0, 34);
    }

    internal static class XrResult
    {
        public const int Success = 0;
        public const int EventUnavailable = 4;
        public const int ErrorLimitReached = -10;
        public const int ErrorInstanceLost = -13;
        public const int ErrorSessionLost = -17;
        public const int ErrorFormFactorUnavailable = -35;
        public const int ErrorRuntimeUnavailable = -51;
    }

    internal enum XrSessionState
    {
        Unknown = 0,
        Idle = 1,
        Ready = 2,
        Synchronized = 3,
        Visible = 4,
        Focused = 5,
        Stopping = 6,
        LossPending = 7,
        Exiting = 8,
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrVector3f
    {
        public float X, Y, Z;

        public XrVector3f(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrQuaternionf
    {
        public float X, Y, Z, W;

        public XrQuaternionf(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrPosef
    {
        public XrQuaternionf Orientation;
        public XrVector3f Position;

        public static XrPosef Identity => new XrPosef { Orientation = new XrQuaternionf(0f, 0f, 0f, 1f) };
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrFovf
    {
        public float AngleLeft, AngleRight, AngleUp, AngleDown;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrRect2Di
    {
        public int X, Y, Width, Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrExtent2Df
    {
        public float Width, Height;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct XrApplicationInfo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string ApplicationName;
        public uint ApplicationVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string EngineName;
        public uint EngineVersion;
        public ulong ApiVersion;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct XrInstanceCreateInfo
    {
        public int Type;
        public IntPtr Next;
        public ulong CreateFlags;
        public XrApplicationInfo ApplicationInfo;
        public uint EnabledApiLayerCount;
        public IntPtr EnabledApiLayerNames;
        public uint EnabledExtensionCount;
        public IntPtr EnabledExtensionNames;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct XrExtensionProperties
    {
        public int Type;
        public IntPtr Next;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string ExtensionName;
        public uint ExtensionVersion;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct XrInstanceProperties
    {
        public int Type;
        public IntPtr Next;
        public ulong RuntimeVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string RuntimeName;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSystemGetInfo
    {
        public int Type;
        public IntPtr Next;
        public int FormFactor;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct XrSystemProperties
    {
        public int Type;
        public IntPtr Next;
        public ulong SystemId;
        public uint VendorId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string SystemName;
        public uint MaxSwapchainImageHeight;
        public uint MaxSwapchainImageWidth;
        public uint MaxLayerCount;
        public uint OrientationTracking;
        public uint PositionTracking;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrGraphicsRequirementsD3D11KHR
    {
        public int Type;
        public IntPtr Next;
        public uint AdapterLuidLow;
        public int AdapterLuidHigh;
        public int MinFeatureLevel;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrGraphicsBindingD3D11KHR
    {
        public int Type;
        public IntPtr Next;
        public IntPtr Device;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSessionCreateInfo
    {
        public int Type;
        public IntPtr Next;
        public ulong CreateFlags;
        public ulong SystemId;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSessionBeginInfo
    {
        public int Type;
        public IntPtr Next;
        public int PrimaryViewConfigurationType;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrReferenceSpaceCreateInfo
    {
        public int Type;
        public IntPtr Next;
        public int ReferenceSpaceType;
        public XrPosef PoseInReferenceSpace;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSpaceLocation
    {
        public int Type;
        public IntPtr Next;
        public ulong LocationFlags;
        public XrPosef Pose;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrViewConfigurationView
    {
        public int Type;
        public IntPtr Next;
        public uint RecommendedImageRectWidth;
        public uint MaxImageRectWidth;
        public uint RecommendedImageRectHeight;
        public uint MaxImageRectHeight;
        public uint RecommendedSwapchainSampleCount;
        public uint MaxSwapchainSampleCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSwapchainCreateInfo
    {
        public int Type;
        public IntPtr Next;
        public ulong CreateFlags;
        public ulong UsageFlags;
        public long Format;
        public uint SampleCount;
        public uint Width;
        public uint Height;
        public uint FaceCount;
        public uint ArraySize;
        public uint MipCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSwapchainImageD3D11KHR
    {
        public int Type;
        public IntPtr Next;
        public IntPtr Texture;
    }

    /// <summary>Acquire, release, begin frame and wait frame: a header only.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct XrHeader
    {
        public int Type;
        public IntPtr Next;

        public XrHeader(int type) { Type = type; Next = IntPtr.Zero; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSwapchainImageWaitInfo
    {
        public int Type;
        public IntPtr Next;
        public long Timeout;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrFrameState
    {
        public int Type;
        public IntPtr Next;
        public long PredictedDisplayTime;
        public long PredictedDisplayPeriod;
        public uint ShouldRender;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrFrameEndInfo
    {
        public int Type;
        public IntPtr Next;
        public long DisplayTime;
        public int EnvironmentBlendMode;
        public uint LayerCount;
        public IntPtr Layers;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrViewLocateInfo
    {
        public int Type;
        public IntPtr Next;
        public int ViewConfigurationType;
        public long DisplayTime;
        public ulong Space;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrViewState
    {
        public int Type;
        public IntPtr Next;
        public ulong ViewStateFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrView
    {
        public int Type;
        public IntPtr Next;
        public XrPosef Pose;
        public XrFovf Fov;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrSwapchainSubImage
    {
        public ulong Swapchain;
        public XrRect2Di ImageRect;
        public uint ImageArrayIndex;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrCompositionLayerQuad
    {
        public int Type;
        public IntPtr Next;
        public ulong LayerFlags;
        public ulong Space;
        public int EyeVisibility;
        public XrSwapchainSubImage SubImage;
        public XrPosef Pose;
        public XrExtent2Df Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrCompositionLayerProjectionView
    {
        public int Type;
        public IntPtr Next;
        public XrPosef Pose;
        public XrFovf Fov;
        public XrSwapchainSubImage SubImage;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrCompositionLayerProjection
    {
        public int Type;
        public IntPtr Next;
        public ulong LayerFlags;
        public ulong Space;
        public uint ViewCount;
        public IntPtr Views;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrEventDataSessionStateChanged
    {
        public int Type;
        public IntPtr Next;
        public ulong Session;
        public int State;
        public long Time;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrEventDataReferenceSpaceChangePending
    {
        public int Type;
        public IntPtr Next;
        public ulong Session;
        public int ReferenceSpaceType;
        public long ChangeTime;
        public uint PoseValid;
        public XrPosef PoseInPreviousSpace;
    }

    /// <summary>openxr_loader_negotiation.h: to load a runtime without the loader (fake test runtime).</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct XrNegotiateLoaderInfo
    {
        public int StructType;          // XR_LOADER_INTERFACE_STRUCT_LOADER_INFO = 1
        public uint StructVersion;      // XR_LOADER_INFO_STRUCT_VERSION = 1
        public UIntPtr StructSize;
        public uint MinInterfaceVersion;
        public uint MaxInterfaceVersion;
        public ulong MinApiVersion;
        public ulong MaxApiVersion;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XrNegotiateRuntimeRequest
    {
        public int StructType;          // XR_LOADER_INTERFACE_STRUCT_RUNTIME_REQUEST = 3
        public uint StructVersion;      // XR_RUNTIME_INFO_STRUCT_VERSION = 1
        public UIntPtr StructSize;
        public uint RuntimeInterfaceVersion;
        public ulong RuntimeApiVersion;
        public IntPtr GetInstanceProcAddr;
    }

    /// <summary>Size of the OpenXR event buffer (XrEventDataBuffer: header + 4000 bytes).</summary>
    internal static class XrEventBuffer
    {
        public const int Size = 16 + 4000;
    }
}
