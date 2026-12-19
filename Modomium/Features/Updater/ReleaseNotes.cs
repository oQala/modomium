using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Modomium.Json;
using SemVer = System.Version;  // "Version" is also a class of the game (global namespace)

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Picks the release to install in the GitHub API answer (list of releases, or the single release of a
    /// <c>/latest</c> URL left in a cfg) and builds the cumulated changelog of all the missed versions. A release body
    /// holds the English notes, then a <see cref="FrenchHeading"/> line and the French notes (the release script writes
    /// it so): French for a game in French, English otherwise, split version by version; a body without that line is
    /// shown whole. Pure logic (tested).
    /// </summary>
    internal static class ReleaseNotes
    {
        /// <summary>Beyond this, older versions are only counted (<see cref="Pending.Older"/>).</summary>
        public const int MaxVersions = 8;
        /// <summary>Game language name (<c>Localization.GetSelectedLanguage</c>) that gets the French notes.</summary>
        public const string French = "French";
        /// <summary>Line separating the English and the French notes of a release body.</summary>
        public const string FrenchHeading = "## Français";
        private const string ReleasesSuffix = "/releases";
        private static readonly Regex FrenchLine = new Regex(@"^[ \t]*##[ \t]*Français[ \t]*\r?$",
            RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.IgnoreCase);

        public sealed class Pending
        {
            public SemVer Version;
            public object Release;  // the most recent one, which carries the archive
            public string Changelog;
            /// <summary>Missed versions left out of <see cref="Changelog"/> (beyond <see cref="MaxVersions"/>).</summary>
            public int Older;
        }

        /// <summary>URL of the releases list; the former default value ".../releases/latest" is brought back to it.</summary>
        public static string ListUrl(string url)
        {
            string trimmed = (url ?? "").Trim().TrimEnd('/');
            if (trimmed.EndsWith(ReleasesSuffix + "/latest"))
                trimmed = trimmed.Substring(0, trimmed.Length - "/latest".Length);
            return trimmed.EndsWith(ReleasesSuffix) ? trimmed + "?per_page=50" : trimmed;
        }

        /// <summary>Highest published version (drafts and prereleases left out), null if none is readable.</summary>
        public static SemVer Latest(object json) => Published(json).Select(r => r.Key).DefaultIfEmpty(null).Max();

        /// <summary>
        /// Releases newer than <paramref name="current"/>, notes in <paramref name="language"/> (game language name), or
        /// null if up to date.
        /// </summary>
        public static Pending Select(object json, SemVer current, string language)
        {
            var newer = Published(json).Where(r => r.Key > current).OrderByDescending(r => r.Key).ToList();
            if (newer.Count == 0)
                return null;
            return new Pending
            {
                Version = newer[0].Key,
                Release = newer[0].Value,
                Changelog = Combine(newer, language),
                Older = System.Math.Max(0, newer.Count - MaxVersions),
            };
        }

        /// <summary>
        /// The part of a release body for <paramref name="language"/>: after the <see cref="FrenchHeading"/> line for
        /// French, before it otherwise; the whole body without that line.
        /// </summary>
        public static string Part(string body, string language)
        {
            body = body ?? "";
            Match heading = FrenchLine.Match(body);
            if (!heading.Success)
                return body.Trim();
            return (language == French ? body.Substring(heading.Index + heading.Length) : body.Substring(0, heading.Index)).Trim();
        }

        /// <summary>Notes alone for one version; otherwise each under a "## x.y.z" subheading, the most recent first.</summary>
        private static string Combine(List<KeyValuePair<SemVer, object>> newer, string language)
        {
            if (newer.Count == 1)
                return Body(newer[0].Value, language);
            var sb = new StringBuilder();
            foreach (var release in newer.Take(MaxVersions))
                sb.Append($"## {release.Key}\n{Body(release.Value, language)}\n\n");
            return sb.ToString().TrimEnd();
        }

        private static string Body(object release, string language) => Part(MiniJson.Get<string>(release, "body"), language);

        private static IEnumerable<KeyValuePair<SemVer, object>> Published(object json)
        {
            IEnumerable<object> releases = json as List<object>;
            if (releases == null)
                releases = json != null ? new[] { json } : new object[0];
            foreach (object release in releases)
            {
                if (Flag(release, "draft") || Flag(release, "prerelease"))
                    continue;
                string tag = MiniJson.Get<string>(release, "tag_name") ?? "";
                if (SemVer.TryParse(tag.TrimStart('v', 'V'), out SemVer version))
                    yield return new KeyValuePair<SemVer, object>(version, release);
            }
        }

        private static bool Flag(object release, string key) => MiniJson.Get<object>(release, key) is bool b && b;
    }
}
