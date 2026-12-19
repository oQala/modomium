using System;
using Modomium.Features.Updater;
using Modomium.Json;

namespace Modomium.Tests
{
    /// <summary>GitHub API answer to the release to install and the cumulated changelog, in English or in French.</summary>
    internal static class ReleaseNotesTests
    {
        private const string English = "English";
        private const string French = ReleaseNotes.French;

        private static int s_failures;

        public static int Run()
        {
            const string api = "https://api.github.com/repos/o/r/releases";
            Expect("/latest URL brought back to the list", ReleaseNotes.ListUrl(api + "/latest") == api + "?per_page=50");
            Expect("list URL", ReleaseNotes.ListUrl(api + "/") == api + "?per_page=50");
            Expect("other URL kept", ReleaseNotes.ListUrl(" file:///tmp/x.json ") == "file:///tmp/x.json");

            string list = "[" + Release("v1.5.0", "five", prerelease: true) + "," + Release("v1.4.1", "four-one")
                + "," + Release("v1.4.0", "four") + "," + Release("1.3.0", "three") + "," + Release("draft", "x")
                + "," + Release("v1.6.0", "six", draft: true) + "]";
            object json = MiniJson.Parse(list);
            var pending = ReleaseNotes.Select(json, new Version(1, 3, 0), English);
            Expect("most recent published", pending?.Version == new Version(1, 4, 1));
            Expect("cumulated, most recent first", pending?.Changelog == "## 1.4.1\nfour-one\n\n## 1.4.0\nfour",
                pending?.Changelog);
            Expect("nothing left out", pending?.Older == 0);
            pending = ReleaseNotes.Select(json, new Version(1, 4, 0), English);
            Expect("single version: no subheading", pending?.Changelog == "four-one", pending?.Changelog);
            Expect("up to date", ReleaseNotes.Select(json, new Version(1, 4, 1), English) == null);
            Expect("latest published", ReleaseNotes.Latest(json) == new Version(1, 4, 1));
            Expect("single object (/latest)",
                ReleaseNotes.Select(MiniJson.Parse(Release("v2.0", "two")), new Version(1, 0), English)?.Changelog == "two");

            string many = "[";
            for (int i = 1; i <= ReleaseNotes.MaxVersions + 2; i++)
                many += (i > 1 ? "," : "") + Release($"v1.{i}", $"n{i}");
            pending = ReleaseNotes.Select(MiniJson.Parse(many + "]"), new Version(1, 0), English);
            Expect("older versions counted, not shown", pending?.Older == 2 && !pending.Changelog.Contains("n2\n")
                && pending.Changelog.StartsWith("## 1.10\nn10"), pending?.Changelog);

            LanguageTests();
            DepthTests();
            Console.WriteLine(s_failures == 0 ? "ReleaseNotes: all tests pass" : $"ReleaseNotes: {s_failures} failure(s)");
            return s_failures;
        }

        /// <summary>English, then "## Français" and French notes, as the release script writes the body.</summary>
        private static void LanguageTests()
        {
            const string body = "- **A**: x\\n\\n## Français\\n\\n- **A** : y";
            Expect("part: English", ReleaseNotes.Part("en\n\n## Français\n\nfr", English) == "en");
            Expect("part: French", ReleaseNotes.Part("en\n\n## Français\n\nfr", French) == "fr");
            Expect("part: CRLF and spaces", ReleaseNotes.Part("en\r\n  ##  français \r\nfr", French) == "fr");
            Expect("part: no French line, whole body", ReleaseNotes.Part(" en only \n", French) == "en only");
            Expect("part: other language gets English", ReleaseNotes.Part("en\n## Français\nfr", "German") == "en");
            Expect("part: null body", ReleaseNotes.Part(null, French) == "");

            object single = MiniJson.Parse(Release("v2.0", body));
            Expect("single version in French", ReleaseNotes.Select(single, new Version(1, 0), French)?.Changelog == "- **A** : y");
            Expect("single version in English", ReleaseNotes.Select(single, new Version(1, 0), English)?.Changelog == "- **A**: x");

            string list = "[" + Release("v1.2", "two\\n## Français\\ndeux") + "," + Release("v1.1", "one only") + "]";
            var pending = ReleaseNotes.Select(MiniJson.Parse(list), new Version(1, 0), French);
            Expect("cumulated in French, split version by version", pending?.Changelog == "## 1.2\ndeux\n\n## 1.1\none only",
                pending?.Changelog);
            pending = ReleaseNotes.Select(MiniJson.Parse(list), new Version(1, 0), English);
            Expect("cumulated in English", pending?.Changelog == "## 1.2\ntwo\n\n## 1.1\none only", pending?.Changelog);
        }

        /// <summary>A release as the API gives it; <paramref name="body"/> is JSON-escaped already.</summary>
        private static string Release(string tag, string body, bool draft = false, bool prerelease = false)
        {
            return $"{{\"tag_name\":\"{tag}\",\"body\":\"{body}\",\"draft\":{Bool(draft)},\"prerelease\":{Bool(prerelease)}}}";
        }

        private static string Bool(bool value) => value ? "true" : "false";

        /// <summary>MiniJson refuses a document nested deeper than its cap with a FormatException, not a stack overflow.</summary>
        private static void DepthTests()
        {
            int max = MiniJson.MaxDepth;
            Expect("depth: at the cap", MiniJson.Parse(new string('[', max) + new string(']', max)) is System.Collections.Generic.List<object>);
            string deep = new string('[', 100000) + new string(']', 100000);
            try
            {
                MiniJson.Parse(deep);
                Expect("depth: beyond the cap refused", false);
            }
            catch (FormatException) { }
            try
            {
                MiniJson.Parse(new string('[', max + 1) + new string(']', max + 1));
                Expect("depth: one level beyond refused", false);
            }
            catch (FormatException) { }
            object mixed = MiniJson.Parse("{\"a\":[{\"b\":[1]}],\"c\":{\"d\":2}}");
            Expect("depth: siblings do not add up", MiniJson.Get<object>(mixed, "c") != null);
        }

        private static void Expect(string label, bool ok, string detail = "")
        {
            if (ok)
                return;
            s_failures++;
            Console.WriteLine($"FAILED ReleaseNotes {label}: \"{detail?.Replace("\n", "⏎")}\"");
        }
    }
}
