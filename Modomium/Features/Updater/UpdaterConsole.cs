using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Console command <c>modomium_updatetest [archive.zip]</c>, in the menu: replays the whole hot install flow
    /// (<see cref="HotInstall"/>) with a local archive in the published format (<c>tools/package.sh</c>), by default
    /// <c>BepInEx/plugins/Modomium/test-update.zip</c>, and dummy release notes for three versions, English then French
    /// as published (layout, scrolling, language). The <c>update/</c> folder dropped is installed by the patcher at the
    /// next launch, like a real update. Registered in <c>Terminal.commands</c> (static, publicized) when the core loads,
    /// removed on unload.
    /// </summary>
    internal static class UpdaterConsole
    {
        private const string Command = "modomium_updatetest";
        private const string DefaultArchive = "test-update.zip";

        public static void Install()
        {
            _ = new Terminal.ConsoleCommand(Command,
                "[archive.zip] Modomium: hot install of a local archive (default: plugins/Modomium/test-update.zip)",
                new Terminal.ConsoleEvent(Run));
        }

        public static void Unload()
        {
            Terminal.commands.Remove(Command);
        }

        private static void Run(Terminal.ConsoleEventArgs args)
        {
            string archive = args.Length > 1 ? args.ArgsAll.Trim() : Path.Combine(UpdateChecker.PluginFolder, DefaultArchive);
            string result = Prepare(archive);
            args.Context?.AddString(result);
            Plugin.Log.LogInfo(result);
        }

        private static string Prepare(string archive)
        {
            if (Player.m_localPlayer != null || FejdStartup.instance == null)
                return "Modomium: run it in the main menu";
            if (!File.Exists(archive))
                return $"Modomium: archive not found: {archive}";
            if (UpdateState.Downloading || UpdateState.HotInstall)
                return "Modomium: an install is already in progress";
            UpdateState.Started = true;
            UpdateState.Available = true;
            UpdateState.Downloaded = false;
            UpdateState.PopupShown = false;
            UpdateState.PopupDone = false;
            UpdateState.Version = "test";  // replaced by the archive's version.txt
            UpdateState.StoreNotes(FakeReleases(), new System.Version(9, 9, 0));
            UpdateState.DownloadUrl = new System.Uri(Path.GetFullPath(archive)).AbsoluteUri;
            UpdateState.DownloadSize = 0;
            return $"Modomium: test install from {archive} (close the console)";
        }

        /// <summary>Three missed releases of six long entries, bodies as the release script writes them: enough to
        /// scroll the body.</summary>
        private static List<object> FakeReleases()
        {
            var releases = new List<object>();
            for (int version = 3; version >= 1; version--)
            {
                var body = new StringBuilder();
                for (int i = 1; i <= 6; i++)
                    body.Append($"- **Test feature {version}.{i}**: a sentence long enough to go past the width of the "
                        + $"window and check line wrapping, indent, text size and scrolling (Section{i}).\n");
                body.Append($"\n{ReleaseNotes.FrenchHeading}\n\n");
                for (int i = 1; i <= 6; i++)
                    body.Append($"- **Test {version}.{i} (French part)**: the same sentence, shown when the game is in "
                        + $"French (Section{i}).\n");
                releases.Add(new Dictionary<string, object> { { "tag_name", $"v9.9.{version}" }, { "body", body.ToString() } });
            }
            return releases;
        }
    }
}
