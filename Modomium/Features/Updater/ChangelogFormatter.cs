using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Release notes (markdown of CHANGELOG.md) to the TextMeshPro rich text of the window. An entry
    /// <c>- **Title**: sentence (Feature).</c> becomes its title in pale green bold, then the sentence indented, smaller
    /// and grey, its first letter in upper case (feature name paler), half a line between two entries; other lines keep bold and bullets. Version
    /// subheading <c>## x.y.z</c> (cumulated changelog, <see cref="ReleaseNotes"/>) shown larger through the caller's
    /// translated label; other headings removed, blank lines compacted. No truncation: the body scrolls
    /// (<c>UpdaterPopupScroll</c>). Pure logic (tested).
    /// </summary>
    internal static class ChangelogFormatter
    {
        internal const string TitleColor = "#A5D6A7";  // pale green
        private const string DetailColor = "#BEBEBE";
        private const string FeatureColor = "#8C8C8C";
        private const string EntryGap = "<size=40%>\n</size>";  // reduced blank line: the line break carries the size
        private const string VersionStart = "<size=120%><b>";
        private static readonly Regex VersionHeading = new Regex(@"^\s*##\s*v?(\d+(?:\.\d+)+)\s*$", RegexOptions.Compiled);
        private static readonly Regex Entry = new Regex(@"^\s*[-*]\s+\*\*(.+?)\*\*\s*:\s*(.*)$", RegexOptions.Compiled);
        private static readonly Regex Feature = new Regex(@"\s*(\([A-Za-z0-9, ]+\))\.?\s*$", RegexOptions.Compiled);
        private static readonly Regex Bold = new Regex(@"\*\*(.+?)\*\*", RegexOptions.Compiled);
        private static readonly Regex Bullet = new Regex(@"^\s*[-*]\s+", RegexOptions.Compiled);
        private static readonly Regex Heading = new Regex(@"^\s*#+\s*", RegexOptions.Compiled);
        private static readonly Regex Code = new Regex(@"`([^`]*)`", RegexOptions.Compiled);

        /// <summary><paramref name="versionLabel"/>: subheading of a version from its number ("1.4.0" → "Version 1.4.0").</summary>
        public static string ToRichText(string markdown, Func<string, string> versionLabel)
        {
            List<string> items = Items(markdown, versionLabel);
            var parts = new List<string>();
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0 && IsEntry(items[i]) && (IsEntry(items[i - 1]) || items[i - 1].StartsWith(VersionStart)))
                    parts.Add(EntryGap);
                else if (i > 0)
                    parts.Add("\n");
                parts.Add(items[i]);
            }
            return string.Concat(parts);
        }

        /// <summary>One formatted line per source line, without headings or blank lines repeated or at the edges.</summary>
        private static List<string> Items(string markdown, Func<string, string> versionLabel)
        {
            var items = new List<string>();
            bool lastBlank = true;
            foreach (string raw in (markdown ?? "").Replace("\r", "").Split('\n'))
            {
                string line = Format(raw, versionLabel);
                bool blank = line.Trim().Length == 0;
                if (blank && lastBlank)
                    continue;
                items.Add(blank ? "" : line);
                lastBlank = blank;
            }
            while (items.Count > 0 && items[items.Count - 1].Length == 0)
                items.RemoveAt(items.Count - 1);
            return items;
        }

        private static bool IsEntry(string item) => item.StartsWith("<b><color=" + TitleColor);

        private static string Format(string line, Func<string, string> versionLabel)
        {
            Match version = VersionHeading.Match(line);
            if (version.Success)
                return $"{VersionStart}{versionLabel(version.Groups[1].Value)}</b></size>";
            if (Heading.IsMatch(line))
                return "";  // other heading: the version alone is already the window's header
            Match entry = Entry.Match(line);
            if (entry.Success)
                return FormatEntry(Inline(entry.Groups[1].Value), Inline(Capitalized(entry.Groups[2].Value)));
            return Inline(Bullet.Replace(line, "• "));
        }

        /// <summary>The sentence follows a colon in the changelog, but starts its own line in the window.</summary>
        private static string Capitalized(string sentence) =>
            sentence.Length > 0 && char.IsLower(sentence[0])
                ? char.ToUpperInvariant(sentence[0]) + sentence.Substring(1)
                : sentence;

        private static string FormatEntry(string title, string detail)
        {
            detail = Feature.Replace(detail, $" <color={FeatureColor}>$1</color>");
            return $"<b><color={TitleColor}>{title}</color></b>\n"
                + $"<indent=1em><size=85%><color={DetailColor}>{detail}</color></size></indent>";
        }

        private static string Inline(string text)
        {
            text = Bold.Replace(text, "<b>$1</b>");
            return Code.Replace(text, "$1");
        }
    }
}
