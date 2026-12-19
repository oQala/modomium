using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Finds and loads the OpenXR entry point (<c>xrGetInstanceProcAddr</c>): the official Khronos loader
    /// <c>openxr_loader.dll</c>, loaded by absolute path, never unloaded (hot reloads: same module). For tests without
    /// a headset, <c>MODOMIUM_XR_TEST_RUNTIME</c> (Windows path of a runtime, e.g. a fake test runtime) replaces it,
    /// without loader: under Wine the loader ignores <c>XR_RUNTIME_JSON</c> (elevated process).
    /// Windows only (Proton included): nothing here is called under native Linux.
    /// </summary>
    internal static class OpenXrLoader
    {
        public const string LoaderFile = "openxr_loader.dll";
        public const string TestRuntimeVariable = "MODOMIUM_XR_TEST_RUNTIME";

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int NegotiateFn(ref XrNegotiateLoaderInfo info, ref XrNegotiateRuntimeRequest request);

        /// <summary>Locations tried in order: core folder, plugin folder, the game's native plugins.</summary>
        public static List<string> CandidatePaths(string coreFolder, string pluginFolder, string gameDataFolder)
        {
            var paths = new List<string>();
            foreach (var folder in new[] { coreFolder, pluginFolder, Path.Combine(gameDataFolder ?? "", "Plugins", "x86_64") })
            {
                if (string.IsNullOrEmpty(folder)) continue;
                var path = Path.GetFullPath(Path.Combine(folder, LoaderFile));
                if (!paths.Contains(path)) paths.Add(path);
            }
            return paths;
        }

        /// <summary>
        /// Returns <c>xrGetInstanceProcAddr</c> and describes its source in <paramref name="source"/>; throws an
        /// explicit exception if nothing is usable.
        /// </summary>
        public static IntPtr Load(IList<string> candidates, out string source)
        {
            var testRuntime = Environment.GetEnvironmentVariable(TestRuntimeVariable);
            if (!string.IsNullOrEmpty(testRuntime))
            {
                source = $"TEST runtime {testRuntime} ({TestRuntimeVariable}), without loader";
                return NegotiateTestRuntime(testRuntime);
            }
            foreach (var path in candidates)
            {
                if (!File.Exists(path)) continue;
                var module = LoadLibraryW(path);
                if (module == IntPtr.Zero)
                    throw new InvalidOperationException($"LoadLibrary({path}): Windows error {Marshal.GetLastWin32Error()}");
                var entry = GetProcAddress(module, "xrGetInstanceProcAddr");
                if (entry == IntPtr.Zero)
                    throw new InvalidOperationException($"{path} does not export xrGetInstanceProcAddr");
                source = path;
                return entry;
            }
            throw new FileNotFoundException($"{LoaderFile} not found (searched: {string.Join("; ", candidates)})");
        }

        private static IntPtr NegotiateTestRuntime(string path)
        {
            var module = LoadLibraryW(path);
            var negotiate = module == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(module, "xrNegotiateLoaderRuntimeInterface");
            if (negotiate == IntPtr.Zero)
                throw new InvalidOperationException($"test runtime unusable: {path} (Windows error {Marshal.GetLastWin32Error()})");
            var info = new XrNegotiateLoaderInfo
            {
                StructType = 1,
                StructVersion = 1,
                StructSize = (UIntPtr)Marshal.SizeOf<XrNegotiateLoaderInfo>(),
                MinInterfaceVersion = 1,
                MaxInterfaceVersion = 1,
                MinApiVersion = XrConst.MakeVersion(1, 0, 0),
                MaxApiVersion = XrConst.MakeVersion(1, 1, 0xffffffff),
            };
            var request = new XrNegotiateRuntimeRequest
            {
                StructType = 3,
                StructVersion = 1,
                StructSize = (UIntPtr)Marshal.SizeOf<XrNegotiateRuntimeRequest>(),
            };
            int result = Marshal.GetDelegateForFunctionPointer<NegotiateFn>(negotiate)(ref info, ref request);
            if (result < 0 || request.GetInstanceProcAddr == IntPtr.Zero)
                throw new XrException("xrNegotiateLoaderRuntimeInterface", result);
            return request.GetInstanceProcAddr;
        }

        /// <summary>
        /// Volatile key <c>HKCU\Software\Wine\VR</c> <c>state</c> set by Proton's steam.exe at launch: 1 = SteamVR
        /// reached (wineopenxr usable), −1 = SteamVR missing at launch (OpenXR will fail with −51 until the game is
        /// restarted), 0 = in progress. Null outside Wine or without the key.
        /// </summary>
        public static int? WineVrState() => ReadWineVr("state") is int state ? state : (int?)null;

        /// <summary>
        /// Proton: OpenXR usable for this whole run of the game. Proton's steam.exe (vrclient_init_registry, only once
        /// per wineserver session) writes the OpenXR extensions only if SteamVR was running and
        /// <c>xrGetSystem(HMD)</c> succeeded at launch; wineopenxr only reads these values back, never runs the
        /// detection or SteamVR again, and fails without them (the loader returns −51). Null outside Proton (no key).
        /// </summary>
        public static bool? ProtonOpenXrReady()
        {
            int? state = WineVrState();
            if (state == null) return null;
            return state == 1 && ReadWineVr("openxr_vulkan_instance_extensions") != null;
        }

        /// <summary>Test without a headset through a fake runtime (<see cref="TestRuntimeVariable"/>).</summary>
        public static bool TestRuntimeSet => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TestRuntimeVariable));

        private static object ReadWineVr(string name)
        {
            try
            {
                return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Wine\VR", name, null);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
