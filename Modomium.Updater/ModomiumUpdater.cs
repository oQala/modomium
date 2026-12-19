using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;

namespace Modomium.Updater
{
    /// <summary>
    /// BepInEx patcher: at game launch, before any plugin is loaded, copies the content of
    /// <c>BepInEx/plugins/Modomium/update/</c> (left by the mod's Updater feature) over the plugin folder, then deletes
    /// it. Windows locks a loaded DLL: this is the only moment when the loader Modomium.dll can be replaced (the core
    /// Modomium.Core.dll, read from its bytes, is never locked; at the menu, the new version may already have been
    /// hot-started from <c>update/</c>).
    /// Patches no assembly: <c>TargetDLLs</c> is the first member BepInEx 5 calls, the install happens there, and the
    /// returned list is empty.
    /// </summary>
    public static class ModomiumUpdater
    {
        private const string PluginFolder = "Modomium";
        private const string UpdateFolder = "update";
        private static bool s_done;

        public static IEnumerable<string> TargetDLLs
        {
            get
            {
                if (!s_done)
                {
                    s_done = true;
                    InstallPending();
                }
                yield break;
            }
        }

        public static void Patch(Mono.Cecil.AssemblyDefinition assembly)
        {
        }

        private static void InstallPending()
        {
            ManualLogSource log = Logger.CreateLogSource("Modomium.Updater");
            try
            {
                if (string.IsNullOrEmpty(Paths.PluginPath))
                    return;
                string plugin = Path.Combine(Paths.PluginPath, PluginFolder);
                string update = Path.Combine(plugin, UpdateFolder);
                if (!Directory.Exists(update))
                    return;
                int count = CopyTree(update, plugin);
                Directory.Delete(update, true);
                log.LogInfo($"Modomium {ReadVersion(plugin)} installed (files: {count})");
            }
            catch (System.Exception e)
            {
                log.LogError($"Update install failed (the current version stays in use): {e}");
            }
        }

        /// <summary>Recursive copy, overwriting; returns the number of files copied.</summary>
        private static int CopyTree(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            int count = 0;
            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
                count++;
            }
            foreach (string dir in Directory.GetDirectories(source))
                count += CopyTree(dir, Path.Combine(destination, Path.GetFileName(dir)));
            return count;
        }

        private static string ReadVersion(string plugin)
        {
            string file = Path.Combine(plugin, "version.txt");
            return File.Exists(file) ? File.ReadAllText(file).Trim() : "(unknown version)";
        }
    }
}
