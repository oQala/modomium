using SemVer = System.Version;  // "Version" is also a class of the game (global namespace)

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Rollback: the download keeps the running core as <see cref="PreviousCoreFile"/>; the loader starts it when the
    /// installed <c>Modomium.Core.dll</c> fails at game launch. The installed <c>version.txt</c> then names the version
    /// that failed, newer than the running one: offering it again would reinstall it at every menu. Pure logic (tested).
    /// </summary>
    internal static class UpdateFloor
    {
        /// <summary>Name shared with the loader (Modomium.Loader.ModomiumLoader.PreviousCoreFile).</summary>
        public const string PreviousCoreFile = "Modomium.Core.previous.dll";

        /// <summary>
        /// Version a release must exceed to be offered: the running one, or the installed one that failed to start when
        /// the running core is the previous file (<paramref name="runningPath"/> = loader's CorePath).
        /// </summary>
        public static SemVer Of(string running, string installed, string runningPath)
        {
            SemVer current = SemVer.Parse(running);
            if (!RunningPrevious(runningPath) || !SemVer.TryParse((installed ?? "").Trim(), out SemVer failed))
                return current;
            return failed > current ? failed : current;
        }

        public static bool RunningPrevious(string runningPath)
        {
            string name = (runningPath ?? "").Replace('\\', '/');
            int slash = name.LastIndexOf('/');
            return string.Equals(name.Substring(slash + 1), PreviousCoreFile, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
