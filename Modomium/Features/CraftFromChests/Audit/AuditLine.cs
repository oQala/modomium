using System;
using System.Globalization;
using System.Text;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>
    /// One event of the audit file: "time kind key=value key=value…", separated by single spaces (whitespace inside a value
    /// becomes "_"), read back by <c>tools/chest-audit.py</c>. Pure logic (tested in Modomium.Tests).
    /// </summary>
    internal sealed class AuditLine
    {
        private readonly string m_kind;
        private readonly StringBuilder m_fields = new StringBuilder();

        public AuditLine(string kind) => m_kind = kind;

        public AuditLine Add(string key, string value)
        {
            m_fields.Append(' ').Append(key).Append('=');
            if (string.IsNullOrEmpty(value)) m_fields.Append('-');
            else
                foreach (char c in value) m_fields.Append(char.IsWhiteSpace(c) || char.IsControl(c) ? '_' : c);
            return this;
        }

        public AuditLine Add(string key, long value) => Add(key, value.ToString(CultureInfo.InvariantCulture));

        /// <summary>One decimal.</summary>
        public AuditLine Add(string key, double value) => Add(key, value.ToString("0.0", CultureInfo.InvariantCulture));

        /// <summary>Duration given in seconds, written in milliseconds.</summary>
        public AuditLine AddMs(string key, float seconds) => Add(key, (long)Math.Round(seconds * 1000f));

        public string At(DateTime time) =>
            time.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + m_kind + m_fields;
    }
}
