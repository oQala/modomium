using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>
    /// Bounded text file written through a buffer: past <c>maxBytes</c> a last "truncated" line ends it; the oldest
    /// files of the folder are deleted beyond <c>maxFiles</c>. Errors go up to the caller. No game dependency (tested in
    /// Modomium.Tests).
    /// </summary>
    internal sealed class AuditFile
    {
        private const string Prefix = "audit-", Extension = ".log";
        private const int FlushChars = 16 * 1024;
        private static readonly Encoding s_utf8 = new UTF8Encoding(false);

        private readonly StringBuilder m_buffer = new StringBuilder();
        private readonly long m_maxBytes;
        private long m_written;
        private bool m_full;

        public string FilePath { get; }

        private AuditFile(string path, long maxBytes)
        {
            FilePath = path;
            m_maxBytes = maxBytes;
            m_written = File.Exists(path) ? new FileInfo(path).Length : 0;
            m_full = m_written >= maxBytes;
        }

        /// <summary>New file named after <paramref name="now"/>, after making room for it.</summary>
        public static AuditFile Create(string folder, DateTime now, long maxBytes, int maxFiles)
        {
            Directory.CreateDirectory(folder);
            // The names sort by date
            string[] old = Directory.GetFiles(folder, Prefix + "*" + Extension).OrderBy(Path.GetFileName, StringComparer.Ordinal).ToArray();
            for (int i = 0; i <= old.Length - maxFiles; i++) File.Delete(old[i]);
            string name = Prefix + now.ToString("yyyy-MM-dd_HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture) + Extension;
            return new AuditFile(Path.Combine(folder, name), maxBytes);
        }

        /// <summary>Continues a file of the same game session (hot reload).</summary>
        public static AuditFile Resume(string path, long maxBytes) => new AuditFile(path, maxBytes);

        public void Append(string line)
        {
            if (m_full) return;
            int bytes = s_utf8.GetByteCount(line) + 1;
            m_full = m_written + bytes > m_maxBytes;
            if (m_full) line = line.Split(' ')[0] + " truncated max_bytes=" + m_maxBytes;
            m_written += bytes;
            m_buffer.Append(line).Append('\n');
            if (m_buffer.Length >= FlushChars) Flush();
        }

        public void Flush()
        {
            if (m_buffer.Length == 0) return;
            string text = m_buffer.ToString();
            m_buffer.Clear();  // first: a failing disk must not make the buffer grow
            File.AppendAllText(FilePath, text, s_utf8);
        }
    }
}
