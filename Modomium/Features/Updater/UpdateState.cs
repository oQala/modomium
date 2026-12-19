namespace Modomium.Features.Updater
{
    /// <summary>
    /// Shared state of the update, written by the background threads (check, download) and read by the main thread for
    /// display. Stored in the AppDomain, not in statics: a single check per session and a state that survives a hot
    /// reload (the mod's types change assembly, hence primitives only).
    /// </summary>
    internal static class UpdateState
    {
        private const string Prefix = "Modomium.Updater.";

        /// <summary>Check started (or state set from an update/ folder already there).</summary>
        public static bool Started { get => Flag("Started"); set => Set("Started", value); }
        /// <summary>A newer version is published.</summary>
        public static bool Available { get => Flag("Available"); set => Set("Available", value); }
        /// <summary>Download in progress.</summary>
        public static bool Downloading { get => Flag("Downloading"); set => Set("Downloading", value); }
        /// <summary>Update dropped in update/: installed by the patcher at the next launch.</summary>
        public static bool Downloaded { get => Flag("Downloaded"); set => Set("Downloaded", value); }
        /// <summary>The player asked to restart the game once downloaded; back to false once tried.</summary>
        public static bool RelaunchRequested { get => Flag("RelaunchRequested"); set => Set("RelaunchRequested", value); }
        /// <summary>Window shown, answer pending; back to false if the window vanished without an answer (scene change).</summary>
        public static bool PopupShown { get => Flag("PopupShown"); set => Set("PopupShown", value); }
        /// <summary>The player answered the window (yes or no): not offered again this session.</summary>
        public static bool PopupDone { get => Flag("PopupDone"); set => Set("PopupDone", value); }
        /// <summary>In-game "available" message (AutoJoin case) already shown.</summary>
        public static bool HudMessageDone { get => Flag("HudMessageDone"); set => Set("HudMessageDone", value); }
        /// <summary>In-game "downloaded" message already shown.</summary>
        public static bool HudDownloadedDone { get => Flag("HudDownloadedDone"); set => Set("HudDownloadedDone", value); }
        /// <summary>Hot install in progress, started in the menu (<see cref="HotInstall"/>): progress window.</summary>
        public static bool HotInstall { get => Flag("HotInstall"); set => Set("HotInstall", value); }
        /// <summary>Reload asked of the loader: the core started next (new, or old after a failure) shows the result.</summary>
        public static bool HotReloadRequested { get => Flag("HotReloadRequested"); set => Set("HotReloadRequested", value); }

        public static string Version { get => Text("Version"); set => Set("Version", value); }
        /// <summary>Cumulated changelog in English (<see cref="ReleaseNotes"/>).</summary>
        public static string Changelog { get => Text("Changelog"); set => Set("Changelog", value); }
        /// <summary>Same in French (the English notes where a release has no French part).</summary>
        public static string ChangelogFrench { get => Text("ChangelogFrench"); set => Set("ChangelogFrench", value); }
        /// <summary>Missed versions left out of the changelog (<see cref="ReleaseNotes.Pending.Older"/>).</summary>
        public static long OlderVersions { get => Number("OlderVersions"); set => Set("OlderVersions", value); }
        public static string DownloadUrl { get => Text("DownloadUrl"); set => Set("DownloadUrl", value); }
        /// <summary>Last download error, empty if none.</summary>
        public static string Error { get => Text("Error"); set => Set("Error", value); }
        public static long DownloadSize { get => Number("DownloadSize"); set => Set("DownloadSize", value); }
        /// <summary>Bytes received by the current download (progress shown).</summary>
        public static long DownloadedBytes { get => Number("DownloadedBytes"); set => Set("DownloadedBytes", value); }

        /// <summary>
        /// Stores the changelogs of <paramref name="json"/> (GitHub releases) newer than <paramref name="current"/>, in
        /// both languages; returns the English selection, null if up to date.
        /// </summary>
        public static ReleaseNotes.Pending StoreNotes(object json, System.Version current)
        {
            ReleaseNotes.Pending pending = ReleaseNotes.Select(json, current, "English");
            if (pending == null)
                return null;
            Changelog = pending.Changelog;
            ChangelogFrench = ReleaseNotes.Select(json, current, ReleaseNotes.French).Changelog;
            OlderVersions = pending.Older;
            return pending;
        }

        private static long Number(string key)
        {
            return System.AppDomain.CurrentDomain.GetData(Prefix + key) is long value ? value : 0L;
        }

        private static bool Flag(string key)
        {
            return System.AppDomain.CurrentDomain.GetData(Prefix + key) is bool value && value;
        }

        private static string Text(string key)
        {
            return System.AppDomain.CurrentDomain.GetData(Prefix + key) as string ?? "";
        }

        private static void Set(string key, object value)
        {
            System.AppDomain.CurrentDomain.SetData(Prefix + key, value);
        }
    }
}
