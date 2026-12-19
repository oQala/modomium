using System;
using System.Collections.Generic;
using System.Text;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Text form of the <c>EyeEffectsOff</c> option: effect keys (<c>AmplifyOcclusionEffect</c>, <c>PP.fog</c>…)
    /// separated by ", ". Lenient reading: any character other than letters, digits, "_" and "." separates (spaces,
    /// line breaks, ";", quotes…), dots at the ends of a key are removed, duplicates merged case-insensitively. A
    /// value pasted with text around it ("AmplifyOcclusionEffect.\r\n\r\n.", seen in a real cfg) thus gives the key
    /// back. Pure logic (no Unity/Valheim dependency), tested by <c>Modomium.Tests</c>.
    /// </summary>
    internal static class EffectKeyList
    {
        public const string Separator = ", ";

        /// <summary>Keys in written order, without duplicates (the first spelling wins).</summary>
        public static List<string> Parse(string raw)
        {
            var keys = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var token = new StringBuilder();
            foreach (char c in (raw ?? "") + " ")
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '.')
                {
                    token.Append(c);
                    continue;
                }
                string key = token.ToString().Trim('.');
                token.Length = 0;
                if (key.Length > 0 && seen.Add(key))
                    keys.Add(key);
            }
            return keys;
        }

        public static string Format(IEnumerable<string> keys) => string.Join(Separator, keys);

        /// <summary>Value printable in the log: line breaks and tabs made visible.</summary>
        public static string Visible(string raw)
            => (raw ?? "").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
    }
}
