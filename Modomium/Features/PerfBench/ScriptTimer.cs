using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Script timing through Harmony, installed only during the script phase: prefix (highest priority) and postfix
    /// (lowest priority) on each <see cref="ScriptTarget"/>, and on the four <c>MonoUpdatersExtra</c> extensions (the
    /// game's loops over its <c>IMonoUpdater</c>s, one per type, identified by their <c>profileScope</c> argument).
    /// Inclusive times (a Modomium patch also counts in the method that carries it). Installed and removed over several
    /// frames, removed at once on abort (<see cref="UnpatchAll"/>). Harmony id of its own: unloading Modomium does not
    /// remove these patches, <c>PerfBenchCommand.Unload</c> does.
    /// </summary>
    internal static class ScriptTimer
    {
        private static readonly string[] s_scopeMethods = { "CustomFixedUpdate", "CustomUpdate", "CustomLateUpdate", "UpdateAI" };

        /// <summary>By method handle: the <c>MethodBase</c> object injected by Harmony is not necessarily the reflection one.</summary>
        private static readonly Dictionary<IntPtr, int> s_index = new Dictionary<IntPtr, int>();
        private static readonly Dictionary<string, int> s_scopeIndex = new Dictionary<string, int>();
        private static readonly List<string> s_scopes = new List<string>();
        private static long[] s_ticks = new long[0], s_scopeTicks = new long[64];
        private static int[] s_calls = new int[0], s_scopeCalls = new int[64];
        private static readonly List<MethodBase> s_patched = new List<MethodBase>();
        private static Harmony s_harmony;
        private static int s_sink;

        public static readonly List<string> Failures = new List<string>();
        /// <summary>Timed calls whose method was not recognised (diagnostic, should stay at 0).</summary>
        public static long Unmatched;
        public static int Patched => s_patched.Count;

        private static Harmony Harmony => s_harmony ??= new Harmony(typeof(Plugin).Assembly.GetName().Name + ".perfbench");

        public static void Prefix(out long __state) => __state = Stopwatch.GetTimestamp();

        public static void Postfix(MethodBase __originalMethod, long __state)
        {
            long ticks = Stopwatch.GetTimestamp() - __state;
            if (__originalMethod == null || !s_index.TryGetValue(__originalMethod.MethodHandle.Value, out int i))
            {
                Unmatched++;
                return;
            }
            s_ticks[i] += ticks;
            s_calls[i]++;
        }

        public static void ScopePostfix(string profileScope, long __state)
        {
            long ticks = Stopwatch.GetTimestamp() - __state;
            if (profileScope == null) return;
            if (!s_scopeIndex.TryGetValue(profileScope, out int i))
            {
                if (s_scopes.Count == s_scopeTicks.Length) return;
                i = s_scopes.Count;
                s_scopes.Add(profileScope);
                s_scopeIndex[profileScope] = i;
            }
            s_scopeTicks[i] += ticks;
            s_scopeCalls[i]++;
        }

        /// <summary>Prepares the counters (no patch installed).</summary>
        public static void Prepare(List<ScriptTarget> targets)
        {
            Reset();
            for (int i = 0; i < targets.Count; i++) s_index[targets[i].Method.MethodHandle.Value] = i;
            s_index[CalibrationMethod.MethodHandle.Value] = targets.Count;
            s_ticks = new long[targets.Count + 1];
            s_calls = new int[targets.Count + 1];
        }

        /// <summary>Installs at most <paramref name="count"/> patches from <paramref name="next"/>; returns the next one.</summary>
        public static int PatchSome(List<ScriptTarget> targets, int next, int count)
        {
            var prefix = new HarmonyMethod(AccessTools.Method(typeof(ScriptTimer), nameof(Prefix))) { priority = Priority.First };
            var postfix = new HarmonyMethod(AccessTools.Method(typeof(ScriptTimer), nameof(Postfix))) { priority = Priority.Last };
            int end = Math.Min(targets.Count, next + count);
            for (; next < end; next++)
                TryPatch(targets[next].Method, prefix, postfix);
            return next;
        }

        public static void PatchScopes()
        {
            var prefix = new HarmonyMethod(AccessTools.Method(typeof(ScriptTimer), nameof(Prefix))) { priority = Priority.First };
            var postfix = new HarmonyMethod(AccessTools.Method(typeof(ScriptTimer), nameof(ScopePostfix))) { priority = Priority.Last };
            foreach (string name in s_scopeMethods)
            {
                var method = AccessTools.Method(typeof(MonoUpdatersExtra), name);
                bool hasScope = method != null && Array.Exists(method.GetParameters(), p => p.Name == "profileScope" && p.ParameterType == typeof(string));
                if (hasScope) TryPatch(method, prefix, postfix);
                else Failures.Add($"MonoUpdatersExtra.{name}: not found or without a profileScope argument");
            }
        }

        private static void TryPatch(MethodBase method, HarmonyMethod prefix, HarmonyMethod postfix)
        {
            try
            {
                Harmony.Patch(method, prefix, postfix);
                s_patched.Add(method);
            }
            catch (Exception e)
            {
                Failures.Add($"{method.DeclaringType?.FullName}.{method.Name}: {e.GetType().Name} {e.Message}");
            }
        }

        /// <summary>Removes at most <paramref name="count"/> patches; true when none is left.</summary>
        public static bool UnpatchSome(int count)
        {
            for (; count > 0 && s_patched.Count > 0; count--)
            {
                var method = s_patched[s_patched.Count - 1];
                s_patched.RemoveAt(s_patched.Count - 1);
                try { Harmony.Unpatch(method, HarmonyPatchType.All, Harmony.Id); }
                catch (Exception e) { Plugin.Log.LogError($"PerfBench: removing the timer of {method.Name} failed: {e}"); }
            }
            return s_patched.Count == 0;
        }

        /// <summary>Removes everything, immediately (abort, unload).</summary>
        public static void UnpatchAll()
        {
            s_patched.Clear();
            s_harmony?.UnpatchSelf();
        }

        /// <summary>
        /// Overhead of one timed call (µs): 20,000 calls of an empty method before and after installing the same prefix
        /// and postfix. Mono does not inline this method (<c>NoInlining</c>).
        /// </summary>
        public static double CalibrateMicroseconds()
        {
            const int calls = 20000;
            double bare = TimeCalls(calls);
            var prefix = new HarmonyMethod(AccessTools.Method(typeof(ScriptTimer), nameof(Prefix)));
            var postfix = new HarmonyMethod(AccessTools.Method(typeof(ScriptTimer), nameof(Postfix)));
            Harmony.Patch(CalibrationMethod, prefix, postfix);
            try { return (TimeCalls(calls) - bare) * 1000.0 / calls; }
            finally { Harmony.Unpatch(CalibrationMethod, HarmonyPatchType.All, Harmony.Id); }
        }

        private static MethodInfo CalibrationMethod => AccessTools.Method(typeof(ScriptTimer), nameof(CalibrationTarget));

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int CalibrationTarget(int value) => value + 1;

        /// <summary>Duration (ms) of <paramref name="calls"/> calls of the calibration method.</summary>
        private static double TimeCalls(int calls)
        {
            int value = s_sink;
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < calls; i++) value = CalibrationTarget(value);
            long ticks = Stopwatch.GetTimestamp() - start;
            s_sink = value;
            return ticks * 1000.0 / Stopwatch.Frequency;
        }

        public static ScriptSnapshot Snapshot() => new ScriptSnapshot(
            (long[])s_ticks.Clone(), (int[])s_calls.Clone(), s_scopes.ToArray(), (long[])s_scopeTicks.Clone(), (int[])s_scopeCalls.Clone());

        public static void Reset()
        {
            s_index.Clear();
            s_scopeIndex.Clear();
            s_scopes.Clear();
            Array.Clear(s_scopeTicks, 0, s_scopeTicks.Length);
            Array.Clear(s_scopeCalls, 0, s_scopeCalls.Length);
            s_ticks = new long[0];
            s_calls = new int[0];
            Failures.Clear();
            Unmatched = 0;
        }
    }

    /// <summary><see cref="ScriptTimer"/> counters at one instant (timestamps, calls), per method then per MonoUpdaters loop.</summary>
    internal sealed class ScriptSnapshot
    {
        public readonly long[] Ticks, ScopeTicks;
        public readonly int[] Calls, ScopeCalls;
        public readonly string[] Scopes;

        public ScriptSnapshot(long[] ticks, int[] calls, string[] scopes, long[] scopeTicks, int[] scopeCalls)
        {
            Ticks = ticks;
            Calls = calls;
            Scopes = scopes;
            ScopeTicks = scopeTicks;
            ScopeCalls = scopeCalls;
        }
    }
}
