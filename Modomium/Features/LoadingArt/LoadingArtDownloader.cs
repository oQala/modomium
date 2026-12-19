using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Threading;
using Modomium.Net;

namespace Modomium.Features.LoadingArt
{
    /// <summary>
    /// One-time download of the artworks zip (DownloadUrl setting) when the Folder folder does not exist, on a
    /// background thread, given up after <see cref="StallWatch.StallSeconds"/> without data. Atomic writing: zip to
    /// <c>loading.zip.part</c>, extraction of the images only to <c>loading.tmp/</c>, then rename to Folder (same
    /// volume: never a half-filled folder). The temporary files sit next to Folder. A single attempt
    /// per session: the guard lives in the AppDomain, not in a static (lost on hot reload, while the thread of the
    /// former assembly keeps running).
    /// </summary>
    internal static class LoadingArtDownloader
    {
        private const string StartedKey = "Modomium.LoadingArt.Downloader.Started";

        /// <summary>To call once at startup (main thread).</summary>
        internal static void StartIfNeeded()
        {
            System.AppDomain domain = System.AppDomain.CurrentDomain;
            if (domain.GetData(StartedKey) != null)
                return;
            domain.SetData(StartedKey, true);
            string url = (LoadingArtConfig.DownloadUrl.Value ?? "").Trim();
            string folder = LoadingArtLibrary.Folder;
            if (!LoadingArtConfig.Enabled.Value || url.Length == 0 || Directory.Exists(folder))
                return;
            Plugin.Log.LogInfo($"LoadingArt: folder missing, downloading the artworks from {url}");
            new Thread(() => Run(url, folder)) { IsBackground = true, Name = "Modomium.LoadingArt" }.Start();
        }

        private static void Run(string url, string folder)
        {
            string parent = Path.GetDirectoryName(folder);
            string part = Path.Combine(parent, "loading.zip.part");
            string tmp = Path.Combine(parent, "loading.tmp");
            try
            {
                Directory.CreateDirectory(parent);
                Clean(part, tmp);
                bool published = false;
                StallWatch.Run(watch => published = Download(url, part, watch));
                if (!published)
                {
                    Plugin.Log.LogInfo("LoadingArt: artworks not available yet (private repository), new attempt at next launch");
                    return;
                }
                ExtractImages(part, tmp);
                Directory.Move(tmp, folder);
                LoadingArtLibrary.Invalidate(); // read again on the main thread at the next loading screen
                Plugin.Log.LogInfo($"LoadingArt: {Directory.GetFiles(folder).Length} artworks downloaded to {folder}");
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"LoadingArt: artworks download failed: {e.Message}");
            }
            finally
            {
                Clean(part, tmp);
            }
        }

        /// <summary>
        /// The archive's images only (<see cref="LoadingArtImages.EntryFileName"/>), flat in <paramref name="tmp"/>,
        /// whatever folder they sit in (the published zip holds a <c>loading/</c> folder); a repeated name keeps the first.
        /// </summary>
        private static void ExtractImages(string zip, string tmp)
        {
            Directory.CreateDirectory(tmp);
            using (ZipArchive archive = ZipFile.OpenRead(zip))
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = LoadingArtImages.EntryFileName(entry.FullName);
                    string target = name != null ? Path.Combine(tmp, name) : null;
                    if (target != null && !File.Exists(target))
                        entry.ExtractToFile(target);
                }
        }

        /// <summary>
        /// Returns false if the archive is not published (404, or GitHub sign-in HTML page); throws on any other
        /// error. Redirects followed (GitHub redirects to objects.githubusercontent.com).
        /// </summary>
        private static bool Download(string url, string destination, StallWatch watch)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // old Mono: TLS 1.0 by default
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }))
            {
                client.Timeout = System.TimeSpan.FromMinutes(30);
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"Modomium/{PluginVersion.Value}");
                using (HttpResponseMessage response = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return false;
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentType?.MediaType == "text/html")
                        return false;
                    using (Stream input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                    using (FileStream output = File.Create(destination))
                        watch.Copy(input, output);
                }
            }
            return true;
        }

        /// <summary>Deletes our temporary files (left over from a previous attempt or from this one).</summary>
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
                Plugin.Log.LogWarning($"LoadingArt: could not clean up the temporary files: {e.Message}");
            }
        }
    }
}
