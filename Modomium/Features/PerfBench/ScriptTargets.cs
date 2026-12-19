using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Modomium.Features.PerfBench
{
    /// <summary>Method timed by the script phase.</summary>
    internal sealed class ScriptTarget
    {
        public const string GameOwner = "game", ModomiumOwner = "Modomium", OtherModOwner = "other mod";
        public const string MessageRole = "message", PatchRole = "Modomium patch", PatchedRole = "patched by Modomium",
            PatchedMessageRole = "message patched by Modomium";

        public MethodBase Method;
        /// <summary><see cref="GameOwner"/> (game and Unity), <see cref="ModomiumOwner"/> or <see cref="OtherModOwner"/>
        /// (assembly loaded from BepInEx).</summary>
        public string Owner;
        /// <summary><see cref="MessageRole"/> (Update, LateUpdate, FixedUpdate, OnGUI of a live component),
        /// <see cref="PatchRole"/> (prefix, postfix or finalizer), <see cref="PatchedRole"/> (original method, all its
        /// patches included).</summary>
        public string Role;
        public string Name => $"{Method.DeclaringType?.FullName}.{Method.Name}";
    }

    /// <summary>
    /// Picks the methods to time: Unity messages of the types of every active <c>MonoBehaviour</c> in the scene (types
    /// without an instance ignored), Modomium's Harmony patches and the methods they patch. Transpilers cannot be timed
    /// separately (code merged into the original method): only listed.
    /// </summary>
    internal static class ScriptTargets
    {
        private static readonly string[] s_messages = { "FixedUpdate", "Update", "LateUpdate", "OnGUI" };
        private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static List<ScriptTarget> Find(string modomiumHarmonyId, List<string> transpiled)
        {
            var seen = new HashSet<MethodBase>();
            var targets = new List<ScriptTarget>();
            foreach (var type in LiveTypes())
                for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                    foreach (string name in s_messages)
                    {
                        var method = t.GetMethod(name, Declared, null, Type.EmptyTypes, null);
                        if (Usable(method) && seen.Add(method))
                            targets.Add(new ScriptTarget { Method = method, Owner = OwnerOf(t.Assembly), Role = ScriptTarget.MessageRole });
                    }
            AddModomiumPatches(modomiumHarmonyId, targets, seen, transpiled);
            return targets;
        }

        private static HashSet<Type> LiveTypes()
        {
            var types = new HashSet<Type>();
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (behaviour == null || !behaviour.enabled) continue;
                var type = behaviour.GetType();
                if (type.Namespace != typeof(ScriptTargets).Namespace) types.Add(type);
            }
            return types;
        }

        private static void AddModomiumPatches(string id, List<ScriptTarget> targets, HashSet<MethodBase> seen, List<string> transpiled)
        {
            foreach (var original in Harmony.GetAllPatchedMethods().ToList())
            {
                var info = Harmony.GetPatchInfo(original);
                if (info == null) continue;
                bool ours = false;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers))
                {
                    if (patch.owner != id) continue;
                    ours = true;
                    if (Usable(patch.PatchMethod) && seen.Add(patch.PatchMethod))
                        targets.Add(new ScriptTarget { Method = patch.PatchMethod, Owner = ScriptTarget.ModomiumOwner, Role = ScriptTarget.PatchRole });
                }
                foreach (var patch in info.Transpilers)
                    if (patch.owner == id)
                    {
                        ours = true;
                        transpiled.Add($"{original.DeclaringType?.FullName}.{original.Name} ({patch.PatchMethod.Name})");
                    }
                if (!ours || !Usable(original)) continue;
                if (seen.Add(original))
                    targets.Add(new ScriptTarget { Method = original, Owner = OwnerOf(original.DeclaringType?.Assembly), Role = ScriptTarget.PatchedRole });
                else
                    foreach (var target in targets)
                        if (target.Method == original && target.Role == ScriptTarget.MessageRole) target.Role = ScriptTarget.PatchedMessageRole;
            }
        }

        private static bool Usable(MethodBase method)
            => method != null && !method.IsAbstract && !method.ContainsGenericParameters
               && method.DeclaringType != null && !method.DeclaringType.ContainsGenericParameters
               && (method.Attributes & MethodAttributes.PinvokeImpl) == 0 && method.GetMethodBody() != null;

        public static string OwnerOf(Assembly assembly)
        {
            if (assembly == null) return ScriptTarget.GameOwner;
            if (assembly == typeof(Plugin).Assembly || assembly.GetName().Name == "Modomium") return ScriptTarget.ModomiumOwner;
            string location;
            try { location = assembly.Location ?? ""; }
            catch (NotSupportedException) { location = ""; }
            return location.IndexOf("BepInEx", StringComparison.OrdinalIgnoreCase) >= 0 ? ScriptTarget.OtherModOwner : ScriptTarget.GameOwner;
        }
    }
}
