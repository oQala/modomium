using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Threading;
using BepInEx;
using Modomium.Net;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Download of the release's Windows archive on a background thread: zip into <c>update.zip.part</c>, extracted into
    /// <c>update.tmp/</c>, both in <c>BepInEx/cache/Modomium/</c> (not scanned by BepInEx: a half-extracted loader under
    /// plugins/ would be a second plugin with our GUID), then only the archive's <c>BepInEx/plugins/Modomium/</c> folder,
    /// with the running core added as <see cref="UpdateFloor.PreviousCoreFile"/> (rollback), is renamed to
    /// <c>update/</c> (same volume: never a half-filled folder). Gives up after <see cref="StallWatch.StallSeconds"/>
    /// without data. The Modomium.Updater patcher installs it at the next launch; in the
    /// menu, <see cref="HotInstall"/> starts its core at once. BepInEx itself is not touched (.bat installer). A
    /// <c>file://</c> URL copies a local archive (test of the whole flow, console command <c>modomium_updatetest</c>).
    /// </summary>
    internal static class UpdateDownloader
    {
        private const string ArchivePluginPath = "BepInEx/plugins/Modomium";
        /// <summary>Core of the new version, hot started from <c>update/</c>.</summary>
        public const string CoreFile = "Modomium.Core.dll";

        public static string UpdateCorePath => Path.Combine(UpdateChecker.UpdateFolder, CoreFile);

        /// <summary>Call it from the main thread ("yes" answer of the window, install in the menu).</summary>
        public static void Start()
        {
            if (UpdateState.Downloading || UpdateState.Downloaded || UpdateState.DownloadUrl.Length == 0)
                return;
            UpdateState.Error = "";
            UpdateState.DownloadedBytes = 0;
            UpdateState.Downloading = true;
            Plugin.Log.LogInfo($"Updater: downloading version {UpdateState.Version} from {UpdateState.DownloadUrl}");
            new Thread(Run) { IsBackground = true, Name = "Modomium.Updater.Download" }.Start();
        }

        private static void Run()
        {
            string plugin = UpdateChecker.PluginFolder;
            string work = Path.Combine(Paths.CachePath, "Modomium");
            string part = Path.Combine(work, "update.zip.part");
            string tmp = Path.Combine(work, "update.tmp");
            string url = UpdateState.DownloadUrl;
            try
            {
                Directory.CreateDirectory(plugin);
                Directory.CreateDirectory(work);
                Clean(Path.Combine(plugin, "update.zip.part"), Path.Combine(plugin, "update.tmp"));  // former places
                Clean(part, tmp);
                byte[] running = ReadRunningCore();  // before update/ is deleted: the running core may live there
                StallWatch.Run(watch => Download(url, part, watch));
                CheckSize(part);
                ZipFile.ExtractToDirectory(part, tmp);
                string source = Path.Combine(tmp, ArchivePluginPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(Path.Combine(source, CoreFile)))
                    throw new FileNotFoundException($"archive without {ArchivePluginPath}/{CoreFile}");
                if (running != null)
                    File.WriteAllBytes(Path.Combine(source, UpdateFloor.PreviousCoreFile), running);
                string update = UpdateChecker.UpdateFolder;
                if (Directory.Exists(update))
                    Directory.Delete(update, true);
                Directory.Move(source, update);
                string version = UpdateChecker.ReadPendingVersion();
                if (version.Length > 0 && version != "?")
                    UpdateState.Version = version;  // the archive's version prevails (test archive: dummy announced version)
                UpdateState.Downloaded = true;
                Plugin.Log.LogInfo($"Updater: version {UpdateState.Version} downloaded into {update}");
            }
            catch (System.Exception e)
            {
                UpdateState.Error = e.Message;
                Plugin.Log.LogWarning($"Updater: update download failed: {e.Message}");
            }
            finally
            {
                UpdateState.Downloading = false;
                Clean(part, tmp);
            }
        }

        /// <summary>
        /// Bytes of the core running now (loader's CorePath), kept in the update as <see cref="UpdateFloor.PreviousCoreFile"/>:
        /// the loader starts it if the new core fails at the next launch. Null (no rollback) if it cannot be read.
        /// </summary>
        private static byte[] ReadRunningCore()
        {
            string path = Plugin.RunningCorePath;
            try
            {
                return File.ReadAllBytes(path);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"Updater: cannot keep the running core for a rollback ({path}): {e.Message}");
                return null;
            }
        }

        private static void Download(string url, string destination, StallWatch watch)
        {
            if (url.StartsWith("file://"))
            {
                using (Stream input = File.OpenRead(new System.Uri(url).LocalPath))
                    Copy(input, destination, watch);
                return;
            }
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // old Mono: TLS 1.0 by default
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }))
            {
                client.Timeout = System.TimeSpan.FromMinutes(10);
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"Modomium/{PluginVersion.Value}");
                using (HttpResponseMessage response = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
                {
                    response.EnsureSuccessStatusCode();
                    using (Stream input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                        Copy(input, destination, watch);
                }
            }
        }

        /// <summary>Copies while publishing the progress (<see cref="UpdateState.DownloadedBytes"/>).</summary>
        private static void Copy(Stream input, string destination, StallWatch watch)
        {
            using (FileStream output = File.Create(destination))
                watch.Copy(input, output, total => UpdateState.DownloadedBytes = total);
        }

        /// <summary>The size announced by the GitHub API guards against a truncated archive.</summary>
        private static void CheckSize(string file)
        {
            long expected = UpdateState.DownloadSize;
            long actual = new FileInfo(file).Length;
            if (expected > 0 && actual != expected)
                throw new IOException($"incomplete archive ({actual} bytes instead of {expected})");
        }

        private static void Clean(string part, string tmp)
        {
            try
            {
                if (File.Exists(part))
                    File.Delete(part);
                if (Directory.Exists(tmp))
                    Directory.Delete(tmp, true);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"Updater: cannot clean the temporary files: {e.Message}");
            }
        }
    }
}
