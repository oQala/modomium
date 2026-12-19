using System;
using Modomium.I18n;

namespace Modomium.Tests
{
    /// <summary><see cref="LangTable"/>: reading a table, lookup with English fallback, formatting that never throws.</summary>
    internal static class LangTableTests
    {
        private static int s_failures;

        public static int Run()
        {
            var table = LangTable.Parse("{ \"Auto chest: yes\": \"Coffre auto : oui\", \"Stored: {0}\": \"Rangé : {0}\","
                + " \"Broken: {0}\": \"Cassé : {1}\", \"Empty\": \"\", \"Line\\nbreak\": \"Saut\\nde ligne\" }");
            Check("count without empty values", table.Count == 4);
            Check("translated", table.Translate("Auto chest: yes") == "Coffre auto : oui");
            Check("missing: English", table.Translate("Not translated") == "Not translated");
            Check("empty value: English", table.Translate("Empty") == "Empty");
            Check("escapes", table.Translate("Line\nbreak") == "Saut\nde ligne");
            Check("null: empty", table.Translate(null) == "");
            Check("formatted", table.Format("Stored: {0}", new object[] { 12 }) == "Rangé : 12");
            Check("invariant culture", table.Format("Missing {0}", new object[] { 1.5 }) == "Missing 1.5");
            Check("broken translation: English format", table.Format("Broken: {0}", new object[] { 3 }) == "Broken: 3");
            Check("broken English: raw English", table.Format("Bad {1}", new object[] { 3 }) == "Bad {1}");
            Check("null arguments", table.Format("Plain", null) == "Plain");
            Check("empty table", LangTable.Empty.Translate("Auto chest: yes") == "Auto chest: yes");
            CheckRejected("not an object", "[\"a\"]");
            CheckRejected("non-string value", "{ \"a\": 1 }");
            CheckRejected("malformed", "{ \"a\": \"b\" ");
            Console.WriteLine(s_failures == 0 ? "LangTable: all tests pass" : $"LangTable: {s_failures} failure(s)");
            return s_failures;
        }

        private static void CheckRejected(string label, string json)
        {
            try
            {
                LangTable.Parse(json);
                Check(label, false);
            }
            catch (FormatException)
            {
            }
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
