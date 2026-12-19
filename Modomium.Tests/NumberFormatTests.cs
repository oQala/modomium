using System;
using Modomium.I18n;

namespace Modomium.Tests
{
    /// <summary><see cref="NumberFormat"/>: decimal separator of each game language, used by <see cref="LangTable.Format"/>.</summary>
    internal static class NumberFormatTests
    {
        private static int s_failures;

        public static int Run()
        {
            // Swedish: not translated, its players read the English texts
            foreach (string language in new[] { "English", "Chinese", "Chinese_Trad", "Japanese", "Korean", "Swedish" })
                Check($"{language}: point", 1.5.ToString("0.##", NumberFormat.For(language)) == "1.5");
            foreach (string language in new[] { "French", "German", "Turkish", "Portuguese_Brazilian", "Russian", "Ukrainian" })
                Check($"{language}: comma", 1.5.ToString("0.##", NumberFormat.For(language)) == "1,5");
            Check("null: point", NumberFormat.For(null) == NumberFormat.Point);
            Check("unknown: point", NumberFormat.For("Klingon") == NumberFormat.Point);
            Check("case matters (game names)", NumberFormat.For("french") == NumberFormat.Point);
            Check("comma: no comma grouping", 1234.5.ToString("N1", NumberFormat.Comma) == "1\u00A0234,5");
            Check("read-only", NumberFormat.Comma.IsReadOnly);

            var table = LangTable.Parse("{ \"Size: {0:0.0} MB\": \"Taille : {0:0.0} Mo\" }");
            Check("table format, comma", table.Format("Size: {0:0.0} MB", new object[] { 2.5f }, NumberFormat.For("French"))
                == "Taille : 2,5 Mo");
            Check("English fallback, comma kept", LangTable.Empty.Format("Size: {0:0.0} MB", new object[] { 1.5 },
                NumberFormat.Comma) == "Size: 1,5 MB");
            Check("no provider: point", LangTable.Empty.Format("Size: {0:0.0} MB", new object[] { 1.5 }) == "Size: 1.5 MB");
            Console.WriteLine(s_failures == 0 ? "NumberFormat: all tests pass" : $"NumberFormat: {s_failures} failure(s)");
            return s_failures;
        }

        private static void Check(string label, bool ok)
        {
            if (ok)
                return;
            s_failures++;
            Console.WriteLine($"FAIL {label}");
        }
    }
}
