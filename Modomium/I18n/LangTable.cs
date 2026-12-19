using System;
using System.Collections.Generic;
using System.Globalization;
using Modomium.Json;

namespace Modomium.I18n
{
    /// <summary>
    /// The translations of one language: a flat JSON object keyed by the English text (<c>Modomium/Lang/*.json</c>).
    /// Pure logic, tested in Modomium.Tests. A lookup never throws: a missing text or a translation that does not
    /// format falls back to the English text.
    /// </summary>
    internal sealed class LangTable
    {
        public static readonly LangTable Empty = new LangTable(new Dictionary<string, string>());

        private readonly Dictionary<string, string> m_texts;

        private LangTable(Dictionary<string, string> texts)
        {
            m_texts = texts;
        }

        public int Count => m_texts.Count;

        /// <summary>Reads a table; throws <see cref="FormatException"/> if it is not an object of strings.</summary>
        public static LangTable Parse(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root))
                throw new FormatException("the table is not a JSON object");
            var texts = new Dictionary<string, string>(root.Count, StringComparer.Ordinal);
            foreach (var pair in root)
            {
                if (!(pair.Value is string text))
                    throw new FormatException($"the value of \"{pair.Key}\" is not a string");
                if (text.Length > 0)
                    texts[pair.Key] = text;
            }
            return new LangTable(texts);
        }

        public string Translate(string english)
        {
            if (english == null)
                return "";
            return m_texts.TryGetValue(english, out string text) ? text : english;
        }

        /// <summary>
        /// <see cref="string.Format(IFormatProvider, string, object[])"/> on the translation, numbers written by
        /// <paramref name="numbers"/> (<see cref="NumberFormat.For"/>; null: decimal point); falls back to the English
        /// format, then to the raw English.
        /// </summary>
        public string Format(string english, object[] args, IFormatProvider numbers = null)
        {
            string translated = Translate(english);
            numbers = numbers ?? CultureInfo.InvariantCulture;
            if (TryFormat(translated, args, numbers, out string result))
                return result;
            if (!ReferenceEquals(translated, english) && TryFormat(english, args, numbers, out result))
                return result;
            return english ?? "";
        }

        private static bool TryFormat(string format, object[] args, IFormatProvider numbers, out string result)
        {
            try
            {
                result = string.Format(numbers, format, args ?? new object[0]);
                return true;
            }
            catch (FormatException)
            {
                result = null;
                return false;
            }
        }
    }
}
