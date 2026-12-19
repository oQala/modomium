using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using BepInEx;
using Modomium.Json;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Single check per session, on a background thread, of the GitHub releases: if one is newer than the mod's version,
    /// publishes the most recent (version, Windows asset) and the cumulated changelog of the missed versions
    /// (<see cref="ReleaseNotes"/>) in <see cref="UpdateState"/>. Private repository (404 or HTML page): nothing,
    /// silently, as LoadingArt does.
    /// </summary>
    internal static class UpdateChecker
    {
        private static readonly Regex AssetName = new Regex(@"^Modomium-(.+)-windows\.zip$", RegexOptions.Compiled);

        public static string PluginFolder => Path.Combine(Paths.PluginPath, "Modomium");
        /// <summary>Folder dropped by the download, used by the Modomium.Updater patcher at the next launch.</summary>
        public static string UpdateFolder => Path.Combine(PluginFolder, "update");

        /// <summary>Call it in the main menu (main thread).</summary>
        public static void StartIfNeeded()
        {
            if (UpdateState.Started)
                return;
            UpdateState.Started = true;
            if (!UpdaterConfig.Enabled.Value)
                return;
            // update/ folder of the version already running (hot installed): nothing pending, check again.
            if (Directory.Exists(UpdateFolder) && ReadPendingVersion() != PluginVersion.Value)
            {
                UpdateState.Version = ReadPendingVersion();
                UpdateState.Downloaded = true;
                Plugin.Log.LogInfo($"Updater: update {UpdateState.Version} already downloaded, installed at the next launch");
                return;
            }
            string url = (UpdaterConfig.ReleasesApiUrl.Value ?? "").Trim();
            if (url.Length == 0)
                return;
            url = ReleaseNotes.ListUrl(url);
            new Thread(() => Run(url)) { IsBackground = true, Name = "Modomium.Updater.Check" }.Start();
        }

        public static string ReadPendingVersion()
        {
            string file = Path.Combine(UpdateFolder, "version.txt");
            return File.Exists(file) ? File.ReadAllText(file).Trim() : "?";
        }

        private static void Run(string url)
        {
            try
            {
                string json = Fetch(url);
                if (json == null)
                {
                    Plugin.Log.LogInfo("Updater: repository closed, no version check possible (next try at the next launch)");
                    return;
                }
                Publish(MiniJson.Parse(json));
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"Updater: version check failed: {e.Message}");
            }
        }

        /// <summary>JSON body of the releases, or null if the repository is private (404, or HTML sign-in page).</summary>
        private static string Fetch(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // old Mono: TLS 1.0 by default
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }))
            {
                client.Timeout = System.TimeSpan.FromSeconds(30);
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"Modomium/{PluginVersion.Value}");
                client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                using (HttpResponseMessage response = client.GetAsync(url).GetAwaiter().GetResult())
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return null;
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentType?.MediaType == "text/html")
                        return null;
                    return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                }
            }
        }

        /// <summary>Version written in the plugin folder by the last install (archive or patcher).</summary>
        private static string InstalledVersion()
        {
            string file = Path.Combine(PluginFolder, "version.txt");
            return File.Exists(file) ? File.ReadAllText(file).Trim() : "";
        }

        private static void Publish(object json)
        {
            ReleaseNotes.Pending pending = UpdateState.StoreNotes(json, System.Version.Parse(PluginVersion.Value));
            System.Version floor = UpdateFloor.Of(PluginVersion.Value, InstalledVersion(), Plugin.RunningCorePath);
            if (pending != null && pending.Version <= floor)
            {
                Plugin.Log.LogWarning($"Updater: running the previous core {PluginVersion.Value} kept for a rollback; "
                    + $"version {floor} failed to start, version {pending.Version} not installed again (waiting for a newer one)");
                return;
            }
            if (pending == null)
            {
                Plugin.Log.LogInfo($"Updater: version {PluginVersion.Value} up to date (latest published: "
                    + $"{ReleaseNotes.Latest(json)?.ToString() ?? "none readable"})");
                return;
            }
            System.Version latest = pending.Version;
            var asset = FindWindowsAsset(MiniJson.Get<List<object>>(pending.Release, "assets"));
            if (asset == null)
            {
                Plugin.Log.LogWarning($"Updater: release {latest} without a Modomium-*-windows.zip archive");
                return;
            }
            UpdateState.Version = latest.ToString();
            UpdateState.DownloadUrl = MiniJson.Get<string>(asset, "browser_download_url") ?? "";
            UpdateState.DownloadSize = MiniJson.Get<object>(asset, "size") is double size ? (long)size : 0L;
            UpdateState.Available = true;
            Plugin.Log.LogInfo($"Updater: version {latest} available ({UpdateState.DownloadSize / 1024} KB)");
        }

        private static object FindWindowsAsset(List<object> assets)
        {
            if (assets == null)
                return null;
            foreach (object asset in assets)
                if (AssetName.IsMatch(MiniJson.Get<string>(asset, "name") ?? ""))
                    return asset;
            return null;
        }
    }
}
