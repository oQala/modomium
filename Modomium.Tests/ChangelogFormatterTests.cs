using System;
using Modomium.Features.Updater;

namespace Modomium.Tests
{
    /// <summary>Release notes to rich text: title + detail entries, free lines, version subheadings.</summary>
    internal static class ChangelogFormatterTests
    {
        private const string Title = "<b><color=" + ChangelogFormatter.TitleColor + ">";
        private const string Detail = "<indent=1em><size=85%><color=#BEBEBE>";

        private static int s_failures;

        public static int Run()
        {
            Check("empty", null, "");
            Check("entry", "- **Title**: a sentence (Feature).",
                Title + "Title</color></b>\n" + Detail
                + "A sentence <color=#8C8C8C>(Feature)</color></color></size></indent>");
            Check("entry already in upper case, or starting with a mark", "- **A**: Élan\n- **B**: `cfg` first",
                Title + "A</color></b>\n" + Detail + "Élan</color></size></indent>"
                + "<size=40%>\n</size>"
                + Title + "B</color></b>\n" + Detail + "cfg first</color></size></indent>");
            Check("French entry (space before the colon)", "- **Titre** : une phrase (Feature).",
                Title + "Titre</color></b>\n" + Detail
                + "Une phrase <color=#8C8C8C>(Feature)</color></color></size></indent>");
            Check("two entries half a line apart", "- **A**: x (F).\n- **B**: y (G, H).",
                Title + "A</color></b>\n" + Detail + "X <color=#8C8C8C>(F)</color></color></size></indent>"
                + "<size=40%>\n</size>"
                + Title + "B</color></b>\n" + Detail + "Y <color=#8C8C8C>(G, H)</color></color></size></indent>");
            Check("entry without feature", "- **A**: end (see `cfg`) here",
                Title + "A</color></b>\n" + Detail + "End (see cfg) here</color></size></indent>");
            Check("other heading removed, free line and plain bullet", "# Notes\n\nText **bold**.\n- bullet",
                "Text <b>bold</b>.\n• bullet");
            Check("version subheadings", "## 1.4.1\n- **A**: x\n\n## 1.4.0\n- **B**: y",
                "<size=120%><b>Version 1.4.1</b></size><size=40%>\n</size>"
                + Title + "A</color></b>\n" + Detail + "X</color></size></indent>\n\n"
                + "<size=120%><b>Version 1.4.0</b></size><size=40%>\n</size>"
                + Title + "B</color></b>\n" + Detail + "Y</color></size></indent>");
            string translated = ChangelogFormatter.ToRichText("## v2.0.0", v => "Versión " + v);
            Expect("translated version label", translated == "<size=120%><b>Versión 2.0.0</b></size>", translated);
            Console.WriteLine(s_failures == 0 ? "ChangelogFormatter: all tests pass" : $"ChangelogFormatter: {s_failures} failure(s)");
            return s_failures;
        }

        private static void Check(string label, string markdown, string expected)
        {
            string actual = ChangelogFormatter.ToRichText(markdown, v => "Version " + v);
            Expect(label, actual == expected, $"expected {Show(expected)}, got {Show(actual)}");
        }

        private static void Expect(string label, bool ok, string detail)
        {
            if (ok)
                return;
            s_failures++;
            Console.WriteLine($"FAILED ChangelogFormatter {label}: {detail}");
        }

        private static string Show(string text) => "\"" + text.Replace("\n", "⏎") + "\"";
    }
}
