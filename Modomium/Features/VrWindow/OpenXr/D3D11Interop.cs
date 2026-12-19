// Ported from LMD-VR (https://github.com/visual-gh/LMD-VR), MIT licence, Copyright (c) 2026 LMD VR contributors.
// See THIRD-PARTY-NOTICES.md at the repository root.

using System;
using System.Runtime.InteropServices;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// The few Direct3D 11 / DXGI COM calls needed, through the vtables (indices from d3d11.h and dxgi.h). The device
    /// belongs to Unity: it is borrowed (references given back by <see cref="Release"/>).
    /// </summary>
    internal static class D3D11Interop
    {
        private const int VtRelease = 2;
        private const int VtQueryInterface = 0;
        private const int VtDeviceChildGetDevice = 3;       // ID3D11DeviceChild
        private const int VtDeviceGetImmediateContext = 40; // ID3D11Device
        private const int VtContextCopyResource = 47;       // ID3D11DeviceContext
        private const int VtTexture2DGetDesc = 10;          // ID3D11Texture2D
        private const int VtDxgiDeviceGetAdapter = 7;       // IDXGIDevice
        private const int VtDxgiAdapterGetDesc = 8;         // IDXGIAdapter
        private const int VtAdapter3QueryVideoMemoryInfo = 14; // IDXGIAdapter3
        /// <summary>DXGI_ADAPTER_DESC: Description[128] WCHAR, 4 UINT, 3 SIZE_T, then the LUID.</summary>
        private const int AdapterDescSize = 304;
        private const int AdapterDescLuidOffset = 296;
        private static readonly Guid IidDxgiDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        private static readonly Guid IidDxgiAdapter3 = new Guid("645967a4-1392-4310-a798-8053ce3e93fd");

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate uint ReleaseFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int QueryInterfaceFn(IntPtr self, ref Guid iid, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void GetObjectFn(IntPtr self, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int GetObjectHrFn(IntPtr self, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate void CopyResourceFn(IntPtr context, IntPtr destination, IntPtr source);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void GetDescFn(IntPtr self, out Texture2DDesc desc);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int GetAdapterDescFn(IntPtr self, IntPtr desc);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int QueryVideoMemoryInfoFn(IntPtr self, uint node, int segmentGroup, out VideoMemoryInfo info);

        /// <summary>DXGI_QUERY_VIDEO_MEMORY_INFO.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct VideoMemoryInfo
        {
            public ulong Budget, CurrentUsage, AvailableForReservation, CurrentReservation;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Texture2DDesc
        {
            public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality;
            public uint Usage, BindFlags, CpuAccessFlags, MiscFlags;
        }

        private static T Method<T>(IntPtr comObject, int index) where T : Delegate
        {
            var vtable = Marshal.ReadIntPtr(comObject);
            return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(vtable, index * IntPtr.Size));
        }

        public static void Release(IntPtr comObject)
        {
            if (comObject != IntPtr.Zero) Method<ReleaseFn>(comObject, VtRelease)(comObject);
        }

        /// <summary>Device owning a resource (reference to give back).</summary>
        public static IntPtr GetDevice(IntPtr deviceChild)
        {
            Method<GetObjectFn>(deviceChild, VtDeviceChildGetDevice)(deviceChild, out var device);
            return device;
        }

        /// <summary>Immediate context of the device (reference to give back). Use on the render thread only.</summary>
        public static IntPtr GetImmediateContext(IntPtr device)
        {
            Method<GetObjectFn>(device, VtDeviceGetImmediateContext)(device, out var context);
            return context;
        }

        /// <summary>GPU copy delegate of the context, to keep (called every frame on the render thread).</summary>
        public static CopyResourceFn CopyResource(IntPtr context) =>
            Method<CopyResourceFn>(context, VtContextCopyResource);

        public static Texture2DDesc GetDesc(IntPtr texture2D)
        {
            Method<GetDescFn>(texture2D, VtTexture2DGetDesc)(texture2D, out var desc);
            return desc;
        }

        /// <summary>LUID of the device's adapter (compared with the one the runtime asks for); null if DXGI refuses.</summary>
        public static long? AdapterLuid(IntPtr device)
        {
            var iid = IidDxgiDevice;
            if (Method<QueryInterfaceFn>(device, VtQueryInterface)(device, ref iid, out var dxgiDevice) < 0) return null;
            IntPtr adapter = IntPtr.Zero, desc = Marshal.AllocHGlobal(AdapterDescSize);
            try
            {
                if (Method<GetObjectHrFn>(dxgiDevice, VtDxgiDeviceGetAdapter)(dxgiDevice, out adapter) < 0) return null;
                if (Method<GetAdapterDescFn>(adapter, VtDxgiAdapterGetDesc)(adapter, desc) < 0) return null;
                return Luid((uint)Marshal.ReadInt32(desc, AdapterDescLuidOffset), Marshal.ReadInt32(desc, AdapterDescLuidOffset + 4));
            }
            finally
            {
                Marshal.FreeHGlobal(desc);
                Release(adapter);
                Release(dxgiDevice);
            }
        }

        public static long Luid(uint low, int high) => ((long)high << 32) | low;

        /// <summary>
        /// Local video memory of the device's adapter (bytes): used by this process, and the budget the system grants
        /// it (DXGI 1.4; under Proton, DXVK: DXVK's allocations and the <c>VK_EXT_memory_budget</c> budget, which drops
        /// when other processes fill the card). Null if the interface is missing.
        /// </summary>
        public static (ulong Usage, ulong Budget)? VideoMemory(IntPtr device)
        {
            var iid = IidDxgiDevice;
            if (Method<QueryInterfaceFn>(device, VtQueryInterface)(device, ref iid, out var dxgiDevice) < 0) return null;
            IntPtr adapter = IntPtr.Zero, adapter3 = IntPtr.Zero;
            try
            {
                if (Method<GetObjectHrFn>(dxgiDevice, VtDxgiDeviceGetAdapter)(dxgiDevice, out adapter) < 0) return null;
                var iid3 = IidDxgiAdapter3;
                if (Method<QueryInterfaceFn>(adapter, VtQueryInterface)(adapter, ref iid3, out adapter3) < 0) return null;
                var query = Method<QueryVideoMemoryInfoFn>(adapter3, VtAdapter3QueryVideoMemoryInfo);
                if (query(adapter3, 0, 0, out var info) < 0) return null;  // node 0, DXGI_MEMORY_SEGMENT_GROUP_LOCAL
                return (info.CurrentUsage, info.Budget);
            }
            finally
            {
                Release(adapter3);
                Release(adapter);
                Release(dxgiDevice);
            }
        }
    }
}
