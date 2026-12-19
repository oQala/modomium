using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Disables VHVR (immersive VR) for the session, without touching its cfg: all of VHVR (patches, XR, VR player)
    /// starts in its plugin's <c>Start</c>, its <c>Awake</c> only reads its config. That <c>Start</c> is skipped
    /// (Harmony prefix) and the component disabled, so it gets no more <c>Update</c>. Modomium's core is loaded in its
    /// loader's <c>Awake</c>, in the same pass of the BepInEx plugin loader as VHVR, before any <c>Start</c>: if
    /// VHVR's assembly is not loaded yet, its loading is awaited.
    /// Never re-enabled live (its skipped Start does not run again): restart without the option for immersive VR.
    /// </summary>
    internal static class VhvrBlocker
    {
        private const string Guid = "org.bepinex.plugins.valheimvrmod";
        private const string PluginType = "ValheimVRMod.ValheimVRMod";

        private static Harmony s_harmony;
        private static bool s_patched;

        /// <summary>VHVR's immersive VR in use: VHVR installed and not disabled by the VrWindow mode (FirstPerson then
        /// steps aside). Read in game, once all plugins are loaded.</summary>
        public static bool ImmersiveActive() => !VrWindowMode.Requested() && Loaded();

        /// <summary>VHVR installed (plugin loaded by BepInEx). Reliable once all plugins are loaded (at the first
        /// <c>Start</c>), not during the loader's <c>Awake</c>.</summary>
        public static bool Loaded() => Chainloader.PluginInfos.ContainsKey(Guid);

        public static void Block(Harmony harmony)
        {
            s_harmony = harmony;
            if (Chainloader.PluginInfos.TryGetValue(Guid, out var info) && info.Instance != null)
            {
                info.Instance.enabled = false;
                Plugin.Log.LogInfo("VrWindow: VHVR disabled for the session");
            }
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (TryPatch(assembly))
                    return;
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
        }

        private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            if (TryPatch(args.LoadedAssembly))
                AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
        }

        private static bool TryPatch(Assembly assembly)
        {
            if (s_patched || assembly.IsDynamic)
                return s_patched;
            var type = assembly.GetType(PluginType, false);
            var start = type == null ? null : AccessTools.Method(type, "Start", new Type[0]);
            if (start == null)
                return false;
            try
            {
                s_harmony.Patch(start, prefix: new HarmonyMethod(typeof(VhvrBlocker), nameof(SkipStart)));
                s_patched = true;
                Plugin.Log.LogInfo("VrWindow: VHVR start blocked (window mode)");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"VrWindow: cannot block VHVR ({e.GetType().Name}: {e.Message})");
            }
            return true;
        }

        private static bool SkipStart(MonoBehaviour __instance)
        {
            __instance.enabled = false;
            Plugin.Log.LogInfo("VrWindow: VHVR disabled for the session (Start skipped)");
            return false;
        }

        public static void Unload()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            s_harmony = null;
            s_patched = false;
        }
    }
}
