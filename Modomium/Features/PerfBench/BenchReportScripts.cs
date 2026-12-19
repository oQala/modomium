using System.Linq;
using System.Text;
using static Modomium.Features.PerfBench.BenchReport;

namespace Modomium.Features.PerfBench
{
    /// <summary>"Scripts" section of the text report: timing overhead, Modomium's share, costliest methods, the game's
    /// MonoUpdaters loops, transpilers and failures.</summary>
    internal static class BenchReportScripts
    {
        private const int TopMethods = 40;

        public static void Append(StringBuilder s, ScriptResult r)
        {
            Title(s, $"Scripts ({r.Frames} timed frames, {r.Patched}/{r.Targets} methods)");
            s.AppendLine($"frame without timers before {F(r.RefBefore)}, with {F(r.Instrumented)}, without after {F(r.RefAfter)}: "
                + $"measured overhead {F(r.MeasuredOverhead)} ms per frame");
            s.AppendLine($"calibrated overhead {F(r.CallCostUs, "0.000")} µs per call × {F(r.CallsPerFrame, "0")} calls per frame "
                + $"= {F(r.EstimatedOverhead)} ms per frame (estimated). Each time below includes a share of it "
                + "(about calls × overhead of one call at most).");
            if (r.Unmatched > 0) s.AppendLine($"unrecognised calls: {r.Unmatched} (diagnostic)");
            double messages = Sum(r, ScriptTarget.ModomiumOwner, ScriptTarget.MessageRole);
            double patches = r.Methods.Where(m => m.Role == ScriptTarget.PatchRole).Sum(m => m.Ms);
            s.AppendLine($"Modomium: Unity messages {F(messages)}, patches {F(patches)} (also counted in the game methods "
                + "that carry them); transpilers that cannot be separated: " + (r.Transpiled.Count == 0 ? "none" : r.Transpiled.Count.ToString()));
            s.AppendLine($"game: Unity messages {F(Sum(r, ScriptTarget.GameOwner, ScriptTarget.MessageRole))}; "
                + $"other mods: {F(Sum(r, ScriptTarget.OtherModOwner, ScriptTarget.MessageRole))}");
            s.AppendLine();
            s.AppendLine($"costliest methods (inclusive, top {TopMethods}):");
            s.AppendLine($"  {"ms",7} {"calls",8}  {"owner",-10} {"role",-26} method");
            foreach (var m in r.Methods.OrderByDescending(m => m.Ms).Take(TopMethods))
                s.AppendLine($"  {F(m.Ms, "0.000"),7} {F(m.Calls, "0.#"),8}  {m.Owner,-10} {m.Role,-26} {m.Name}");
            if (r.Scopes.Count > 0)
            {
                s.AppendLine();
                s.AppendLine("game MonoUpdaters loops (included in MonoUpdaters.FixedUpdate / Update / LateUpdate):");
                foreach (var m in r.Scopes.OrderByDescending(m => m.Ms))
                    s.AppendLine($"  {F(m.Ms, "0.000"),7} {F(m.Calls, "0.#"),8}  {m.Name}");
            }
            var ours = r.Methods.Where(m => m.Owner == ScriptTarget.ModomiumOwner || m.Role.Contains("Modomium")).OrderByDescending(m => m.Ms).ToList();
            if (ours.Count > 0)
            {
                s.AppendLine();
                s.AppendLine("Modomium in detail (messages, patches, patched game methods; 0 calls = not called during the measurement, "
                    + "or patch inlined by the JIT into the method that carries it, not measurable separately):");
                foreach (var m in ours)
                    s.AppendLine($"  {F(m.Ms, "0.000"),7} {F(m.Calls, "0.#"),8}  {m.Role,-26} {m.Name}");
            }
            if (r.Transpiled.Count > 0) s.AppendLine("Modomium transpilers: " + string.Join(", ", r.Transpiled));
            if (r.Failures.Count > 0) s.AppendLine("not timed: " + string.Join("; ", r.Failures));
        }

        private static double Sum(ScriptResult r, string owner, string role)
            => r.Methods.Where(m => m.Owner == owner && m.Role.StartsWith(role, System.StringComparison.Ordinal)).Sum(m => m.Ms);
    }
}
