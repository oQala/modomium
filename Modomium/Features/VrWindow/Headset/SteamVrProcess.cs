using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// SteamVR running = its <c>vrserver</c> process exists (it is what the background OpenVR initialisation that Proton
    /// uses for its own detection requires). Under Windows: process list. Under Wine/Proton, Linux processes are not in
    /// that list, but Proton's container (pressure-vessel) shares the host's PID namespace by default and Wine shows the
    /// Linux root as <c>Z:</c>: <c>Z:\proc\&lt;pid&gt;\comm</c>. Nothing here starts SteamVR. Called from the probe's
    /// thread (<see cref="HeadsetProbe"/>), never on the main thread.
    /// </summary>
    internal static class SteamVrProcess
    {
        private const string ServerName = "vrserver";
        private const string ProcRoot = @"Z:\proc";

        public static readonly bool UnderWine = DetectWine();
        private static int s_lastPid = -1;

        public static bool Running() => UnderWine ? RunningOnHost() : RunningOnWindows();

        private static bool RunningOnWindows()
        {
            var found = Process.GetProcessesByName(ServerName);
            foreach (var process in found)
                process.Dispose();
            return found.Length > 0;
        }

        /// <summary>Last PID found read first; otherwise a walk through <c>/proc</c> (a few hundred entries).</summary>
        private static bool RunningOnHost()
        {
            if (s_lastPid > 0 && IsServer(s_lastPid.ToString()))
                return true;
            s_lastPid = -1;
            if (!Directory.Exists(ProcRoot))
                return false;
            foreach (var dir in Directory.GetDirectories(ProcRoot))
            {
                string name = Path.GetFileName(dir);
                if (name.Length == 0 || !char.IsDigit(name[0]) || !IsServer(name))
                    continue;
                s_lastPid = int.Parse(name);
                return true;
            }
            return false;
        }

        private static bool IsServer(string pid)
        {
            try
            {
                using (var reader = new StreamReader(Path.Combine(ProcRoot, pid, "comm")))
                    return reader.ReadLine() == ServerName;
            }
            catch (Exception)
            {
                return false;  // process ended in the meantime, or unreadable
            }
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        /// <summary>Wine's ntdll exports <c>wine_get_version</c>, Windows' does not.</summary>
        private static bool DetectWine()
        {
            try
            {
                var ntdll = GetModuleHandleW("ntdll.dll");
                return ntdll != IntPtr.Zero && GetProcAddress(ntdll, "wine_get_version") != IntPtr.Zero;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
