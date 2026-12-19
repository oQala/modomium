using System;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using static Modomium.Features.PerfBench.BenchReport;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Writes a run to <c>BepInEx/perf-bench/&lt;date_time&gt;/</c>: <c>report.txt</c> (readable),
    /// <c>measures.csv</c> (structured, <see cref="BenchCsv"/>), <c>available-counters.txt</c> (counters this build
    /// publishes), and a few-line summary to the log.
    /// </summary>
    internal static class BenchOutput
    {
        /// <summary>Folder written, or null on failure (logged).</summary>
        public static string Write(BenchResults results)
        {
            try
            {
                string folder = Path.Combine(Paths.BepInExRootPath, "perf-bench", results.Started.ToString("yyyy-MM-dd_HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture));
                Directory.CreateDirectory(folder);
                var utf8 = new UTF8Encoding(false);
                File.WriteAllText(Path.Combine(folder, "report.txt"), Text(results), utf8);
                File.WriteAllText(Path.Combine(folder, "measures.csv"), BenchCsv.Write(results), utf8);
                if (!string.IsNullOrEmpty(results.AvailableCounters))
                    File.WriteAllText(Path.Combine(folder, "available-counters.txt"), results.AvailableCounters, utf8);
                Plugin.Log.LogInfo(Summary(results, folder));
                return folder;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"PerfBench: writing the report failed: {e}");
                return null;
            }
        }

        private static string Summary(BenchResults r, string folder)
        {
            var s = new StringBuilder($"PerfBench: {(r.Aborted == null ? "complete run" : "aborted (" + r.Aborted + ")")}, {folder}");
            if (r.Split != null)
            {
                double frame = r.Split.FrameMean, wait = r.Split.Ms(r.WaitLabel);
                s.Append($"\n  frame {F(frame)} ms ({F(1000 / frame, "0")} fps), present wait {F(wait)}, main thread busy {F(frame - wait)}, "
                    + $"camera rendering {F(r.Split.Ms(r.RenderLabel))}");
            }
            if (r.Categories != null)
            {
                var top = r.Categories.Where(c => c.Gains != null && !double.IsNaN(c.Gains.Frame.Mean) && c.Key != BenchCategories.WorldKey)
                    .OrderByDescending(c => c.Gains.Frame.Mean).Take(5)
                    .Select(c => $"{c.Key} {F(c.Gains.Frame.Mean)}{(c.Gains.Significant ? "" : "?")}");
                s.Append($"\n  gains per category (ms, noise {F(r.ReferenceSigma)}): {string.Join(", ", top)}");
            }
            if (r.Scripts != null && r.Scripts.Frames > 0)
            {
                var modomium = r.Scripts.Methods.Where(m => m.Owner == ScriptTarget.ModomiumOwner && m.Role == ScriptTarget.MessageRole).Sum(m => m.Ms)
                    + r.Scripts.Methods.Where(m => m.Role == ScriptTarget.PatchRole).Sum(m => m.Ms);
                s.Append($"\n  scripts: timer overhead {F(r.Scripts.MeasuredOverhead)} ms measured, {F(r.Scripts.EstimatedOverhead)} estimated; "
                    + $"Modomium {F(modomium)} ms per frame (messages + patches)");
            }
            foreach (string warning in r.Warnings) s.Append("\n  warning: ").Append(warning);
            return s.ToString();
        }
    }
}
