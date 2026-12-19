using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace Modomium.Loader
{
    /// <summary>
    /// A started core: its assembly and the host object of its components (watchers), child of the loader's object,
    /// destroyed at once on stop so that no component of the old version lives alongside the new one.
    /// Contract with the core, through reflection (no reference between the two DLLs):
    /// <c>public static void Modomium.Plugin.Load(GameObject host, ManualLogSource log, System.Action&lt;string&gt; requestReload)</c>
    /// and <c>public static void Modomium.Plugin.Unload()</c>.
    /// </summary>
    internal sealed class CoreInstance
    {
        private const string EntryType = "Modomium.Plugin";

        public readonly CoreAssembly Source;
        private GameObject m_host;
        private MethodInfo m_unload;

        private CoreInstance(CoreAssembly source)
        {
            Source = source;
        }

        /// <summary>Starts the core; on failure, undoes what was set up and returns null (error in
        /// <paramref name="error"/>).</summary>
        public static CoreInstance Start(CoreAssembly source, Transform parent, System.Action<string> requestReload, out string error)
        {
            var core = new CoreInstance(source);
            try
            {
                Assembly assembly = source.Load();
                System.Type entry = assembly.GetType(EntryType, true);
                MethodInfo load = entry.GetMethod("Load", BindingFlags.Public | BindingFlags.Static);
                core.m_unload = entry.GetMethod("Unload", BindingFlags.Public | BindingFlags.Static);
                if (load == null || core.m_unload == null)
                    throw new System.MissingMethodException($"{EntryType}.Load / Unload missing");
                core.m_host = new GameObject("Modomium.Core");
                core.m_host.transform.SetParent(parent, false);
                load.Invoke(null, new object[] { core.m_host, ModomiumLoader.Log, requestReload });
                error = null;
                return core;
            }
            catch (System.Exception e)
            {
                error = Unwrap(e).ToString();
                core.Stop();
                return null;
            }
        }

        /// <summary>Complete and synchronous unload: features, patches, then the host's components.</summary>
        public void Stop()
        {
            try { m_unload?.Invoke(null, new object[0]); }
            catch (System.Exception e) { ModomiumLoader.Log.LogError($"Incomplete unload: {Unwrap(e)}"); }
            m_unload = null;
            if (m_host != null)
                Object.DestroyImmediate(m_host);
            m_host = null;
        }

        private static System.Exception Unwrap(System.Exception e)
        {
            return e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
        }
    }
}
