using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Modomium
{
    /// <summary>
    /// Self-check on load: applies the patches class by class (a missing anchor does not take the other features down
    /// with it), then forces the JIT compilation of the whole mod, so that a game member that disappeared (game update)
    /// is reported in the log at startup and not on its first call in game. A go/no-go line concludes.
    /// </summary>
    internal static class PatchInstaller
    {
        public static void Install(Harmony harmony)
        {
            var assembly = typeof(PatchInstaller).Assembly;
            var types = AccessTools.GetTypesFromAssembly(assembly);
            int classes = 0, failures = 0;
            foreach (var type in types)
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                classes++;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e)
                {
                    failures++;
                    Plugin.Log.LogError($"Patch {type.FullName} not applied: {Describe(e)}");
                }
            }

            int methods = 0;
            foreach (var type in types)
                failures += CompileMethods(type, ref methods);

            if (failures == 0)
                Plugin.Log.LogInfo($"Self-check OK: {classes} patch classes applied, {methods} methods compiled");
            else
                Plugin.Log.LogError($"Self-check: failures: {failures}, game update? The features concerned are " +
                                    "disabled, the others run");
        }

        /// <summary>Compiles each method declared by the type; returns the number of failures.</summary>
        private static int CompileMethods(Type type, ref int compiled)
        {
            if (type.ContainsGenericParameters) return 0;
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                     BindingFlags.Static | BindingFlags.DeclaredOnly;
            int failures = 0;
            foreach (var method in type.GetMethods(all))
            {
                // P/Invoke (VrWindow: kernel32, absent from the native Linux game) and delegate methods, provided
                // by the runtime: nothing to compile, and preparing a P/Invoke would load the native DLL
                if (method.IsAbstract || method.ContainsGenericParameters ||
                    (method.Attributes & MethodAttributes.PinvokeImpl) != 0 ||
                    (method.MethodImplementationFlags & MethodImplAttributes.Runtime) != 0) continue;
                try
                {
                    RuntimeHelpers.PrepareMethod(method.MethodHandle);
                    compiled++;
                }
                catch (Exception e)
                {
                    failures++;
                    Plugin.Log.LogError($"{type.FullName}.{method.Name} does not compile: {Describe(e)}");
                }
            }
            return failures;
        }

        private static string Describe(Exception e)
        {
            while (e.InnerException != null) e = e.InnerException;
            return $"{e.GetType().Name}: {e.Message}";
        }
    }
}
