using System;
using System.Linq;
using Modomium.Features.VrWindow;

namespace Modomium.Tests
{
    /// <summary>Text form of <see cref="EffectKeyList"/> (option <c>EyeEffectsOff</c>): lenient reading, order kept,
    /// duplicates merged, round trip.</summary>
    internal static class EffectKeyListTests
    {
        private static int s_failures;

        public static int Run()
        {
            CheckParse("missing", null);
            CheckParse("empty", "");
            CheckParse("one key", "AmplifyOcclusionEffect", "AmplifyOcclusionEffect");
            CheckParse("value pasted with text around it", "AmplifyOcclusionEffect.\r\n\r\n.", "AmplifyOcclusionEffect");
            CheckParse("mixed separators", " SunShafts ;PP.fog,\tDepthOfField\nPP.bloom ", "SunShafts", "PP.fog", "DepthOfField", "PP.bloom");
            CheckParse("stray punctuation", "“SunShafts”, (PP.fog)…", "SunShafts", "PP.fog");
            CheckParse("duplicate merged ignoring case", "SunShafts, sunshafts,SUNSHAFTS", "SunShafts");
            CheckParse("inner dot kept", "PP.antialiasing.", "PP.antialiasing");
            CheckFormat("clean form", "AmplifyOcclusionEffect.\r\n\r\n.,SunShafts", "AmplifyOcclusionEffect, SunShafts");
            CheckFormat("empty list", " ,; \r\n", "");
            string clean = EffectKeyList.Format(new[] { "DepthOfField", "PP.fog" });
            CheckFormat("stable round trip", clean, clean);
            Console.WriteLine(s_failures == 0 ? "EffectKeyList: all tests pass" : $"EffectKeyList: {s_failures} failure(s)");
            return s_failures;
        }

        private static void CheckParse(string label, string raw, params string[] expected)
        {
            var keys = EffectKeyList.Parse(raw);
            if (keys.SequenceEqual(expected))
                return;
            s_failures++;
            Console.WriteLine($"FAIL {label}: expected [{string.Join(" | ", expected)}], got [{string.Join(" | ", keys)}]");
        }

        private static void CheckFormat(string label, string raw, string expected)
        {
            string text = EffectKeyList.Format(EffectKeyList.Parse(raw));
            if (text == expected)
                return;
            s_failures++;
            Console.WriteLine($"FAIL {label}: expected \"{expected}\", got \"{text}\"");
        }
    }
}
