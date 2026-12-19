using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Modomium.I18n;

namespace Modomium.Features.UpgradeDiff
{
    /// <summary>
    /// Pure annotation of an upgrade tooltip: for each line whose first orange number differs from the one on the same
    /// line of the current tooltip, inserts the difference in green (+) or red (−) after that number. Both texts come
    /// from the same function (<c>GetTooltip</c>), only the quality changes: same lines, same order; otherwise
    /// nothing is touched.
    /// </summary>
    internal static class UpgradeDiffText
    {
        private static readonly Regex s_orangeNumber = new Regex(
            @"<color=orange>([+-]?[0-9]+(?:[.,][0-9]+)?)[^<]*</color>", RegexOptions.Compiled);
        private static readonly char[] s_newline = { '\n' };

        /// <summary>Annotated text, or <c>null</c> if the texts cannot be compared or nothing changes.</summary>
        public static string Annotate(string current, string upgraded)
        {
            string[] currentLines = current.Split(s_newline);
            string[] upgradedLines = upgraded.Split(s_newline);
            if (currentLines.Length != upgradedLines.Length)
                return null;
            var result = new StringBuilder(upgraded.Length + 64);
            bool changed = false;
            for (int i = 0; i < upgradedLines.Length; i++)
            {
                if (i > 0)
                    result.Append('\n');
                string line = AnnotateLine(currentLines[i], upgradedLines[i]);
                changed |= line != null;
                result.Append(line ?? upgradedLines[i]);
            }
            return changed ? result.ToString() : null;
        }

        /// <summary>Annotated line, or <c>null</c> if it has no orange number that changes.</summary>
        private static string AnnotateLine(string current, string upgraded)
        {
            Match before = s_orangeNumber.Match(current);
            Match after = s_orangeNumber.Match(upgraded);
            if (!before.Success || !after.Success)
                return null;
            string oldText = before.Groups[1].Value;
            string newText = after.Groups[1].Value;
            if (!TryParse(oldText, out double oldValue) || !TryParse(newText, out double newValue))
                return null;
            double delta = newValue - oldValue;
            if (delta == 0)
                return null;
            bool integers = !HasSeparator(oldText) && !HasSeparator(newText);
            // Same decimal separator as the game's number on that line
            NumberFormatInfo numbers = newText.IndexOf(',') >= 0 ? NumberFormat.Comma : NumberFormat.Point;
            string magnitude = System.Math.Abs(delta).ToString(integers ? "0" : "0.0", numbers);
            string tag = delta > 0
                ? "<color=green>(+" + magnitude + ")</color>"
                : "<color=red>(-" + magnitude + ")</color>";
            int insertAt = after.Index + after.Length;
            return upgraded.Substring(0, insertAt) + " " + tag + upgraded.Substring(insertAt);
        }

        private static bool TryParse(string text, out double value) =>
            double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static bool HasSeparator(string text) => text.IndexOf('.') >= 0 || text.IndexOf(',') >= 0;
    }
}
