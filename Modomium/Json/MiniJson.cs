using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Modomium.Json
{
    /// <summary>
    /// Minimal JSON reader (the mod references no JSON library): objects as <c>Dictionary&lt;string, object&gt;</c>,
    /// arrays as <c>List&lt;object&gt;</c>, strings, <c>double</c>, <c>bool</c>, <c>null</c>. A repeated key keeps
    /// its last value. Throws <see cref="System.FormatException"/> on a malformed document, or one nested deeper than
    /// <see cref="MaxDepth"/> (recursive reader: a deep document would otherwise overflow the stack).
    /// </summary>
    internal sealed class MiniJson
    {
        public const int MaxDepth = 64;

        private readonly string m_text;
        private int m_pos;
        private int m_depth;

        private MiniJson(string text)
        {
            m_text = text;
        }

        public static object Parse(string text)
        {
            var parser = new MiniJson(text);
            object value = parser.ReadValue();
            parser.SkipWhitespace();
            if (parser.m_pos != text.Length)
                throw parser.Error("data after the end of the document");
            return value;
        }

        /// <summary>Value of an object key, or null if absent or not of the expected type.</summary>
        public static T Get<T>(object obj, string key) where T : class
        {
            return obj is Dictionary<string, object> dict && dict.TryGetValue(key, out object value) ? value as T : null;
        }

        private object ReadValue()
        {
            SkipWhitespace();
            if (m_pos >= m_text.Length)
                throw Error("unexpected end");
            char c = m_text[m_pos];
            switch (c)
            {
                case '{': return Nested(ReadObject);
                case '[': return Nested(ReadArray);
                case '"': return ReadString();
                case 't': Expect("true"); return true;
                case 'f': Expect("false"); return false;
                case 'n': Expect("null"); return null;
                default: return ReadNumber();
            }
        }

        private object Nested(System.Func<object> read)
        {
            if (++m_depth > MaxDepth)
                throw Error($"nested deeper than {MaxDepth} levels");
            object value = read();
            m_depth--;
            return value;
        }

        private Dictionary<string, object> ReadObject()
        {
            var result = new Dictionary<string, object>();
            m_pos++; // {
            SkipWhitespace();
            if (Peek() == '}') { m_pos++; return result; }
            while (true)
            {
                SkipWhitespace();
                if (Peek() != '"')
                    throw Error("key expected");
                string key = ReadString();
                SkipWhitespace();
                if (Peek() != ':')
                    throw Error("':' expected");
                m_pos++;
                result[key] = ReadValue();
                SkipWhitespace();
                char c = Peek();
                m_pos++;
                if (c == '}') return result;
                if (c != ',') throw Error("',' or '}' expected");
            }
        }

        private List<object> ReadArray()
        {
            var result = new List<object>();
            m_pos++; // [
            SkipWhitespace();
            if (Peek() == ']') { m_pos++; return result; }
            while (true)
            {
                result.Add(ReadValue());
                SkipWhitespace();
                char c = Peek();
                m_pos++;
                if (c == ']') return result;
                if (c != ',') throw Error("',' or ']' expected");
            }
        }

        private string ReadString()
        {
            var sb = new StringBuilder();
            m_pos++; // "
            while (true)
            {
                if (m_pos >= m_text.Length)
                    throw Error("unterminated string");
                char c = m_text[m_pos++];
                if (c == '"')
                    return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (m_pos >= m_text.Length)
                    throw Error("unterminated string");
                sb.Append(ReadEscape(m_text[m_pos++]));
            }
        }

        private string ReadEscape(char code)
        {
            switch (code)
            {
                case '"': return "\"";
                case '\\': return "\\";
                case '/': return "/";
                case 'b': return "\b";
                case 'f': return "\f";
                case 'n': return "\n";
                case 'r': return "\r";
                case 't': return "\t";
                case 'u':
                    if (m_pos + 4 > m_text.Length)
                        throw Error("truncated \\u sequence");
                    string hex = m_text.Substring(m_pos, 4);
                    m_pos += 4;
                    return ((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString();
                default:
                    throw Error($"unknown escape sequence \\{code}");
            }
        }

        private double ReadNumber()
        {
            int start = m_pos;
            while (m_pos < m_text.Length && "+-0123456789.eE".IndexOf(m_text[m_pos]) >= 0)
                m_pos++;
            string token = m_text.Substring(start, m_pos - start);
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                throw Error($"invalid number '{token}'");
            return value;
        }

        private void Expect(string literal)
        {
            if (string.CompareOrdinal(m_text, m_pos, literal, 0, literal.Length) != 0)
                throw Error($"'{literal}' expected");
            m_pos += literal.Length;
        }

        private char Peek()
        {
            return m_pos < m_text.Length ? m_text[m_pos] : '\0';
        }

        private void SkipWhitespace()
        {
            while (m_pos < m_text.Length && char.IsWhiteSpace(m_text[m_pos]))
                m_pos++;
        }

        private System.FormatException Error(string message)
        {
            return new System.FormatException($"invalid JSON (position {m_pos}): {message}");
        }
    }
}
