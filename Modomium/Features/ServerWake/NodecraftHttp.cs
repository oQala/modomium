using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Pure reading of Nodecraft's HTTP answers: <c>Retry-After</c> delay of a 429 and readable summary of an
    /// unexpected answer for the log (title and text of a Cloudflare page). Tested in Modomium.Tests.
    /// </summary>
    internal static class NodecraftHttp
    {
        public const int DefaultRetrySeconds = 30;
        public const int MaxRetrySeconds = 120;
        private const int SnippetLength = 200;
        private const RegexOptions Html = RegexOptions.IgnoreCase | RegexOptions.Singleline;

        /// <summary>Wait after a 429: header in seconds or as an HTTP date, 30 s by default, between 1 and 120 s.</summary>
        public static int RetryAfterSeconds(string header, DateTime nowUtc)
        {
            int seconds = DefaultRetrySeconds;
            string value = (header ?? "").Trim();
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int delta))
                seconds = delta;
            else if (DateTime.TryParseExact(value, "r", CultureInfo.InvariantCulture,
                         DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime date))
                seconds = (int)Math.Ceiling((date - nowUtc).TotalSeconds);
            return Math.Max(1, Math.Min(MaxRetrySeconds, seconds));
        }

        /// <summary>One log line: code, useful headers present, then title and text (page) or body (JSON).</summary>
        public static string Describe(int code, string retryAfter, string cfRay, string server, string body)
        {
            var parts = new List<string> { $"HTTP {code}" };
            AddIfAny(parts, "Retry-After", retryAfter);
            AddIfAny(parts, "cf-ray", cfRay);
            AddIfAny(parts, "server", server);
            string trimmed = (body ?? "").TrimStart();
            if (trimmed.StartsWith("<", StringComparison.Ordinal))
            {
                AddIfAny(parts, "title", Quote(PageTitle(trimmed)));
                parts.Add($"text {Quote(TextSnippet(trimmed, SnippetLength))}");
            }
            else
                parts.Add($"body {Quote(Truncate(Collapse(trimmed), SnippetLength))}");
            return string.Join(", ", parts);
        }

        /// <summary>Content of the <c>&lt;title&gt;</c> tag, entities decoded, or an empty string.</summary>
        public static string PageTitle(string html)
        {
            Match match = Regex.Match(html ?? "", @"<title[^>]*>(.*?)</title\s*>", Html);
            return match.Success ? Collapse(WebUtility.HtmlDecode(match.Groups[1].Value)) : "";
        }

        /// <summary>Visible text of a page (head, scripts, styles and tags removed, whitespace collapsed), truncated.</summary>
        public static string TextSnippet(string html, int max)
        {
            string text = Regex.Replace(html ?? "", @"<(head|script|style)\b.*?</\1\s*>", " ", Html);
            text = Regex.Replace(text, "<[^>]*>", " ");
            return Truncate(Collapse(WebUtility.HtmlDecode(text)), max);
        }

        public static string Truncate(string text, int max)
        {
            text = text ?? "";
            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }

        public static string Collapse(string text) => Regex.Replace(text ?? "", @"\s+", " ").Trim();

        private static string Quote(string text) => text.Length == 0 ? "" : $"\"{text}\"";

        private static void AddIfAny(List<string> parts, string label, string value)
        {
            if (!string.IsNullOrEmpty(value))
                parts.Add($"{label} {value}");
        }
    }
}
