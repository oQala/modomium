namespace Modomium.Features.LoadingArt
{
    /// <summary>
    /// What counts as an artwork: the files <see cref="LoadingArtLibrary"/> reads, and the only entries the downloader
    /// takes from the archive, flat by file name (no folder, no other file is ever written). Pure logic (tested).
    /// </summary>
    internal static class LoadingArtImages
    {
        private static readonly string[] Extensions = { ".jpg", ".jpeg", ".png" };
        private static readonly char[] Forbidden = { ':', '*', '?', '"', '<', '>', '|', '\0' };

        public static bool IsImage(string fileName)
        {
            int dot = (fileName ?? "").LastIndexOf('.');
            return dot > 0 && System.Array.IndexOf(Extensions, fileName.Substring(dot).ToLowerInvariant()) >= 0;
        }

        /// <summary>File name to extract an archive entry to, or null to skip it (folder, other file, odd name).</summary>
        public static string EntryFileName(string entryPath)
        {
            string path = entryPath ?? "";
            int slash = path.LastIndexOfAny(new[] { '/', '\\' });
            string name = path.Substring(slash + 1).Trim();
            if (name.IndexOfAny(Forbidden) >= 0 || name.StartsWith(".") || !IsImage(name))
                return null;
            return name;
        }
    }
}
