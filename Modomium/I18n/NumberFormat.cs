using System;
using System.Globalization;

namespace Modomium.I18n
{
    /// <summary>
    /// How numbers are written in a game language: decimal point or decimal comma, nothing else (no grouping in our
    /// formats; the percent sign and its spacing belong to the translated text, e.g. "{0}%" / "{0} %"). Pure logic,
    /// tested in Modomium.Tests.
    /// </summary>
    internal static class NumberFormat
    {
        /// <summary>
        /// Translated languages (tools/lang.py) written with a decimal comma, by their <c>Localization</c> names. Any
        /// other language shows the English texts, hence a decimal point (Chinese, Japanese and Korean use one too).
        /// </summary>
        private static readonly string[] s_commaLanguages =
            { "French", "Italian", "German", "Spanish", "Russian", "Turkish", "Polish", "Portuguese_Brazilian", "Ukrainian" };

        public static readonly NumberFormatInfo Point = CultureInfo.InvariantCulture.NumberFormat;

        public static readonly NumberFormatInfo Comma = MakeComma();

        /// <summary>The format of a game language; a decimal point for any other name (null included).</summary>
        public static NumberFormatInfo For(string language)
            => language != null && Array.IndexOf(s_commaLanguages, language) >= 0 ? Comma : Point;

        private static NumberFormatInfo MakeComma()
        {
            var format = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            format.NumberDecimalSeparator = ",";
            format.PercentDecimalSeparator = ",";
            format.CurrencyDecimalSeparator = ",";
            // A comma cannot also group digits: a no-break space, should a format ever group them
            format.NumberGroupSeparator = "\u00A0";
            format.PercentGroupSeparator = "\u00A0";
            format.CurrencyGroupSeparator = "\u00A0";
            return NumberFormatInfo.ReadOnly(format);
        }
    }
}
