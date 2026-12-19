using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Creates an OpenXR session on a worker thread (<c>xrCreateInstance</c> takes ~2 s with SteamVR; a call stuck in
    /// the runtime thus freezes neither the game nor its exit). Never touches Unity: the game's D3D11 device is taken
    /// by the caller on the main thread. Each step is logged with its duration.
    /// </summary>
    internal sealed class OpenXrStartup
    {
        /// <summary>Longest wait for the destruction of a previous instance (hot reload).</summary>
        private const int AliveWaitMs = 10000;

        private readonly IntPtr m_device, m_context;
        private readonly OpenXrOptions m_options;
        private readonly IList<string> m_loaderPaths;
        private readonly Action<string> m_log;
        private readonly Stopwatch m_clock = Stopwatch.StartNew();
        private OpenXrSession m_session;

        /// <summary><paramref name="device"/> and <paramref name="context"/>: references handed over to the session.</summary>
        public OpenXrStartup(IntPtr device, IntPtr context, OpenXrOptions options, IList<string> loaderPaths, Action<string> log)
        {
            m_device = device;
            m_context = context;
            m_options = options;
            m_loaderPaths = loaderPaths;
            m_log = log;
        }

        /// <summary>Creates everything; on failure destroys what was created and rethrows.</summary>
        public OpenXrSession Run()
        {
            m_session = new OpenXrSession { Device = m_device, Context = m_context };
            try
            {
                WaitPreviousInstance();
                CreateInstance();
                FindSystem();
                CheckAdapter();
                CreateSession();
                CreateSwapchains();
                m_session.CopyResource = D3D11Interop.CopyResource(m_context);
                return m_session;
            }
            catch (Exception)
            {
                foreach (var error in m_session.Destroy()) m_log("destruction after failure: " + error);
                throw;
            }
        }

        private void Step(string message) => m_log($"{message} ({m_clock.ElapsedMilliseconds} ms)");

        private void WaitPreviousInstance()
        {
            var waited = Stopwatch.StartNew();
            while (OpenXrSession.InstanceAlive && waited.ElapsedMilliseconds < AliveWaitMs) Thread.Sleep(50);
            if (OpenXrSession.InstanceAlive)
                m_log("a previous OpenXR instance was not destroyed: trying to create anyway");
        }

        private void CreateInstance()
        {
            var entry = OpenXrLoader.Load(m_loaderPaths, out var source);
            Step("entry point: " + source);
            var api = m_session.Api = new XrApi(entry);
            var available = Extensions(api);
            if (!available.Contains(XrConst.D3D11Extension))
                throw new InvalidOperationException($"the OpenXR runtime does not offer {XrConst.D3D11Extension}");
            bool clock = available.Contains(XrClock.Extension);
            CreateInstanceWith(api, clock ? new[] { XrConst.D3D11Extension, XrClock.Extension } : new[] { XrConst.D3D11Extension });
            OpenXrSession.InstanceAlive = true;
            api.LoadInstanceFunctions(m_session.Instance);
            DescribeRuntime(api);
            if (clock) m_session.Clock = XrClock.TryCreate(api, m_session.Instance);
            Step(m_session.Clock != null ? $"{XrClock.Extension} clock: display margin measured"
                : $"{XrClock.Extension} {(clock ? "without conversion function" : "missing")}: display margin not measured");
        }

        private void CreateInstanceWith(XrApi api, string[] extensions)
        {
            var strings = new IntPtr[extensions.Length];
            var names = Marshal.AllocHGlobal(IntPtr.Size * extensions.Length);
            try
            {
                for (int i = 0; i < extensions.Length; i++)
                {
                    strings[i] = Marshal.StringToHGlobalAnsi(extensions[i]);
                    Marshal.WriteIntPtr(names, i * IntPtr.Size, strings[i]);
                }
                var info = new XrInstanceCreateInfo
                {
                    Type = XrType.InstanceCreateInfo,
                    ApplicationInfo = new XrApplicationInfo
                    {
                        ApplicationName = m_options.ApplicationName ?? "Modomium",
                        ApplicationVersion = 1,
                        EngineName = "Unity",
                        EngineVersion = 6000,
                        ApiVersion = XrConst.ApiVersion10,
                    },
                    EnabledExtensionCount = (uint)extensions.Length,
                    EnabledExtensionNames = names,
                };
                m_session.Check(api.CreateInstance(ref info, out m_session.Instance), "xrCreateInstance");
            }
            finally
            {
                Marshal.FreeHGlobal(names);
                foreach (var s in strings) if (s != IntPtr.Zero) Marshal.FreeHGlobal(s);
            }
        }

        /// <summary>Names of the instance extensions announced by the runtime.</summary>
        private static HashSet<string> Extensions(XrApi api)
        {
            var names = new HashSet<string>();
            int result = api.EnumerateInstanceExtensionProperties(IntPtr.Zero, 0, out var count, IntPtr.Zero);
            if (result < 0) throw new XrException("xrEnumerateInstanceExtensionProperties", result, Explain(result));
            int size = Marshal.SizeOf<XrExtensionProperties>();
            var buffer = Marshal.AllocHGlobal(size * (int)Math.Max(count, 1));
            try
            {
                for (int i = 0; i < count; i++)
                    Marshal.StructureToPtr(new XrExtensionProperties { Type = XrType.ExtensionProperties }, buffer + i * size, false);
                result = api.EnumerateInstanceExtensionProperties(IntPtr.Zero, count, out count, buffer);
                if (result < 0) throw new XrException("xrEnumerateInstanceExtensionProperties", result);
                for (int i = 0; i < count; i++)
                    names.Add(Marshal.PtrToStructure<XrExtensionProperties>(buffer + i * size).ExtensionName);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return names;
        }

        /// <summary>Explanation of the known failures under Proton.</summary>
        private static string Explain(int result) => result == XrResult.ErrorRuntimeUnavailable
            ? $"XR_ERROR_RUNTIME_UNAVAILABLE ({result}): SteamVR must be running before the game is started " +
              $"(Wine VR state = {OpenXrLoader.WineVrState()?.ToString() ?? "absent"}), Proton Experimental 11 required"
            : result.ToString();

        private void DescribeRuntime(XrApi api)
        {
            var properties = new XrInstanceProperties { Type = XrType.InstanceProperties };
            m_session.Check(api.GetInstanceProperties(m_session.Instance, ref properties), "xrGetInstanceProperties");
            ulong v = properties.RuntimeVersion;
            m_session.RuntimeName = $"{properties.RuntimeName} {v >> 48}.{(v >> 32) & 0xffff}.{v & 0xffffffff}";
            Step("instance created, runtime " + m_session.RuntimeName);
        }

        private void FindSystem()
        {
            var api = m_session.Api;
            var getInfo = new XrSystemGetInfo { Type = XrType.SystemGetInfo, FormFactor = XrConst.FormFactorHeadMountedDisplay };
            int result = api.GetSystem(m_session.Instance, ref getInfo, out m_session.SystemId);
            if (result == XrResult.ErrorFormFactorUnavailable)
                throw new XrException("xrGetSystem", result, "headset missing or off (XR_ERROR_FORM_FACTOR_UNAVAILABLE)");
            m_session.Check(result, "xrGetSystem");
            var properties = new XrSystemProperties { Type = XrType.SystemProperties };
            m_session.Check(api.GetSystemProperties(m_session.Instance, m_session.SystemId, ref properties), "xrGetSystemProperties");
            m_session.SystemName = properties.SystemName;
            m_session.MaxSwapchainWidth = (int)Math.Min(properties.MaxSwapchainImageWidth, int.MaxValue);
            m_session.MaxSwapchainHeight = (int)Math.Min(properties.MaxSwapchainImageHeight, int.MaxValue);
            var views = new XrViewConfigurationView[2];
            views[0].Type = views[1].Type = XrType.ViewConfigurationView;
            m_session.Check(api.EnumerateViewConfigurationViews(m_session.Instance, m_session.SystemId,
                XrConst.ViewConfigurationPrimaryStereo, 2, out _, views), "xrEnumerateViewConfigurationViews");
            Step($"system \"{properties.SystemName}\", recommended image {views[0].RecommendedImageRectWidth}×" +
                 $"{views[0].RecommendedImageRectHeight} per eye, max swapchain {properties.MaxSwapchainImageWidth}×" +
                 $"{properties.MaxSwapchainImageHeight}, {properties.MaxLayerCount} layers, position tracked: " +
                 (properties.PositionTracking != 0 ? "yes" : "no"));
        }

        /// <summary>The runtime wants an adapter (LUID): the game's device must be on it, otherwise xrCreateSession fails.</summary>
        private void CheckAdapter()
        {
            var requirements = new XrGraphicsRequirementsD3D11KHR { Type = XrType.GraphicsRequirementsD3D11KHR };
            m_session.Check(m_session.Api.GetD3D11GraphicsRequirements(m_session.Instance, m_session.SystemId,
                ref requirements), "xrGetD3D11GraphicsRequirementsKHR");
            long wanted = D3D11Interop.Luid(requirements.AdapterLuidLow, requirements.AdapterLuidHigh);
            long? actual = D3D11Interop.AdapterLuid(m_device);
            string verdict = actual == null ? "game's LUID unreadable" : actual == wanted ? "same adapter" : "OTHER ADAPTER";
            Step($"adapter wanted by the runtime {wanted:X16}, the game's {actual?.ToString("X16") ?? "?"}: {verdict} " +
                 $"(minimum D3D feature level 0x{requirements.MinFeatureLevel:X})");
        }

        private void CreateSession()
        {
            var binding = new XrGraphicsBindingD3D11KHR { Type = XrType.GraphicsBindingD3D11KHR, Device = m_device };
            var handle = GCHandle.Alloc(binding, GCHandleType.Pinned);
            try
            {
                var info = new XrSessionCreateInfo
                {
                    Type = XrType.SessionCreateInfo,
                    Next = handle.AddrOfPinnedObject(),
                    SystemId = m_session.SystemId,
                };
                m_session.Check(m_session.Api.CreateSession(m_session.Instance, ref info, out m_session.Session), "xrCreateSession");
            }
            finally
            {
                handle.Free();
            }
            m_session.LocalSpace = m_session.CreateSpace(XrConst.ReferenceSpaceLocal, XrPosef.Identity);
            m_session.ViewSpace = m_session.CreateSpace(XrConst.ReferenceSpaceView, XrPosef.Identity);
            m_session.AnchorSpace = m_session.CreateSpace(XrConst.ReferenceSpaceLocal, XrPosef.Identity);
            Step("session created on the game's D3D11 device, LOCAL and VIEW spaces");
        }

        private void CreateSwapchains()
        {
            m_session.Format = ChooseFormat();
            int width = m_options.EyeWidth, height = m_options.EyeHeight;
            if (OpenXrEyeResize.Fit(m_session, ref width, ref height))
                m_log($"eyes reduced from {m_options.EyeWidth}×{m_options.EyeHeight} to {width}×{height} (runtime's max swapchain)");
            m_session.LeftEye = m_session.CreateSwapchain(width, height);
            m_session.RightEye = m_session.CreateSwapchain(width, height);
            m_session.Hud = m_session.CreateSwapchain(m_options.HudWidth, m_options.HudHeight);
            var desc = D3D11Interop.GetDesc(m_session.LeftEye.Images[0]);
            Step($"swapchains created: format {m_session.Format} (D3D image {desc.Format}), " +
                 $"{m_session.LeftEye.Images.Length} images, eyes {width}×{height}, " +
                 $"HUD {m_options.HudWidth}×{m_options.HudHeight}");
        }

        /// <summary>
        /// RGBA8 sRGB first (what a Unity ARGB32 sRGB RenderTexture holds: right colours, CopyResource possible from
        /// its TYPELESS resource), linear RGBA8 as a fallback (wrong colours, reported).
        /// </summary>
        private long ChooseFormat()
        {
            var api = m_session.Api;
            m_session.Check(api.EnumerateSwapchainFormats(m_session.Session, 0, out var count, null), "xrEnumerateSwapchainFormats");
            var formats = new long[count];
            m_session.Check(api.EnumerateSwapchainFormats(m_session.Session, count, out count, formats), "xrEnumerateSwapchainFormats");
            if (Array.IndexOf(formats, XrConst.FormatR8G8B8A8UnormSrgb) >= 0) return XrConst.FormatR8G8B8A8UnormSrgb;
            if (Array.IndexOf(formats, XrConst.FormatR8G8B8A8Unorm) >= 0)
            {
                m_log("no RGBA8 sRGB format: linear RGBA8, colours probably wrong");
                return XrConst.FormatR8G8B8A8Unorm;
            }
            throw new InvalidOperationException($"no RGBA8 format among the runtime's ({string.Join(", ", formats)})");
        }
    }
}
